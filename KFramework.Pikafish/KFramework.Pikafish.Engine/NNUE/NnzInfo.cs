// 移植自 Pikafish/src/nnue/nnz_helper.h（非 AVX-512 位图路径）
using System.Buffers.Binary;
using System.Runtime.InteropServices;

namespace KFramework.Pikafish.Engine.NNUE;

/// <summary>
/// 1024 维变换特征的 4 字节稀疏块位图：
/// bitset[0..15] 对应输出 0..511，bitset[16..31] 对应输出 512..1023。
/// 每个 bit 对应一个 4 字节块（即 ChunkSize=4 的 4 个输入维度）。
/// </summary>
public unsafe struct NnzInfo
{
    // 32 字节稀疏块位图。
    private fixed byte _bitset[32];

    /// <summary>以字节跨度暴露 32 字节位图。</summary>
    public Span<byte> Bitset
    {
        get
        {
            return MemoryMarshal.CreateSpan(ref _bitset[0], 32);
        }
    }

    /// <summary>清空全部非零块标记。</summary>
    public void Clear()
    {
        Bitset.Clear();
    }

    /// <summary>将 32 字节变换输出的每个 4 字节块非零状态写入对应字节位。</summary>
    public void Record(ReadOnlySpan<byte> transformed, int perspective)
    {
        int byteOffset = perspective * 16;
        for (int i = 0; i < 16; ++i)
        {
            int p = (byteOffset + i) * 32;
            byte mask = 0;
            for (int c = 0; c < 8; ++c)
            {
                int q = p + c * 4;
                if ((transformed[q] | transformed[q + 1] | transformed[q + 2] | transformed[q + 3]) != 0)
                    mask |= (byte)(1 << c);
            }
            _bitset[byteOffset + i] = mask;
        }
    }

    /// <summary>读取第 k 个 64 位小端字，供稀疏层按块遍历非零位。</summary>
    public ulong Word(int k)
    {
        return BinaryPrimitives.ReadUInt64LittleEndian(Bitset.Slice(k * 8, 8));
    }
}
