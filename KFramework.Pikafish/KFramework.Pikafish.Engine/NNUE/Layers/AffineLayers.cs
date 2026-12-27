// 移植自 Pikafish/src/nnue/layers/affine_transform_sparse_input.h、affine_transform.h、
// clipped_relu.h、sqr_clipped_relu.h
// 权重统一采用 C++ ChunkSize=4 的 scrambled 布局：
//   weights[chunk * OutputDimensions * 4 + output * 4 + byteInChunk]
// 与 C++ AVX2/SSSE3 构建 (get_weight_index_scrambled) 完全一致。
using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.NNUE.Layers;

/// <summary>带稀疏非零块跳过的全连接层（fc_0）。</summary>
public unsafe sealed class AffineTransformSparseInput
{
    /// <summary>分块字节大小（4）。</summary>
    public const int ChunkSize = 4;
    /// <summary>输入维度。</summary>
    public readonly int InputDimensions;
    /// <summary>输出维度。</summary>
    public readonly int OutputDimensions;
    /// <summary>按 SIMD 宽度对齐后的输入维度。</summary>
    public readonly int PaddedInputDimensions;
    /// <summary>各输出神经元的 int32 偏置。</summary>
    public readonly int[] Biases;
    public readonly byte[] Weights; // 长度 = OutputDimensions * PaddedInputDimensions

    /// <summary>按输入/输出维度分配偏置与分块权重数组。</summary>
    public AffineTransformSparseInput(int inDims, int outDims)
    {
        InputDimensions = inDims;
        OutputDimensions = outDims;
        PaddedInputDimensions = NnueCommon.CeilToMultiple(inDims, NnueCommon.MaxSimdWidth);
        Biases = new int[outDims];
        Weights = new byte[outDims * PaddedInputDimensions];
    }

    /// <summary>以默认输出维度计算层架构哈希。</summary>
    public static uint GetHashValue(uint prevHash)
    {
        return GetHashValue(prevHash, OutputDimensionsConst);
    }

    /// <summary>按给定输出维度计算层架构哈希。</summary>
    public static uint GetHashValue(uint prevHash, int outputDims)
    {
        uint v = 0xCC03DAE4u + (uint)outputDims;
        v ^= prevHash >> 1;
        v ^= prevHash << 31;
        return v;
    }

    // 第一层默认输出维度常量。
    private const int OutputDimensionsConst = 32;

    /// <summary>读取偏置并按 ChunkSize=4 重排权重。</summary>
    public void ReadParameters(ReadOnlySpan<byte> stream, ref int offset)
    {
        for (int i = 0; i < OutputDimensions; ++i)
        {
            Biases[i] = BinaryPrimitives.ReadInt32LittleEndian(stream.Slice(offset, 4));
            offset += 4;
        }
        // 文件布局为 [output][input]，内存中按 C++ get_weight_index_scrambled 重排为
        // [input / 4][output][input % 4]（ChunkSize = 4）。
        int outStride = OutputDimensions * 4;
        for (int o = 0; o < OutputDimensions; ++o)
        {
            ReadOnlySpan<byte> row = stream.Slice(offset, PaddedInputDimensions);
            for (int inp = 0; inp < PaddedInputDimensions; ++inp)
                Weights[(inp >> 2) * outStride + o * 4 + (inp & 3)] = row[inp];
            offset += PaddedInputDimensions;
        }
    }

    /// <summary>依据非零块位图稀疏跳块计算全连接输出。</summary>
    public void Propagate(ReadOnlySpan<byte> input, Span<int> output, in NnzInfo nnz)
    {
        Biases.CopyTo(output);
        ReadOnlySpan<byte> bitset = nnz.Bitset;
        int outChunks = OutputDimensions / 4;

        for (int k = 0; k < InputDimensions / 256; ++k)
        {
            ulong bits = BinaryPrimitives.ReadUInt64LittleEndian(bitset.Slice(k * 8, 8));
            int baseChunk = k * 64;
            while (bits != 0)
            {
                // 最低置位位下标（当前稀疏输入块索引），随后 bits &= bits - 1 清除该位继续遍历。
                int bit = BitOperations.TrailingZeroCount(bits);
                bits &= bits - 1;
                int chunk = baseChunk + bit;
                ReadOnlySpan<byte> in4 = input.Slice(chunk * 4, 4);
                ReadOnlySpan<byte> row = Weights.AsSpan(chunk * OutputDimensions * 4, outChunks * 16);
                fixed (int* pOut = output)
                    for (int o = 0; o < outChunks; ++o)
                    {
                        Vector128<int> sum = NnueSimd.DotProduct4x4(in4, row.Slice(o * 16, 16));
                        Vector128<int> acc = Vector128.Load(pOut + o * 4);
                        Vector128.Store(Vector128.Add(acc, sum), pOut + o * 4);
                    }
            }
        }
    }

