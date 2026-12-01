using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Web_Mir2.Shared
{
    /// <summary>
    /// 服务端与客户端共用的收/发缓冲区：NativeMemory 分配，WriteFrom 追加，RemoveRange 原地消费，
    /// 避免每条网络消息都 new byte[] + 多次拷贝，半包拼接也在同一块缓冲区完成。
    /// 两端项目均已开启 AllowUnsafeBlocks；不依赖任何框架运行时。
    /// </summary>
    public unsafe class NetBufferCache : IDisposable
    {
        private byte* cache;
        private int nAllocLength;
        private int nUseLength;

        private readonly int MaxAllocLength;

        public NetBufferCache(int nInitSize = 1024, int nMaxSize = 0)
        {
            if (!IsPowerOf2(nInitSize))
            {
                throw new ArgumentException("NetBufferCache: nInitSize 必须是 2 的幂。", nameof(nInitSize));
            }
            if (nMaxSize > 0)
            {
                if (nInitSize > nMaxSize || !IsPowerOf2(nMaxSize))
                {
                    throw new ArgumentException("NetBufferCache: nMaxSize 必须是不小于 nInitSize 的 2 的幂。", nameof(nMaxSize));
                }
            }

            MaxAllocLength = nMaxSize;
            cache = (byte*)NativeMemory.Alloc((nuint)nInitSize);
            nAllocLength = nInitSize;
            nUseLength = 0;
        }

        ~NetBufferCache()
        {
            Dispose();
        }

        public void WriteFrom(ReadOnlySpan<byte> data)
        {
            SureSizeOK(data.Length);
            data.CopyTo(new Span<byte>(cache + nUseLength, data.Length));
            nUseLength += data.Length;
        }

        public int WriteTo(Span<byte> data)
        {
            int nActualLength = Math.Min(data.Length, nUseLength);
            GetSpan().Slice(0, nActualLength).CopyTo(data);
            return nActualLength;
        }

        public void RemoveRange(int nByteCount)
        {
            if (nByteCount > nUseLength || nByteCount < 0)
            {
                throw new InvalidOperationException($"NetBufferCache: RemoveRange({nByteCount}) 越界，当前长度={nUseLength}。");
            }

            NativeMemory.Copy(cache + nByteCount, cache, (nuint)(nUseLength - nByteCount));
            nUseLength -= nByteCount;
        }

        public void Clear()
        {
            nUseLength = 0;
        }

        public Span<byte> GetSpan()
        {
            return new Span<byte>(cache, nUseLength);
        }

        public int Length => nUseLength;

        public void Dispose()
        {
            if (cache != null)
            {
                NativeMemory.Free(cache);
                cache = null;
            }
            nUseLength = 0;
            nAllocLength = 0;

            //已手动清理，无需再调用 析构函数
            GC.SuppressFinalize(this);
        }

        private void SureSizeOK(int nRequiredLength)
        {
            if (nUseLength + nRequiredLength <= nAllocLength)
            {
                return;
            }

            while (true)
            {
                nAllocLength *= 2;
                if (nAllocLength >= nUseLength + nRequiredLength)
                {
                    break;
                }

                if (MaxAllocLength > 0 && nAllocLength > MaxAllocLength)
                {
                    throw new InvalidOperationException($"NetBufferCache: 超过 MaxAllocLength {MaxAllocLength}");
                }
            }
            cache = (byte*)NativeMemory.Realloc(cache, (nuint)nAllocLength);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static bool IsPowerOf2(int n)
        {
            return n > 0 && (n & (n - 1)) == 0;
        }
    }
}
