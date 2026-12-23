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
    public const int HalfDimensions = (int)NnueCommon.L1;
    public const int ThreatInputDimensions = (int)FullThreats.Dimensions;
    public const int PsqDimensions = (int)K6H4.Dimensions;
    public const int InputDimensions = PsqDimensions + ThreatInputDimensions;
    public const int OutputDimensions = HalfDimensions;
    public const int ThreatWeightSize = ThreatInputDimensions * HalfDimensions;
    public const int BufferSize = OutputDimensions;

    public readonly short[] Biases = new short[HalfDimensions];
    public readonly sbyte[] ThreatWeights = new sbyte[ThreatWeightSize];
    public readonly sbyte[] Weights = new sbyte[HalfDimensions * PsqDimensions];

    public static uint GetHashValue()
    {
        return NnueCommon.CombineHash(FullThreats.HashValue, K6H4.HashValue)
             ^ (uint)(OutputDimensions * 2);
    }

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

    public ReadOnlySpan<sbyte> PsqWeights(int block)
    {
        int start = (int)K6H4.BlockOffset(block) * HalfDimensions;
        return Weights.AsSpan(start, (int)K6H4.BlockDimensions * HalfDimensions);
    }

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