    /// <summary>计算该层偏置、权重与架构哈希的内容哈希。</summary>
    public ulong GetContentHash()
    {
        ulong h = 0;
        HashUtil.Combine(ref h, HashUtil.HashBytes(MemoryMarshal.AsBytes(Biases.AsSpan())));
        HashUtil.Combine(ref h, HashUtil.HashBytes(Weights));
        HashUtil.Combine(ref h, GetHashValue(0, OutputDimensions));
        return h;
    }
}

/// <summary>稠密小全连接层（fc_1、fc_2），使用相同的 4 字节分块权重布局。</summary>
public unsafe sealed class AffineTransform
{
    /// <summary>输入维度。</summary>
    public readonly int InputDimensions;
    /// <summary>输出维度。</summary>
    public readonly int OutputDimensions;
    /// <summary>按 SIMD 宽度对齐后的输入维度。</summary>
    public readonly int PaddedInputDimensions;
    /// <summary>各输出神经元的 int32 偏置。</summary>
    public readonly int[] Biases;
    /// <summary>按 4 字节分块重排的权重数组。</summary>
    public readonly byte[] Weights;

    /// <summary>按输入/输出维度分配偏置与分块权重数组。</summary>
    public AffineTransform(int inDims, int outDims)
    {
        InputDimensions = inDims;
        OutputDimensions = outDims;
        PaddedInputDimensions = NnueCommon.CeilToMultiple(inDims, NnueCommon.MaxSimdWidth);
        Biases = new int[outDims];
        Weights = new byte[outDims * PaddedInputDimensions];
    }

    /// <summary>按给定输出维度计算层架构哈希。</summary>
    public static uint GetHashValue(uint prevHash, int outputDims)
    {
        uint v = 0xCC03DAE4u + (uint)outputDims;
        v ^= prevHash >> 1;
        v ^= prevHash << 31;
        return v;
    }

    /// <summary>读取偏置并按 ChunkSize=4 重排权重。</summary>
    public void ReadParameters(ReadOnlySpan<byte> stream, ref int offset)
    {
        for (int i = 0; i < OutputDimensions; ++i)
        {
            Biases[i] = BinaryPrimitives.ReadInt32LittleEndian(stream.Slice(offset, 4));
            offset += 4;
        }
        // 与 C++ get_weight_index_scrambled 一致：文件 [output][input] → 内存 [input / 4][output][input % 4]。
        int outStride = OutputDimensions * 4;
        for (int o = 0; o < OutputDimensions; ++o)
        {
            ReadOnlySpan<byte> row = stream.Slice(offset, PaddedInputDimensions);
            for (int inp = 0; inp < PaddedInputDimensions; ++inp)
                Weights[(inp >> 2) * outStride + o * 4 + (inp & 3)] = row[inp];
            offset += PaddedInputDimensions;
        }
    }

    /// <summary>计算稠密全连接层的输出（fc_2 走单输出标量路径）。</summary>
    public void Propagate(ReadOnlySpan<byte> input, Span<int> output)
    {
        // fc_2 的单输出路径：C++ get_weight_index_scrambled 在 OutputDimensions==1 时退化为恒等映射。
        if (OutputDimensions == 1)
        {
            int sum = Biases[0];
            for (int i = 0; i < PaddedInputDimensions; ++i)
                sum += input[i] * (int)(sbyte)Weights[i];
            output[0] = sum;
            return;
        }
        Biases.CopyTo(output);
        int chunks = PaddedInputDimensions / 4;
        int outChunks = OutputDimensions / 4;
        for (int c = 0; c < chunks; ++c)
        {
            ReadOnlySpan<byte> in4 = input.Slice(c * 4, 4);
            ReadOnlySpan<byte> row = Weights.AsSpan(c * OutputDimensions * 4, outChunks * 16);
            fixed (int* pOut = output)
                for (int o = 0; o < outChunks; ++o)
                {
                    Vector128<int> sum = NnueSimd.DotProduct4x4(in4, row.Slice(o * 16, 16));
                    Vector128<int> acc = Vector128.Load(pOut + o * 4);
                    Vector128.Store(Vector128.Add(acc, sum), pOut + o * 4);
                }
        }
    }

