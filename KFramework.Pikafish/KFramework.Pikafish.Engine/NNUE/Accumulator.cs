// 移植自 Pikafish/src/nnue/nnue_accumulator.h、nnue_accumulator.cpp
// 实现增量累加器栈与 Finny Tables 缓存：每次走子只更新变化的 PSQ / 威胁特征行，
// 并在块切换或帅移动时通过 Finny 表做快速重算。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.NNUE.Features;

namespace KFramework.Pikafish.Engine.NNUE;

/// <summary>单视角累加器：黑白视角各 1024 维 int16 特征累加值与计算标记。</summary>
public unsafe struct Accumulator
{
    /// <summary>单视角累加器维度（等于 L1）。</summary>
    public const int Dimensions = (int)NnueCommon.L1;
    // 黑白两个视角的累加值，连续存放 2 × Dimensions 个 short。
    private fixed short _accumulation[2 * Dimensions];
    // 白方视角累加值是否已计算有效。
    private bool _computedWhite;
    // 黑方视角累加值是否已计算有效。
    private bool _computedBlack;

    /// <summary>返回指定视角的累加值切片。</summary>
    public Span<short> Accumulation(Color c)
    {
        return MemoryMarshal.CreateSpan(ref _accumulation[(byte)c * Dimensions], Dimensions);
    }

    /// <summary>查询指定视角的累加值是否已标记为有效。</summary>
    public bool IsComputed(Color c)
    {
        return c == Color.White ? _computedWhite : _computedBlack;
    }
    /// <summary>设置指定视角累加值的有效标记。</summary>
    public void SetComputed(Color c, bool value)
    {
        if (c == Color.White) _computedWhite = value;
        else _computedBlack = value;
    }

    /// <summary>清除黑白两个视角的有效标记，强制后续重算。</summary>
    public void ClearComputed()
    {
        _computedWhite = false;
        _computedBlack = false;
    }
}

/// <summary>累加器栈条目：累加值、待应用的脏特征及走子前的块状态。</summary>
public struct AccumulatorState
{
    /// <summary>该层的黑白视角累加值。</summary>
    public Accumulator Accumulator;
    /// <summary>本层走子产生的脏棋子与脏威胁记录。</summary>
    public Dirties Dirties;
    /// <summary>走子前的 K6H4 块状态，用于判断是否需要刷新。</summary>
    public K6H4.BlockState BlockBefore;
}

/// <summary>Finny Tables 缓存条目：按 PSQ 块、王缓存槽、视角缓存累加器与棋子摆放。</summary>
public struct AccumulatorCacheEntry
{
    /// <summary>缓存的 1024 维累加值数组。</summary>
    public short[] Accumulation;
    /// <summary>缓存对应的 90 格棋子摆放快照。</summary>
    public Piece[] Pieces;
    /// <summary>缓存中所有棋子的占位位棋盘。</summary>
    public Bitboard PieceBB;

    /// <summary>以偏置值初始化累加数组并清空棋子快照。</summary>
    public void Initialize(ReadOnlySpan<short> biases)
    {
        Accumulation = biases.ToArray();
        Pieces = new Piece[(int)Square.SquareNb];
        PieceBB = default;
    }

    /// <summary>将累加值重置为偏置值并清空棋子快照。</summary>
    public void Clear(ReadOnlySpan<short> biases)
    {
        biases.CopyTo(Accumulation);
        Array.Clear(Pieces);
        PieceBB = default;
    }
}

/// <summary>Finny Tables 缓存集合，按 PSQ 块、帅缓存槽与视角索引。</summary>
public sealed class AccumulatorCaches
{
    /// <summary>帅位置到 Finny 表缓存槽位的映射表。</summary>
    public static readonly byte[] KingCacheMaps =
    {
        0, 0, 0, 6, 0, 3, 0, 0, 0,
        0, 0, 0, 7, 1, 4, 0, 0, 0,
        0, 0, 0, 8, 2, 5, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 8, 2, 5, 0, 0, 0,
        0, 0, 0, 7, 1, 4, 0, 0, 0,
        0, 0, 0, 6, 0, 3, 0, 0, 0,
    };

