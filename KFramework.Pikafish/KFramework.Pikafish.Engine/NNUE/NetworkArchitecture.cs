// 移植自 Pikafish/src/nnue/nnue_architecture.h
using System.Buffers.Binary;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.NNUE.Layers;

namespace KFramework.Pikafish.Engine.NNUE;

/// <summary>
/// 单个层栈的前向网络：fc_0(1024→32) → sqr/clip → fc_1(64→32) → sqr/clip → fc_2(128→1) + skip。
/// </summary>
public sealed class NetworkArchitecture
{
    public const int TransformedFeatureDimensions = (int)NnueCommon.L1;
    public const int FC_0_OUTPUTS = NnueCommon.L2;
    public const int FC_1_OUTPUTS = NnueCommon.L3;

    public readonly AffineTransformSparseInput Fc0 = new(TransformedFeatureDimensions, FC_0_OUTPUTS);
    public readonly AffineTransform Fc1 = new(FC_0_OUTPUTS * 2, FC_1_OUTPUTS);
    public readonly AffineTransform Fc2 = new(FC_0_OUTPUTS * 2 + FC_1_OUTPUTS * 2, 1);

    private readonly int[] _fc0Out = new int[NnueCommon.CeilToMultiple(FC_0_OUTPUTS, NnueCommon.MaxSimdWidth)];
    private readonly int[] _fc1Out = new int[NnueCommon.CeilToMultiple(FC_1_OUTPUTS, NnueCommon.MaxSimdWidth)];
    private readonly int[] _fc2Out = new int[1];
    private readonly byte[] _concat = new byte[NnueCommon.CeilToMultiple(FC_0_OUTPUTS * 2 + FC_1_OUTPUTS * 2, 32)];

    public static uint GetHashValue()
    {
        unchecked
        {
            uint hashValue = 0xEC42E90Du ^ (uint)(TransformedFeatureDimensions * 2);
            hashValue = AffineTransformSparseInput.GetHashValue(hashValue, FC_0_OUTPUTS);
            hashValue = Activations.ActivationHash(hashValue); // ac_0
            hashValue = AffineTransform.GetHashValue(hashValue, FC_1_OUTPUTS);
            hashValue = Activations.ActivationHash(hashValue); // ac_1
            hashValue = AffineTransform.GetHashValue(hashValue, 1);
            return hashValue;
        }
    }

    public bool ReadParameters(ReadOnlySpan<byte> stream, ref int offset)
    {
        Fc0.ReadParameters(stream, ref offset);
        Fc1.ReadParameters(stream, ref offset);
        Fc2.ReadParameters(stream, ref offset);
        return true;
    }

    public int Propagate(ReadOnlySpan<byte> transformedFeatures, in NnzInfo nnzInfo)
    {
        Fc0.Propagate(transformedFeatures, _fc0Out, nnzInfo);
        Activations.SqrClippedReLU(_fc0Out.AsSpan(0, FC_0_OUTPUTS), _concat.AsSpan(0, FC_0_OUTPUTS),
                                   NnueCommon.WeightScaleBits + 1);
        Activations.ClippedReLU(_fc0Out.AsSpan(0, FC_0_OUTPUTS), _concat.AsSpan(FC_0_OUTPUTS, FC_0_OUTPUTS),
                                NnueCommon.WeightScaleBits + 1);

        Fc1.Propagate(_concat.AsSpan(0, FC_0_OUTPUTS * 2), _fc1Out);
        int sqr1Offset = FC_0_OUTPUTS * 2;
        int clip1Offset = sqr1Offset + FC_1_OUTPUTS;
        Activations.SqrClippedReLU(_fc1Out.AsSpan(0, FC_1_OUTPUTS), _concat.AsSpan(sqr1Offset, FC_1_OUTPUTS),
                                   NnueCommon.WeightScaleBits);
        Activations.ClippedReLU(_fc1Out.AsSpan(0, FC_1_OUTPUTS), _concat.AsSpan(clip1Offset, FC_1_OUTPUTS),
                                NnueCommon.WeightScaleBits);

        Fc2.Propagate(_concat.AsSpan(0, FC_0_OUTPUTS * 2 + FC_1_OUTPUTS * 2), _fc2Out);

        int fwdOut = _fc2Out[0];
        int skip0 = _fc0Out[FC_0_OUTPUTS - 2] - _fc0Out[FC_0_OUTPUTS - 1];
        fwdOut += skip0;

        const long multiplier = 600;
        const long denominator = (long)NnueCommon.HiddenOneVal * (1L << NnueCommon.WeightScaleBits) * 2;
        return (int)(fwdOut * multiplier / denominator);
    }

    public ulong GetContentHash()
    {
        ulong h = 0;
        HashUtil.Combine(ref h, Fc0.GetContentHash());
        HashUtil.Combine(ref h, Activations.ActivationHash(0));
        HashUtil.Combine(ref h, Activations.ActivationHash(0));
        HashUtil.Combine(ref h, Fc1.GetContentHash());
        HashUtil.Combine(ref h, Activations.ActivationHash(0));
        HashUtil.Combine(ref h, Fc2.GetContentHash());
        HashUtil.Combine(ref h, GetHashValue());
        return h;
    }
}
