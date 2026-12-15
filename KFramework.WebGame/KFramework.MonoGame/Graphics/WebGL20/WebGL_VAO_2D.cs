using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 2D 精灵 VAO：与默认 2D / Full 2D / Custom / ShaderEffect 共用同一套顶点布局。
    /// location 0=aPosition(float4)、1=aColor(unorm8x4)、2=aTexCoord(float2)，步长 28。
    /// </summary>
    internal sealed class WebGL_VAO_2D : WebGL_VAO_Base
    {
        internal const int SpriteVertexBufferCapacity = GraphicsDevice.MaxBatchSize * 4 * VertexPositionColorTexture.SizeInBytes;
        internal const int SpriteIndexBufferCapacity = GraphicsDevice.MaxBatchSize * 6 * sizeof(ushort);

        private bool isDisposed;
        private int _jsHandle_vertexArray;
        private int _jsHandle_vertexBuffer;
        private int _jsHandle_indexBuffer;

        internal WebGL_VAO_2D()
        {
            CreateVAOLayout();
        }

        public void CreateVAOLayout()
        {
            _jsHandle_vertexArray = JSBind_WEBGL20.CreateVertexArray();
            _jsHandle_vertexBuffer = JSBind_WEBGL20.CreateBuffer();
            _jsHandle_indexBuffer = JSBind_WEBGL20.CreateBuffer();

            Bind();

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ARRAY_BUFFER, SpriteVertexBufferCapacity, JSBind_WEBGL20.DYNAMIC_DRAW);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER,
                BuildQuadIndices(GraphicsDevice.MaxBatchSize), JSBind_WEBGL20.STATIC_DRAW);

            int stride = VertexPositionColorTexture.SizeInBytes;
            BindAttribute(0, 4, JSBind_WEBGL20.FLOAT, false, stride, 0, 0);
            BindAttribute(1, 4, JSBind_WEBGL20.UNSIGNED_BYTE, true, stride, 16, 0);
            BindAttribute(2, 2, JSBind_WEBGL20.FLOAT, false, stride, 20, 0);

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

        /// <summary>上传 [start, end) 的精灵顶点并按绝对下标绘制。</summary>
        internal void DrawRange(VertexPositionColorTexture[] vertices, int start, int end)
        {
            int vRun = end - start;
            if (vRun <= 0) return;

            WebGL_SharedVAOSet.Bind(this);
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferSubData(
                JSBind_WEBGL20.ARRAY_BUFFER,
                start * VertexPositionColorTexture.SizeInBytes,
                MemoryMarshal.AsBytes(vertices.AsSpan(start, vRun)));

            JSBind_WEBGL20.DrawElements(
                JSBind_WEBGL20.TRIANGLES,
                vRun / 4 * 6,
                JSBind_WEBGL20.UNSIGNED_SHORT,
                (start / 4) * 6 * 2);
        }

        private static void BindAttribute(int location, int size, int type, bool normalized, int stride, int offset, int divisor)
        {
            JSBind_WEBGL20.EnableVertexAttribArray(location);
            JSBind_WEBGL20.VertexAttribPointer(location, size, type, normalized, stride, offset);
            JSBind_WEBGL20.VertexAttribDivisor(location, divisor);
        }

        private static byte[] BuildQuadIndices(int batchSize)
        {
            ushort[] indices = new ushort[batchSize * 6];
            for (int i = 0; i < batchSize; i++)
            {
                int v = i * 4;
                int o = i * 6;
                indices[o + 0] = (ushort)(v + 0);
                indices[o + 1] = (ushort)(v + 1);
                indices[o + 2] = (ushort)(v + 2);
                indices[o + 3] = (ushort)(v + 1);
                indices[o + 4] = (ushort)(v + 3);
                indices[o + 5] = (ushort)(v + 2);
            }
            return MemoryMarshal.AsBytes(indices.AsSpan()).ToArray();
        }

        public void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_vertexBuffer);
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_indexBuffer);
            JSBind_WEBGL20.DeleteVertexArray(_jsHandle_vertexArray);
        }
    }
}