    // 与 C++ entries[psqBlock][kingCacheIndex][perspective] 等价的扁平一维数组：
    // C# 多维数组元素不是可 ref 的变量，必须用一维数组才能原地修改缓存条目。
    // 每个 PSQ 块、视角组合的 Finny 表槽位总数（9 个常规槽 + 3 个特殊槽）。
    private const int CacheSlots = 9 + 3;
    private readonly AccumulatorCacheEntry[] _entries =
        new AccumulatorCacheEntry[K6H4.NumBlocks * CacheSlots * (int)Color.ColorNb];

    /// <summary>用特征变换器的偏置初始化全部 Finny 表缓存。</summary>
    public AccumulatorCaches(FeatureTransformer ft)
    {
        Clear(ft);
    }

    /// <summary>将所有缓存条目重置为偏置值并清空棋子快照。</summary>
    public void Clear(FeatureTransformer ft)
    {
        for (int i = 0; i < _entries.Length; ++i)
        {
            if (_entries[i].Accumulation == null)
                _entries[i].Initialize(ft.Biases);
            else
                _entries[i].Clear(ft.Biases);
        }
    }

    /// <summary>按 PSQ 块、帅缓存槽与视角获取缓存条目引用。</summary>
    public ref AccumulatorCacheEntry this[int psqBlock, int cacheIndex, Color perspective]
    {
        get
        {
            return ref _entries[(psqBlock * CacheSlots + cacheIndex) * (int)Color.ColorNb + (byte)perspective];
        }
    }
}

/// <summary>NNUE 累加器栈，与搜索的 make/unmake 同步 push/pop。</summary>
public unsafe sealed class AccumulatorStack
{
    /// <summary>累加器栈容量上限，等于最大搜索深度加一。</summary>
    public const int MaxSize = Values.MaxPly + 1;
    // 预分配的累加器栈数组，按走子层级索引。
    private readonly AccumulatorState[] _accumulators = new AccumulatorState[MaxSize];
    // 当前栈中有效累加器条目数。
    private int _size = 1;

    /// <summary>返回栈顶最新的累加器状态。</summary>
    public AccumulatorState Latest()
    {
        return _accumulators[_size - 1];
    }

    /// <summary>重置栈到初始单层状态并清除有效标记。</summary>
    public void Reset()
    {
        _accumulators[0].Dirties = default;
        _accumulators[0].Accumulator.ClearComputed();
        _size = 1;
    }

    /// <summary>压入新层并记录走子前块状态，返回其脏特征以便走子时填充。</summary>
    public ref Dirties Push(Position pos)
    {
        ref AccumulatorState st = ref _accumulators[_size++];
        st.Accumulator.ClearComputed();
        st.BlockBefore = K6H4.GetBlockState(pos);
        st.Dirties.DirtyThreats.Clear();
        return ref st.Dirties;
    }

    /// <summary>弹出栈顶层（撤销走子）。</summary>
    public void Pop()
    {
        _size--;
    }

    /// <summary>确保当前局面的黑白累加值有效，必要时增量更新或通过 Finny 表刷新。</summary>
    public void Evaluate(Position pos, FeatureTransformer ft, AccumulatorCaches cache)
    {
        int lastWhite = FindLastUsableAccumulator(Color.White, pos);
        int lastBlack = FindLastUsableAccumulator(Color.Black, pos);
        if (_accumulators[lastWhite].Accumulator.IsComputed(Color.White) &&
            _accumulators[lastBlack].Accumulator.IsComputed(Color.Black))
            ForwardUpdateIncrementalBoth(pos, ft, lastWhite, lastBlack);
        else
        {
            EvaluateSide(Color.White, pos, ft, cache, lastWhite);
            EvaluateSide(Color.Black, pos, ft, cache, lastBlack);
        }
    }

    /// <summary>单视角求值：可用层增量前推，否则刷新缓存后反向回推。</summary>
    private void EvaluateSide(Color perspective, Position pos, FeatureTransformer ft,
                              AccumulatorCaches cache, int lastUsable)
    {
        if (_accumulators[lastUsable].Accumulator.IsComputed(perspective))
            ForwardUpdateIncremental(perspective, pos, ft, lastUsable);
        else
        {
            UpdateAccumulatorRefreshCache(perspective, ft, pos, ref _accumulators[_size - 1], cache);
            BackwardUpdateIncremental(perspective, pos, ft, lastUsable);
        }
    }

