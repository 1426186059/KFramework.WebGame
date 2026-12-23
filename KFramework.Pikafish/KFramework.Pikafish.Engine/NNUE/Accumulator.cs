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

public unsafe struct Accumulator
{
    public const int Dimensions = (int)NnueCommon.L1;
    private fixed short _accumulation[2 * Dimensions];
    private bool _computedWhite;
    private bool _computedBlack;

    public Span<short> Accumulation(Color c) =>
        MemoryMarshal.CreateSpan(ref _accumulation[(byte)c * Dimensions], Dimensions);

    public bool IsComputed(Color c) => c == Color.White ? _computedWhite : _computedBlack;
    public void SetComputed(Color c, bool value)
    {
        if (c == Color.White) _computedWhite = value;
        else _computedBlack = value;
    }

    public void ClearComputed()
    {
        _computedWhite = false;
        _computedBlack = false;
    }
}

public struct AccumulatorState
{
    public Accumulator Accumulator;
    public Dirties Dirties;
    public K6H4.BlockState BlockBefore;
}

/// <summary>Finny Tables 缓存条目：按 PSQ 块、王缓存槽、视角缓存累加器与棋子摆放。</summary>
public struct AccumulatorCacheEntry
{
    public short[] Accumulation;
    public Piece[] Pieces;
    public Bitboard PieceBB;

    public void Initialize(ReadOnlySpan<short> biases)
    {
        Accumulation = biases.ToArray();
        Pieces = new Piece[(int)Square.SquareNb];
        PieceBB = default;
    }

    public void Clear(ReadOnlySpan<short> biases)
    {
        biases.CopyTo(Accumulation);
        Array.Clear(Pieces);
        PieceBB = default;
    }
}

public sealed class AccumulatorCaches
{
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
    private const int CacheSlots = 9 + 3;
    private readonly AccumulatorCacheEntry[] _entries =
        new AccumulatorCacheEntry[K6H4.NumBlocks * CacheSlots * (int)Color.ColorNb];

    public AccumulatorCaches(FeatureTransformer ft) => Clear(ft);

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

    public ref AccumulatorCacheEntry this[int psqBlock, int cacheIndex, Color perspective] =>
        ref _entries[(psqBlock * CacheSlots + cacheIndex) * (int)Color.ColorNb + (byte)perspective];
}

/// <summary>NNUE 累加器栈，与搜索的 make/unmake 同步 push/pop。</summary>
public unsafe sealed class AccumulatorStack
{
    public const int MaxSize = Values.MaxPly + 1;
    private readonly AccumulatorState[] _accumulators = new AccumulatorState[MaxSize];
    private int _size = 1;

    public AccumulatorState Latest() => _accumulators[_size - 1];

    public void Reset()
    {
        _accumulators[0].Dirties = default;
        _accumulators[0].Accumulator.ClearComputed();
        _size = 1;
    }

    public ref Dirties Push(Position pos)
    {
        ref AccumulatorState st = ref _accumulators[_size++];
        st.Accumulator.ClearComputed();
        st.BlockBefore = K6H4.GetBlockState(pos);
        st.Dirties.DirtyThreats.Clear();
        return ref st.Dirties;
    }

    public void Pop() => _size--;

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

    private void ForwardUpdateIncremental(Color perspective, Position pos, FeatureTransformer ft, int begin)
    {
        (int bucket, bool mirror) = K6H4.MakeKingBucket(perspective, pos);
        int psqBlock = K6H4.Block(pos, perspective);
        for (int next = begin + 1; next < _size; ++next)
            UpdateAccumulatorIncremental(perspective, ft, bucket, mirror, psqBlock, true,
                                         ref _accumulators[next], in _accumulators[next - 1]);
    }

    private void BackwardUpdateIncremental(Color perspective, Position pos, FeatureTransformer ft, int end)
    {
        (int bucket, bool mirror) = K6H4.MakeKingBucket(perspective, pos);
        int psqBlock = K6H4.Block(pos, perspective);
        for (int next = _size - 2; next >= end; --next)
            UpdateAccumulatorIncremental(perspective, ft, bucket, mirror, psqBlock, false,
                                         ref _accumulators[next], in _accumulators[next + 1]);
    }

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

    private static Bitboard GetChangedPieces(ReadOnlySpan<Piece> oldPieces, ReadOnlySpan<Piece> newPieces)
    {
        Bitboard changed = default;
        for (int sq = 0; sq < (int)Square.SquareNb; ++sq)
            if (oldPieces[sq] != newPieces[sq])
                changed |= (Square)sq;
        return changed;
    }
}
