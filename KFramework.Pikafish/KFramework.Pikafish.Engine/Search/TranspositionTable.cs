// 移植自 Pikafish/src/tt.h、tt.cpp（3 项簇 + 代际替换 + 21 位键打包，32 字节簇）
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>置换表探测返回的数据快照。</summary>
public readonly struct TTData
{
    // 存储的最佳着法
    public readonly Move Move;
    // 存储的搜索分值
    // 存储的静态评估值
    public readonly int Value, Eval;
    // 存储的搜索深度
    public readonly int Depth;
    // 分值边界类型
    public readonly Bound Bound;
    // 是否为主变节点
    public readonly bool IsPv;

    /// <summary>创建置换表数据快照。</summary>
    public TTData(Move move, int value, int eval, int depth, Bound bound, bool isPv)
    {
        Move = move; Value = value; Eval = eval; Depth = depth; Bound = bound; IsPv = isPv;
    }
}

/// <summary>置换表：ClusterSize=3，32 字节簇，与 C++ TranspositionTable 完全一致。</summary>
public sealed class TranspositionTable
{
    // 每个簇包含的条目数
    public const int ClusterSize = 3;
    // 簇内打包的低位键位数
    private const int KeyBits = 21;
    // 低 21 位键掩码
    private const ulong KeyMask = (1UL << KeyBits) - 1;
    // 代际编号掩码（5 位）
    private const byte GenerationMask = 0x1F;
    // 每个簇的字节数
    private const int ClusterBytes = 32;

    // 探测未命中时返回的默认空数据
    private static readonly TTData MissData =
        new(Move.None, Values.None, Values.None, Values.DepthNone, Bound.None, false);

    // 置换表簇数组
    private Cluster[] _table = Array.Empty<Cluster>();
    // 当前搜索代际编号
    private byte _generation;



    // 置换表条目（8 字节）
    private struct TTEntry
    {
        // 与 C++ TTEntry 相同的 8 字节字段布局
        // 存储深度（相对 DepthNone 的 8 位偏移）
        public byte Depth8;
        // 代际编号、边界类型与 PV 标志打包
        public byte GenBound8;
        // 存储着法的 16 位编码
        public ushort Move16;
        // 存储的搜索分值
        public short Value16;
        // 存储的静态评估值
        public short Eval16;

        // 条目是否已被占用
        public readonly bool IsOccupied
        {
            get
            {
                return Depth8 != 0;
            }
        }
        // 计算条目相对当前代际的年龄
        public readonly byte RelativeAge(byte generation)
        {
            return (byte)((generation - GenBound8) & GenerationMask);
        }
    }

    // 置换表簇：一个 64 位键打包与 3 个条目
    private struct Cluster
    {
        public ulong Keys; // 3 个 21 位低位键打包
        // 第一个条目
        // 第二个条目
        // 第三个条目
        public TTEntry E0, E1, E2;
    }

    /// <summary>置换表表观大小（MB）。</summary>
    public int SizeMb { get; private set; }
    /// <summary>当前搜索代际编号。</summary>
    public byte Generation
    {
        get
        {
            return _generation;
        }
    }

    /// <summary>按指定大小（MB）重新分配并清空置换表。</summary>
    public void Resize(int mbSize)
    {
        SizeMb = Math.Max(1, mbSize);
        int count = (int)((long)SizeMb * 1024 * 1024 / ClusterBytes);
        _table = new Cluster[count];
        _generation = 0;
    }

    /// <summary>清空置换表内容并重置代际。</summary>
    public void Clear()
    {
        Array.Clear(_table);
        _generation = 0;
    }

    /// <summary>开始新搜索时递增代际编号。</summary>
    public void NewSearch()
    {
        _generation = (byte)((_generation + 1) & GenerationMask);
    }

    /// <summary>统计样本簇的占用率（千分比），可限定最大代际年龄。</summary>
    public int HashFull(int maxAge = 0)
    {
        int cnt = 0;
        int limit = Math.Min(1000, _table.Length);
        for (int i = 0; i < limit; ++i)
        {
            for (int j = 0; j < ClusterSize; ++j)
            {
                ref TTEntry e = ref EntryAt(ref _table[i], j);
                if (e.IsOccupied && e.RelativeAge(_generation) <= maxAge)
                    cnt++;
            }
        }
        return cnt / ClusterSize;
    }