    /// <summary>自顶向下查找指定视角最近可用层，块变化或帅移动时截断。</summary>
    private int FindLastUsableAccumulator(Color perspective, Position pos)
    {
        var psqBlock = new K6H4.K6H4Block((byte)K6H4.Block(pos, perspective),
                                          K6H4.MakeKingBucket(perspective, pos).Mirror);
        for (int curr = _size - 1; curr > 0; --curr)
        {
            if (_accumulators[curr].Accumulator.IsComputed(perspective))
                return curr;
            if (K6H4.RequiresRefresh(_accumulators[curr].Dirties.DirtyPiece, perspective,
                                     _accumulators[curr].BlockBefore[perspective], psqBlock))
                return curr;
        }
        return 0;
    }

    /// <summary>从已有层向后逐层增量前推单视角累加值。</summary>
    private void ForwardUpdateIncremental(Color perspective, Position pos, FeatureTransformer ft, int begin)
    {
        (int bucket, bool mirror) = K6H4.MakeKingBucket(perspective, pos);
        int psqBlock = K6H4.Block(pos, perspective);
        for (int next = begin + 1; next < _size; ++next)
            UpdateAccumulatorIncremental(perspective, ft, bucket, mirror, psqBlock, true,
                                         ref _accumulators[next], in _accumulators[next - 1]);
    }

    /// <summary>从最新层向前逐层反向增量回推单视角累加值。</summary>
    private void BackwardUpdateIncremental(Color perspective, Position pos, FeatureTransformer ft, int end)
    {
        (int bucket, bool mirror) = K6H4.MakeKingBucket(perspective, pos);
        int psqBlock = K6H4.Block(pos, perspective);
        for (int next = _size - 2; next >= end; --next)
            UpdateAccumulatorIncremental(perspective, ft, bucket, mirror, psqBlock, false,
                                         ref _accumulators[next], in _accumulators[next + 1]);
    }

    /// <summary>同时前推黑白两视角，公共层部分合并为单次双视角更新。</summary>
    private void ForwardUpdateIncrementalBoth(Position pos, FeatureTransformer ft, int whiteBegin, int blackBegin)
    {
        (int wBucket, bool wMirror) = K6H4.MakeKingBucket(Color.White, pos);
        (int bBucket, bool bMirror) = K6H4.MakeKingBucket(Color.Black, pos);
        int wBlock = K6H4.Block(pos, Color.White);
        int bBlock = K6H4.Block(pos, Color.Black);
        int sharedBegin = Math.Max(whiteBegin, blackBegin);

        for (int next = whiteBegin + 1; next <= sharedBegin; ++next)
            UpdateAccumulatorIncremental(Color.White, ft, wBucket, wMirror, wBlock, true,
                                         ref _accumulators[next], in _accumulators[next - 1]);
        for (int next = blackBegin + 1; next <= sharedBegin; ++next)
            UpdateAccumulatorIncremental(Color.Black, ft, bBucket, bMirror, bBlock, true,
                                         ref _accumulators[next], in _accumulators[next - 1]);
        for (int next = sharedBegin + 1; next < _size; ++next)
            UpdateAccumulatorIncrementalBoth(ft, wBucket, wMirror, bBucket, bMirror, wBlock, bBlock,
                                             ref _accumulators[next], in _accumulators[next - 1]);
    }

    /// <summary>按单视角脏特征增量更新目标层累加值并标记有效。</summary>
    private static void UpdateAccumulatorIncremental(Color perspective, FeatureTransformer ft,
                                                     int bucket, bool mirror, int psqBlock, bool forward,
                                                     ref AccumulatorState target, in AccumulatorState computed)
    {
        IndexList psqRemoved = default, psqAdded = default;
        IndexList thrRemoved = default, thrAdded = default;
        Dirties dirties = forward ? target.Dirties : computed.Dirties;
        if (forward)
        {
            FullThreats.AppendChangedIndices(perspective, mirror, dirties.DirtyThreats, ref thrRemoved, ref thrAdded);
            K6H4.AppendChangedIndices(perspective, bucket, mirror, dirties.DirtyPiece, ref psqRemoved, ref psqAdded);
        }
        else
        {
            FullThreats.AppendChangedIndices(perspective, mirror, dirties.DirtyThreats, ref thrAdded, ref thrRemoved);
            K6H4.AppendChangedIndices(perspective, bucket, mirror, dirties.DirtyPiece, ref psqAdded, ref psqRemoved);
        }
        ApplyCombined(perspective, ft, in computed, ref target,
                      psqAdded.Values[..psqAdded.Count], psqRemoved.Values[..psqRemoved.Count],
                      thrAdded.Values[..thrAdded.Count], thrRemoved.Values[..thrRemoved.Count],
                      ft.PsqWeights(psqBlock));
        target.Accumulator.SetComputed(perspective, true);
    }

