// 移植自 Pikafish/src/nnue/nnue_feature_transformer.h
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.NNUE.Features;

namespace KFramework.Pikafish.Engine.NNUE;

/// <summary>
/// 将 K6H4（PSQ）与 FullThreats 两类特征的增量累加器转换为 1024 维网络输入。
/// 权重布局与 C++ 通用标量构建一致（PackusEpi16Order 恒等，无需运行时重排）。
/// </summary>
public sealed class FeatureTransformer
{
    /// <summary>每视角累加器维度（L1），单视角压缩输出其一半。</summary>
    public const int HalfDimensions = (int)NnueCommon.L1;
    /// <summary>FullThreats 威胁特征的输入维度。</summary>
    public const int ThreatInputDimensions = (int)FullThreats.Dimensions;
    /// <summary>K6H4 位置特征的输入维度。</summary>
    public const int PsqDimensions = (int)K6H4.Dimensions;
    /// <summary>特征变换器的总输入维度（位置特征 + 威胁特征）。</summary>
    public const int InputDimensions = PsqDimensions + ThreatInputDimensions;
    /// <summary>特征变换器输出维度，等于每视角累加器维度。</summary>
    public const int OutputDimensions = HalfDimensions;
    /// <summary>威胁权重数组的元素总数。</summary>
    public const int ThreatWeightSize = ThreatInputDimensions * HalfDimensions;
    /// <summary>变换后输出缓冲区大小（字节）。</summary>
    public const int BufferSize = OutputDimensions;

    /// <summary>1024 维输出偏置。</summary>
    public readonly short[] Biases = new short[HalfDimensions];
    /// <summary>威胁特征权重，按 [特征][输出维度] 存放。</summary>
    public readonly sbyte[] ThreatWeights = new sbyte[ThreatWeightSize];
    /// <summary>位置特征权重，按 [PSQ 特征][输出维度] 存放。</summary>
    public readonly sbyte[] Weights = new sbyte[HalfDimensions * PsqDimensions];

    /// <summary>计算特征变换器的架构哈希值。</summary>
    public static uint GetHashValue()
    {
        return NnueCommon.CombineHash(FullThreats.HashValue, K6H4.HashValue)
             ^ (uint)(OutputDimensions * 2);
    }

    /// <summary>从权重流读取偏置、威胁权重与位置权重。</summary>
    public void ReadParameters(ReadOnlySpan<byte> stream, ref int offset)
    {
        for (int i = 0; i < HalfDimensions; ++i)
        {
            Biases[i] = BinaryPrimitives.ReadInt16LittleEndian(stream.Slice(offset, 2));
            offset += 2;
        }
        int threatBytes = ThreatWeightSize;
        stream.Slice(offset, threatBytes).CopyTo(MemoryMarshal.AsBytes(ThreatWeights.AsSpan()));
        offset += threatBytes;
        int psqBytes = Weights.Length;
        stream.Slice(offset, psqBytes).CopyTo(MemoryMarshal.AsBytes(Weights.AsSpan()));
        offset += psqBytes;
    }

    /// <summary>返回指定 PSQ 块对应的权重切片。</summary>
    public ReadOnlySpan<sbyte> PsqWeights(int block)
    {
        int start = (int)K6H4.BlockOffset(block) * HalfDimensions;
        return Weights.AsSpan(start, (int)K6H4.BlockDimensions * HalfDimensions);
    }

    /// <summary>求值累加器并变换为 1024 维网络输入，同时记录非零块信息。</summary>
    public void Transform(Position pos, AccumulatorStack accumulatorStack, AccumulatorCaches cache,
                          Span<byte> output, ref NnzInfo nnzInfo)
    {
        accumulatorStack.Evaluate(pos, this, cache);
        AccumulatorState latest = accumulatorStack.Latest();
        Color us = pos.SideToMove;
        Color[] perspectives = { us, us.Flip() };
        for (int p = 0; p < 2; ++p)
            TransformPerspective(latest.Accumulator.Accumulation(perspectives[p]), output, p, ref nnzInfo);
    }

    /// <summary>对单视角累加值截断并两半相乘压缩，输出 512 字节特征。</summary>
    private static void TransformPerspective(ReadOnlySpan<short> accumulation, Span<byte> output,
                                             int perspective, ref NnzInfo nnzInfo)
    {
        int offset = (HalfDimensions / 2) * perspective;
        for (int j = 0; j < HalfDimensions / 2; ++j)
        {
            int sum0 = Math.Clamp((int)accumulation[j], 0, NnueCommon.FtMaxVal);
            int sum1 = Math.Clamp((int)accumulation[j + HalfDimensions / 2], 0, NnueCommon.FtMaxVal);
            output[offset + j] = (byte)((uint)(sum0 * sum1) / 512);
        }
        nnzInfo.Record(output, perspective);
    }

    /// <summary>计算包含全部权重与架构哈希的内容哈希。</summary>
    public ulong GetContentHash()
    {
        ulong h = 0;
        HashUtil.Combine(ref h, HashUtil.HashBytes(MemoryMarshal.AsBytes(Biases.AsSpan())));
        HashUtil.Combine(ref h, HashUtil.HashBytes(MemoryMarshal.AsBytes(Weights.AsSpan())));
        HashUtil.Combine(ref h, HashUtil.HashBytes(MemoryMarshal.AsBytes(ThreatWeights.AsSpan())));
        HashUtil.Combine(ref h, GetHashValue());
        return h;
    }
}
