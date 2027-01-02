using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    public abstract partial class WebGLShaderProgramBase
    {
        /// <summary>一个 uniform block 的一页 UBO：绑定点、缓冲句柄与去重镜像；每页字节上限 = 单块常量缓冲上限。</summary>
        internal sealed unsafe class UniformBlockPage : IDisposable
        {
            // 着色器里的 uniform block 名（getUniformBlockIndex 用）
            public string? BlockName;
            // uniformBlockBinding 指定的绑定点
            public int BindingPoint;
            // 本页 UBO 句柄
            public int BufferHandle;
            // 本页 UBO 当前已分配的字节数
            public int ByteSize;
            // 按槽位的去重镜像（原生内存指针，按页大小分配）：槽内偏移对应页内槽位
            public byte* SlotPtr;
            // 去重镜像当前容量（字节）
            public int SlotPtrCapacity;
            // 临时缓冲句柄（逐笔 MaterialPropertyBlock 用，挂在第 0 页上，0 = 未创建）
            public int ScratchBufferHandle;
            // 临时缓冲当前已分配的字节数
            public int ScratchByteSize;
            // 临时缓冲的去重镜像（原生内存指针）
            public byte* ScratchLastBytes;
            // 临时缓冲去重镜像当前容量（字节）
            public int ScratchLastBytesCapacity;
            // 临时缓冲镜像是否有效（扩容后置 false）
            public bool HasScratchUploaded;

            ~UniformBlockPage()
            {
                this.Dispose();
            }

            /// <summary>释放本页占用的原生内存（GPU 缓冲句柄由应用器负责删除）。</summary>
            public void Dispose()
            {
                if (SlotPtr != null)
                {
                    NativeMemory.Free(SlotPtr);
                    SlotPtr = null;
                    SlotPtrCapacity = 0;
                }
                if (ScratchLastBytes != null)
                {
                    NativeMemory.Free(ScratchLastBytes);
                    ScratchLastBytes = null;
                    ScratchLastBytesCapacity = 0;
                }
                HasScratchUploaded = false;
                GC.SuppressFinalize(this);
            }
        }
    }
}