    /// <summary>一次增量更新同时计算黑白两视角累加值。</summary>
    private static void UpdateAccumulatorIncrementalBoth(FeatureTransformer ft,
                                                         int wBucket, bool wMirror, int bBucket, bool bMirror,
                                                         int wBlock, int bBlock,
                                                         ref AccumulatorState target, in AccumulatorState computed)
    {
        IndexList wPsqR = default, wPsqA = default, bPsqR = default, bPsqA = default;
        K6H4.AppendChangedIndices(Color.White, wBucket, wMirror, in target.Dirties.DirtyPiece,
                                  ref wPsqR, ref wPsqA);
        K6H4.AppendChangedIndices(Color.Black, bBucket, bMirror, in target.Dirties.DirtyPiece,
                                  ref bPsqR, ref bPsqA);

        IndexList wThrR = default, wThrA = default, bThrR = default, bThrA = default;
        FullThreats.AppendChangedIndicesBoth(wMirror, bMirror, target.Dirties.DirtyThreats,
                                             ref wThrR, ref wThrA, ref bThrR, ref bThrA);

        ApplyCombined(Color.White, ft, in computed, ref target,
                      wPsqA.Values[..wPsqA.Count], wPsqR.Values[..wPsqR.Count],
                      wThrA.Values[..wThrA.Count], wThrR.Values[..wThrR.Count],
                      ft.PsqWeights(wBlock));
        ApplyCombined(Color.Black, ft, in computed, ref target,
                      bPsqA.Values[..bPsqA.Count], bPsqR.Values[..bPsqR.Count],
                      bThrA.Values[..bThrA.Count], bThrR.Values[..bThrR.Count],
                      ft.PsqWeights(bBlock));
        target.Accumulator.SetComputed(Color.White, true);
        target.Accumulator.SetComputed(Color.Black, true);
    }

    /// <summary>用 Finny 表缓存快速重算单视角累加值，并叠加当前全部活动威胁特征。</summary>
    private static void UpdateAccumulatorRefreshCache(Color perspective, FeatureTransformer ft,
                                                      Position pos, ref AccumulatorState accumulator,
                                                      AccumulatorCaches cache)
    {
        (int bucket, bool mirror) = K6H4.MakeKingBucket(perspective, pos);
        int cacheIndex = AccumulatorCaches.KingCacheMaps[(byte)pos.KingSquare(perspective)];
        if (cacheIndex < 3 && mirror)
            cacheIndex += 9;
        int psqBlock = K6H4.Block(pos, perspective);
        ref AccumulatorCacheEntry entry = ref cache[psqBlock, cacheIndex, perspective];
        ReadOnlySpan<sbyte> psqWeights = ft.PsqWeights(psqBlock);

        IndexList removed = default, added = default;
        Bitboard changedBB = GetChangedPieces(entry.Pieces, pos.PieceArray);
        Bitboard removedBB = changedBB & entry.PieceBB;
        Bitboard addedBB = changedBB & pos.Pieces();
        foreach (Square sq in removedBB.Squares())
            removed.Push((ushort)K6H4.MakeIndex(perspective, sq, entry.Pieces[(byte)sq], bucket, mirror));
        foreach (Square sq in addedBB.Squares())
            added.Push((ushort)K6H4.MakeIndex(perspective, sq, pos.PieceOn(sq), bucket, mirror));

        entry.PieceBB = pos.Pieces();
        pos.PieceArray.CopyTo(entry.Pieces);

        IndexList active = default;
        FullThreats.AppendActiveIndices(perspective, pos, ref active);

        accumulator.Accumulator.SetComputed(perspective, true);
        Span<short> entryAcc = entry.Accumulation;
        Span<short> targetAcc = accumulator.Accumulator.Accumulation(perspective);
        int blockOffset = psqBlock * (int)K6H4.BlockDimensions;
        ApplyIndicesInPlace(entryAcc, removed.Values[..removed.Count], ft.Weights, blockOffset, -1);
        ApplyIndicesInPlace(entryAcc, added.Values[..added.Count], ft.Weights, blockOffset, +1);
        entryAcc.CopyTo(targetAcc);
        ApplyIndicesInPlace(targetAcc, active.Values[..active.Count], ft.ThreatWeights, 0, +1);
    }

