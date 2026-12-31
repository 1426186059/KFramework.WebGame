using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 替代 <see cref="UrpDrawData"/>[] 的逐物体常量缓冲：底层是一块原生内存，
    /// 每个 <see cref="UrpDrawData"/> 占 <see cref="Stride"/> 字节（按 WebGL 运行时查询的
    /// <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c> 向上取整），用指针直接寻址各槽位。
    /// <para>
    /// 为什么不能用 <c>UrpDrawData[]</c>：结构体数组是紧凑的 96 字节步长，
    /// 而 <c>bindBufferRange</c> 的偏移必须是运行时对齐值的整数倍（常见 256），
    /// 两者不一致。本类让每条记录天然落在 <c>i × Stride</c> 上，
    /// 写入走 <c>ref</c> 指针、上传直接把整块内存交给 <c>bufferSubData</c>，全程零拷贝。
    /// </para>
    /// </summary>
    public sealed unsafe class UrpDrawDataBuffer : IDisposable
    {
        private byte* _ptr;

        /// <summary>每条 <see cref="UrpDrawData"/> 实际占用的字节数（含对齐填充）。</summary>
        public int Stride { get; }

        /// <summary>当前能容纳的记录条数。</summary>
        public int Capacity { get; private set; }

        public UrpDrawDataBuffer(int stride, int initialCapacity = GraphicsDevice.MaxBatchSize)
        {
            if (Unsafe.SizeOf<UrpDrawData>() != UrpDrawData.SizeInBytes)
                throw new InvalidOperationException(
                    $"UrpDrawData 实际大小 {Unsafe.SizeOf<UrpDrawData>()} 与声明的 {UrpDrawData.SizeInBytes} 不一致，std140 布局会错位。");
            if (stride < UrpDrawData.SizeInBytes)
                throw new ArgumentOutOfRangeException(nameof(stride), stride,
                    $"步长不能小于 UrpDrawData.SizeInBytes（{UrpDrawData.SizeInBytes}）。");
            if (initialCapacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(initialCapacity));

            Stride = stride;
            Capacity = initialCapacity;
            _ptr = (byte*)NativeMemory.AllocZeroed((nuint)(Capacity * Stride));
        }

        /// <summary>取第 <paramref name="index"/> 条记录的引用，直接写进指针槽位，不产生结构体拷贝。</summary>
        public ref UrpDrawData this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Capacity)
                    throw new ArgumentOutOfRangeException(nameof(index));
                return ref Unsafe.AsRef<UrpDrawData>(_ptr + index * Stride);
            }
        }

        /// <summary>确保放得下 <paramref name="count"/> 条记录，不够按 2 倍增长。
        /// 用 <see cref="NativeMemory.Realloc"/> 扩容，已有内容由运行时自动保留，无需手动复制。</summary>
        public void EnsureCapacity(int count)
        {
            if (count <= Capacity) return;

            int nextCapacity = Math.Max(count, Capacity * 2);
            _ptr = (byte*)NativeMemory.Realloc(_ptr, (nuint)(nextCapacity * Stride));
            Capacity = nextCapacity;
        }

        /// <summary>取前 <paramref name="count"/> 条记录（含对齐填充）的连续字节视图，直接交给 <c>bufferSubData</c>。</summary>
        public Span<byte> AsBytes(int count)
        {
            if ((uint)count > (uint)Capacity)
                throw new ArgumentOutOfRangeException(nameof(count));
            return new Span<byte>(_ptr, count * Stride);
        }

        public void Dispose()
        {
            if (_ptr == null) return;
            NativeMemory.Free(_ptr);
            _ptr = null;
            Capacity = 0;
        }
    }
}
