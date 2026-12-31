using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 按指定步长在原生内存里排布 <typeparamref name="T"/> 的通用缓冲（照 <see cref="NetBufferCache"/> 的字段模型）：
    /// 每条记录占 <see cref="Stride"/> 字节（通常是 <c>AlignUp(Unsafe.SizeOf&lt;T&gt;(), alignment)</c>），
    /// 用 <c>[]</c> 索引直接寻址各指针槽位，<see cref="AsBytes"/> 一次性拿走整段字节上传。
    /// <para>
    /// 典型用途是 WebGL2 的 UBO：<c>bindBufferRange</c> 的偏移必须是运行时查询的
    /// <c>UNIFORM_BUFFER_OFFSET_ALIGNMENT</c> 的整数倍，故每条 <see cref="UrpDrawData"/>
    /// 既要保留有效数据，也要留出对齐填充；写入走 <c>ref</c> 指针、上传直接把整块内存交给
    /// <c>bufferSubData</c>，全程零拷贝。
    /// </para>
    /// </summary>
    public unsafe class AlignmentBuffer<T> : IDisposable where T : struct
    {
        private byte* cache;
        private int nAllocLength;
        private int nUseLength;

        /// <summary>每条记录 T 实际占用的字节数（含对齐填充）。</summary>
        public readonly int Stride;

        public AlignmentBuffer(int stride, int initialCapacity = GraphicsDevice.MaxBatchSize)
        {
            int size = Unsafe.SizeOf<T>();
            if (stride < size)
            {
                throw new ArgumentOutOfRangeException(nameof(stride), stride,
                    $"步长不能小于 {typeof(T).Name} 的大小（{size}）。");
            }
            if (initialCapacity <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(initialCapacity));
            }

            Stride = stride;
            nAllocLength = initialCapacity * Stride;
            cache = (byte*)NativeMemory.AllocZeroed((nuint)nAllocLength);
            nUseLength = 0;
        }

        ~AlignmentBuffer()
        {
            Dispose();
        }

        /// <summary>取第 <paramref name="index"/> 条记录的引用，直接写进指针槽位，不产生结构体拷贝。</summary>
        public ref T this[int index]
        {
            get
            {
                if (index < 0 || (index + 1) * Stride > nAllocLength)
                {
                    throw new ArgumentOutOfRangeException(nameof(index));
                }
                return ref Unsafe.AsRef<T>(cache + index * Stride);
            }
        }

        /// <summary>确保放得下 <paramref name="count"/> 条记录，不够按 2 倍扩容（<see cref="NativeMemory.Realloc"/> 自动保留已有内容）。</summary>
        public void EnsureCapacity(int count)
        {
            int required = count * Stride;
            if (required <= nAllocLength)
            {
                return;
            }

            while (nAllocLength < required)
            {
                nAllocLength *= 2;
            }
            cache = (byte*)NativeMemory.Realloc(cache, (nuint)nAllocLength);
        }

        /// <summary>取前 <paramref name="count"/> 条记录（含对齐填充）的连续字节视图，直接交给 <c>bufferSubData</c>。</summary>
        public Span<byte> AsBytes(int count)
        {
            if (count < 0 || count * Stride > nAllocLength)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }
            nUseLength = count * Stride;
            return new Span<byte>(cache, nUseLength);
        }

        public void Dispose()
        {
            if (cache != null)
            {
                NativeMemory.Free(cache);
                cache = null;
            }
            nAllocLength = 0;
            nUseLength = 0;
        }
    }
}