    // 对应 C++ mul_hi64(key, clusterCount)
    private int ClusterIndex(ulong key)
    {
        return (int)(ulong)(((UInt128)key * (ulong)(uint)_table.Length) >> 64);
    }

    /// <summary>探测键对应的簇与条目，返回命中数据或待替换位置。</summary>
    public bool Probe(ulong key, out TTData data, out int clusterIndex, out int entryIndex)
    {
        clusterIndex = ClusterIndex(key);
        ref Cluster cl = ref _table[clusterIndex];
        ulong key21 = key & KeyMask;

        // 与 C++ 位技巧一致：查找最低位的 21 位块匹配项
        int match = -1;
        for (int i = 0; i < ClusterSize; ++i)
        {
            ulong stored = (cl.Keys >> (KeyBits * i)) & KeyMask;
            if (stored == key21)
            {
                match = i;
                break;
            }
        }

        if (match >= 0)
        {
            ref TTEntry e = ref EntryAt(ref cl, match);
            if (e.Depth8 != 0)
            {
                data = new TTData(
                    new Move(e.Move16),
                    e.Value16,
                    e.Eval16,
                    Values.DepthNone + e.Depth8,
                    (Bound)((e.GenBound8 >> 5) & 3),
                    (e.GenBound8 & 0x80) != 0);
                entryIndex = match;
                return true;
            }
            // 命中键但条目未占用
            data = MissData;
            entryIndex = match;
            return false;
        }

        // 找出替换项：depth8 - 8 * relative_age 最小者，并列时保留下标较小者
        int replace = 0;
        int replaceValue = EntryAt(ref cl, 0).Depth8 - 8 * EntryAt(ref cl, 0).RelativeAge(_generation);
        for (int i = 1; i < ClusterSize; ++i)
        {
            ref TTEntry e = ref EntryAt(ref cl, i);
            int value = e.Depth8 - 8 * e.RelativeAge(_generation);
            if (replaceValue > value)
            {
                replace = i;
                replaceValue = value;
            }
        }

        data = MissData;
        entryIndex = replace;
        return false;
    }

    /// <summary>向指定簇条目写入搜索结果，必要时按替换策略保留旧着法。</summary>
    public void Write(int clusterIndex, int entryIndex, ulong key, int value, bool pv, Bound bound,
                      int depth, Move move, int eval)
    {
        ref Cluster cl = ref _table[clusterIndex];
        ref TTEntry e = ref EntryAt(ref cl, entryIndex);
        int shift = KeyBits * entryIndex;
        ulong keys = cl.Keys;
        ulong keyDiff = ((keys >> shift) ^ key) & KeyMask;

        // 保留旧 ttMove
        if (move.Raw() != 0 || keyDiff != 0)
            e.Move16 = move.Raw();

        if (bound == Bound.Exact || keyDiff != 0
            || depth - Values.DepthNone + 2 * (pv ? 1 : 0) > e.Depth8 - 4
            || e.RelativeAge(_generation) != 0)
        {
            cl.Keys = keys ^ (keyDiff << shift);
            e.Depth8 = (byte)Math.Clamp(depth - Values.DepthNone, 0, 255);
            e.GenBound8 = (byte)(_generation | ((byte)bound << 5) | (pv ? 0x80 : 0));
            e.Value16 = (short)value;
            e.Eval16 = (short)eval;
        }
        else if (e.Depth8 + Values.DepthNone >= 5
                 && (Bound)((e.GenBound8 >> 5) & 3) != Bound.Exact)
        {
            // 二级老化：对杀棋类条目递减深度
            short v16 = e.Value16;
            if (Math.Abs((int)v16) < Values.Infinite && Values.IsDecisive(v16))
                e.Depth8 = (byte)Math.Max((int)e.Depth8 - 1, 0);
        }
    }

    /// <summary>降低指定条目深度以施加惩罚。</summary>
    public void Penalize(int clusterIndex, int entryIndex, int penalty)
    {
        ref TTEntry e = ref EntryAt(ref _table[clusterIndex], entryIndex);
        e.Depth8 = (byte)Math.Max((int)e.Depth8 - penalty, 0);
    }

    // 按下标获取簇内条目引用
    private static ref TTEntry EntryAt(ref Cluster cl, int i)
    {
        if (i == 0) return ref cl.E0;
        if (i == 1) return ref cl.E1;
        return ref cl.E2;
    }
}
