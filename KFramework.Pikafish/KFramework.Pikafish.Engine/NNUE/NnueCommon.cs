// 移植自 Pikafish/src/nnue/nnue_common.h
namespace KFramework.Pikafish.Engine.NNUE;

public static class NnueCommon
{
    /// <summary>NNUE 权重文件格式版本号。</summary>
    public const uint Version = 0x6A448AFAu;
    /// <summary>权重缩放位数。</summary>
    public const int WeightScaleBits = 6;
    /// <summary>特征变换器激活的截断上限。</summary>
    public const int FtMaxVal = 255;
    /// <summary>隐藏层激活单位值（128），用于输出缩放。</summary>
    public const int HiddenOneVal = 128;
    /// <summary>缓存行字节大小。</summary>
    public const int CacheLineSize = 64;
    /// <summary>SIMD 对齐采用的最大宽度（字节）。</summary>
    public const int MaxSimdWidth = 32;

    // 架构常量（nnue_architecture.h）
    /// <summary>第一层输入/累加器维度。</summary>
    public const uint L1 = 1024;
    /// <summary>第一层全连接输出维度。</summary>
    public const int L2 = 32;
    /// <summary>第二层全连接输出维度。</summary>
    public const int L3 = 32;
    /// <summary>文件格式中原始层栈槽位数量。</summary>
    public const uint RawLayerStacks = 32;
    /// <summary>实际使用的层栈数量上限。</summary>
    public const uint LayerStacks = 32;
    /// <summary>层栈映射表的固定哈希标识。</summary>
    public const uint LayerStackTableHash = 0x5A7AB1E5u;

    /// <summary>将整数向上取整到指定基数的倍数。</summary>
    public static int CeilToMultiple(int n, int baseValue)
    {
        return (n + baseValue - 1) / baseValue * baseValue;
    }
    /// <summary>将无符号整数向上取整到指定基数的倍数。</summary>
    public static uint CeilToMultiple(uint n, uint baseValue)
    {
        return (n + baseValue - 1) / baseValue * baseValue;
    }

    /// <summary>等价于 C++ FeatureTransformer::combine_hash 的位旋转异或。</summary>
    public static uint CombineHash(params uint[] hashes)
    {
        uint hash = 0;
        foreach (uint h in hashes)
        {
            hash = (hash << 1) | (hash >> 31);
            hash ^= h;
        }
        return hash;
    }

    /// <summary>32 位循环左移。</summary>
    public static uint Rotl(uint v, int shift)
    {
        return (v << shift) | (v >> (32 - shift));
    }
}
