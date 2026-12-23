// 移植自 Pikafish/src/nnue/nnue_common.h
namespace KFramework.Pikafish.Engine.NNUE;

public static class NnueCommon
{
    public const uint Version = 0x6A448AFAu;
    public const int WeightScaleBits = 6;
    public const int FtMaxVal = 255;
    public const int HiddenOneVal = 128;
    public const int CacheLineSize = 64;
    public const int MaxSimdWidth = 32;

    // 架构常量（nnue_architecture.h）
    public const uint L1 = 1024;
    public const int L2 = 32;
    public const int L3 = 32;
    public const uint RawLayerStacks = 32;
    public const uint LayerStacks = 32;
    public const uint LayerStackTableHash = 0x5A7AB1E5u;

    public static int CeilToMultiple(int n, int baseValue) => (n + baseValue - 1) / baseValue * baseValue;
    public static uint CeilToMultiple(uint n, uint baseValue) => (n + baseValue - 1) / baseValue * baseValue;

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

    public static uint Rotl(uint v, int shift) => (v << shift) | (v >> (32 - shift));
}