    /// <summary>复制已有累加值后依次减去删除特征、加上新增特征。</summary>
    private static void ApplyCombined(Color perspective, FeatureTransformer ft,
                                      in AccumulatorState from, ref AccumulatorState to,
                                      ReadOnlySpan<ushort> psqAdded, ReadOnlySpan<ushort> psqRemoved,
                                      ReadOnlySpan<ushort> thrAdded, ReadOnlySpan<ushort> thrRemoved,
                                      ReadOnlySpan<sbyte> psqWeights)
    {
        Span<short> src = from.Accumulator.Accumulation(perspective);
        Span<short> dst = to.Accumulator.Accumulation(perspective);
        src.CopyTo(dst);
        ApplyIndicesInPlace(dst, psqRemoved, psqWeights, 0, -1);
        ApplyIndicesInPlace(dst, thrRemoved, ft.ThreatWeights, 0, -1);
        ApplyIndicesInPlace(dst, psqAdded, psqWeights, 0, +1);
        ApplyIndicesInPlace(dst, thrAdded, ft.ThreatWeights, 0, +1);
    }

    /// <summary>
    /// 按特征索引整行更新 1024 维累加器；AVX2 下一次处理 16 通道，SSE2 回退一次 8 通道。
    /// int16 按通道回绕，与原先 int32 分块累加后截断为 short 的语义完全一致。
    /// </summary>
    private static void ApplyIndicesInPlace(Span<short> acc, ReadOnlySpan<ushort> indices,
                                            ReadOnlySpan<sbyte> weights, int indexOffset, int sign)
    {
        if (indices.IsEmpty) return;
        const int Dim = Accumulator.Dimensions;
        fixed (short* pAcc = acc)
        fixed (sbyte* pWeights = weights)
        {
            if (Vector256.IsHardwareAccelerated)
            {
                foreach (ushort rawIdx in indices)
                {
                    sbyte* row = pWeights + (indexOffset + rawIdx) * Dim;
                    for (int j = 0; j < Dim; j += 16)
                    {
                        Vector256<short> a = Vector256.Load(pAcc + j);
                        var (wLo, wHi) = Vector128.Widen(Vector128.Load(row + j));
                        Vector256<short> w = Vector256.Create(wLo, wHi);
                        Vector256.Store(sign > 0 ? Vector256.Add(a, w) : Vector256.Subtract(a, w), pAcc + j);
                    }
                }
            }
            else
            {
                foreach (ushort rawIdx in indices)
                {
                    sbyte* row = pWeights + (indexOffset + rawIdx) * Dim;
                    for (int j = 0; j < Dim; j += 8)
                    {
                        Vector128<short> a = Vector128.Load(pAcc + j);
                        Vector128<short> w = Vector128.Widen(Vector128.Load(row + j)).Item1;
                        Vector128.Store(sign > 0 ? Vector128.Add(a, w) : Vector128.Subtract(a, w), pAcc + j);
                    }
                }
            }
        }
    }

    /// <summary>比较新旧棋子摆放，返回发生变化的格子位棋盘。</summary>
    private static Bitboard GetChangedPieces(ReadOnlySpan<Piece> oldPieces, ReadOnlySpan<Piece> newPieces)
    {
        Bitboard changed = default;
        for (int sq = 0; sq < (int)Square.SquareNb; ++sq)
            if (oldPieces[sq] != newPieces[sq])
                changed |= Bitboards.SquareBb((Square)sq);
        return changed;
    }
}