    /// <summary>计算该层偏置、权重与架构哈希的内容哈希。</summary>
    public ulong GetContentHash()
    {
        ulong h = 0;
        HashUtil.Combine(ref h, HashUtil.HashBytes(MemoryMarshal.AsBytes(Biases.AsSpan())));
        HashUtil.Combine(ref h, HashUtil.HashBytes(Weights));
        HashUtil.Combine(ref h, GetHashValue(0, OutputDimensions));
        return h;
    }
}

/// <summary>神经网络激活函数集合。</summary>
public static class Activations
{
    /// <summary>平方截断 ReLU：min(127, (clamp(x,-32768,32767)^2) &gt;&gt; (2*ScaleBits+7))。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void SqrClippedReLU(ReadOnlySpan<int> input, Span<byte> output, int scaleBits)
    {
        int shift = 2 * scaleBits + 7;
        for (int i = 0; i < input.Length; ++i)
        {
            int x = Math.Clamp(input[i], -32768, 32767);
            output[i] = (byte)Math.Min(127, (x * x) >> shift);
        }
    }

    /// <summary>线性截断 ReLU：clamp(x &gt;&gt; ScaleBits, 0, 127)。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ClippedReLU(ReadOnlySpan<int> input, Span<byte> output, int scaleBits)
    {
        for (int i = 0; i < input.Length; ++i)
            output[i] = (byte)Math.Clamp(input[i] >> scaleBits, 0, 127);
    }

    /// <summary>激活函数的架构哈希混合。</summary>
    public static uint ActivationHash(uint prevHash)
    {
        unchecked
        {
            return 0x538D24C7u + prevHash;
        }
    }
}

/// <summary>NNUE 点积等向量化辅助运算。</summary>
internal static unsafe class NnueSimd
{
    /// <summary>
    /// 4 个输入字节（均 ≤127）与 4 组 × 4 个有符号权重字节的 4 路 int32 点积，
    /// 等价于 SIMD dpbusd（AVX2/SSSE3/NEON dotprod）。
    /// </summary>
    public static Vector128<int> DotProduct4x4(ReadOnlySpan<byte> in4, ReadOnlySpan<byte> w16)
    {
        // in4: 4 个输入字节（0..127）；w16: 4 个输出 × 4 个有符号权重，按 [output][input] 排列。
        // 返回 4 个 int32：result[o] = Σ_i in4[i] * w16[o * 4 + i]，等价于 dpbusd。
        Vector128<short> inShorts = Vector128.Create(
            (short)in4[0], (short)in4[1], (short)in4[2], (short)in4[3],
            (short)in4[0], (short)in4[1], (short)in4[2], (short)in4[3]);
        fixed (byte* p = w16)
        {
            // wLo: 输出 0、1 的 8 个权重（符号扩展为 short）；wHi: 输出 2、3。
            var (wLo, wHi) = Vector128.Widen(Vector128.Load((sbyte*)p));
            // 乘积最大 127 * 128 = 16256，不会溢出 short；扩展为 int32 后做 4 路水平求和。
            var (p0, p1) = Vector128.Widen(Vector128.Multiply(wLo, inShorts));
            var (p2, p3) = Vector128.Widen(Vector128.Multiply(wHi, inShorts));
            return Vector128.Create(Sum4(p0), Sum4(p1), Sum4(p2), Sum4(p3));
        }
    }

    // 对 4 个 int32 做水平求和。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Sum4(Vector128<int> v)
    {
        v = Vector128.Add(v, Vector128.Shuffle(v, Vector128.Create(2, 3, 0, 1)));
        v = Vector128.Add(v, Vector128.Shuffle(v, Vector128.Create(1, 0, 3, 2)));
        return v.GetElement(0);
    }
}
