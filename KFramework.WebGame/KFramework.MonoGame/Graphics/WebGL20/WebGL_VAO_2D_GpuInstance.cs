using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// GPU 实例化 VAO：单位四边形（location 0=aQuadPos / 1=aQuadUv，divisor=0）+ 逐实例属性（divisor=1）：
    /// location 2~5=aObjectToWorld(mat4)、6=aTint(unorm8x4)、7=aUvRect(float4)，实例步长 84。
    /// <para>
    /// 本 VAO 由 WebGL_SharedVAOSet 全局共享给所有实例化程序；实例缓冲按需增长，
    /// 生命周期也归 WebGL_SharedVAOSet，单个程序不得释放。
    /// </para>
    /// </summary>
    internal sealed class WebGL_VAO_2D_GpuInstance : WebGL_VAO_Base
    {
        private bool isDisposed;
        private int _jsHandle_vertexArray;
        private int _jsHandle_vertexBuffer;
        private int _jsHandle_indexBuffer;
        private int _jsHandle_instanceBuffer;

        /// <summary>上一次真正上传过的实例字节；整段一致时跳过 BufferSubData。</summary>
        private byte[] _uploadedInstances = Array.Empty<byte>();
        private int _uploadedInstanceBytes = -1;

        internal int Capacity { get; private set; }
        internal int InstanceBufferHandle => _jsHandle_instanceBuffer;

        internal WebGL_VAO_2D_GpuInstance(int capacity)
        {
            Capacity = Math.Max(capacity, 1);
            CreateVAOLayout();
        }

        public void CreateVAOLayout()
        {
            _jsHandle_vertexArray = JSBind_WEBGL20.CreateVertexArray();
            _jsHandle_vertexBuffer = JSBind_WEBGL20.CreateBuffer();
            _jsHandle_indexBuffer = JSBind_WEBGL20.CreateBuffer();
            _jsHandle_instanceBuffer = JSBind_WEBGL20.CreateBuffer();

            Bind();

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferData(JSBind_WEBGL20.ARRAY_BUFFER, BuildUnitQuad(), JSBind_WEBGL20.STATIC_DRAW);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, BuildUnitQuadIndices(), JSBind_WEBGL20.STATIC_DRAW);

            WebGL_ShaderFunc.BindAttribute(0, 2, JSBind_WEBGL20.FLOAT, false, 16, 0, 0);
            WebGL_ShaderFunc.BindAttribute(1, 2, JSBind_WEBGL20.FLOAT, false, 16, 8, 0);

            int stride = GpuInstance.SizeInBytes;
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_instanceBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ARRAY_BUFFER, Capacity * stride, JSBind_WEBGL20.DYNAMIC_DRAW);

            // mat4 占 4 个连续 location（2~5），每列 16 字节；GLSL 按列读，行主序直发即等价 p×M。
            WebGL_ShaderFunc.BindMatrixAttribute(2, stride, Marshal.OffsetOf<GpuInstance>(nameof(GpuInstance.ObjectToWorld)).ToInt32(), 1);
            WebGL_ShaderFunc.BindAttribute(6, 4, JSBind_WEBGL20.UNSIGNED_BYTE, true, stride,
                Marshal.OffsetOf<GpuInstance>(nameof(GpuInstance.Tint)).ToInt32(), 1);
            WebGL_ShaderFunc.BindAttribute(7, 4, JSBind_WEBGL20.FLOAT, false, stride,
                Marshal.OffsetOf<GpuInstance>(nameof(GpuInstance.UvRect)).ToInt32(), 1);

            UnBind();
        }

        public void Bind()
        {
            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray);
        }

        public void UnBind()
        {
            JSBind_WEBGL20.BindVertexArray(0);
        }

        /// <summary>确保共享实例缓冲放得下 count 条记录，不够按 2 倍增长（摊还 O(1)）。</summary>
        internal void EnsureCapacity(int count)
        {
            if (count <= Capacity) return;
            Capacity = Math.Max(count, Capacity * 2);
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_instanceBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ARRAY_BUFFER, Capacity * GpuInstance.SizeInBytes, JSBind_WEBGL20.DYNAMIC_DRAW);
            // 底层实例缓冲已重新分配，上传镜像作废。
            _uploadedInstanceBytes = -1;
        }

        /// <summary>把实例缓冲绑到 ARRAY_BUFFER，供 Shader 上传实例数据。</summary>
        internal void BindInstanceBuffer()
        {
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_instanceBuffer);
        }

        /// <summary>上传逐实例数据：字节与上次完全一致时不调用 BufferSubData。</summary>
        internal void UploadInstances(Span<byte> instances)
        {
            if (_uploadedInstanceBytes == instances.Length
                && instances.SequenceEqual(_uploadedInstances.AsSpan(0, instances.Length)))
            {
                return;
            }

            BindInstanceBuffer();
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ARRAY_BUFFER, 0, instances);
            if (_uploadedInstances.Length < instances.Length)
            {
                _uploadedInstances = new byte[instances.Length];
            }
            instances.CopyTo(_uploadedInstances);
            _uploadedInstanceBytes = instances.Length;
        }

        /// <summary>按共享 VAO 的单位四边形索引发起一次实例化绘制。</summary>
        internal void DrawInstanced(Span<GpuInstance> instances, int count)
        {
            if (count <= 0) return;
            EnsureCapacity(count);
            WebGL_SharedVAOSet.Bind(this);
            UploadInstances(MemoryMarshal.AsBytes(instances.Slice(0, count)));
            JSBind_WEBGL20.DrawElementsInstanced(JSBind_WEBGL20.TRIANGLES, 6, JSBind_WEBGL20.UNSIGNED_SHORT, 0, count);
        }

        private static byte[] BuildUnitQuad()
        {
            float[] data =
            [
                0f, 0f, 0f, 0f,
                1f, 0f, 1f, 0f,
                0f, 1f, 0f, 1f,
                1f, 1f, 1f, 1f,
            ];
            return MemoryMarshal.AsBytes(data.AsSpan()).ToArray();
        }

        private static byte[] BuildUnitQuadIndices()
        {
            ushort[] indices = [0, 1, 2, 1, 3, 2];
            return MemoryMarshal.AsBytes(indices.AsSpan()).ToArray();
        }

        public void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_instanceBuffer);
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_vertexBuffer);
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_indexBuffer);
            JSBind_WEBGL20.DeleteVertexArray(_jsHandle_vertexArray);
        }
    }
}
