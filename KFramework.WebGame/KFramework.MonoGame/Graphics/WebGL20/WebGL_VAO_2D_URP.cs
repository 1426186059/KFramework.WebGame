using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// URP（SRP-Batcher）VAO：单位四边形逐顶点属性 location 0=aQuadPos / 1=aQuadUv，步长 16。
    /// 逐物体/逐材质数据走 UBO，不属于 VAO。
    /// </summary>
    internal sealed class WebGL_VAO_2D_URP : WebGL_VAO_Base
    {
        private bool isDisposed;
        private int _jsHandle_vertexArray;
        private int _jsHandle_vertexBuffer;
        private int _jsHandle_indexBuffer;

        internal WebGL_VAO_2D_URP()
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
            JSBind_WEBGL20.BufferData(JSBind_WEBGL20.ARRAY_BUFFER, BuildUnitQuad(), JSBind_WEBGL20.STATIC_DRAW);
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, BuildUnitQuadIndices(), JSBind_WEBGL20.STATIC_DRAW);

            BindAttribute(0, 2, JSBind_WEBGL20.FLOAT, false, 16, 0, 0);
            BindAttribute(1, 2, JSBind_WEBGL20.FLOAT, false, 16, 8, 0);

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

        /// <summary>画一个单位四边形（索引已绑在本 VAO 里）。</summary>
        internal void DrawQuad()
        {
            JSBind_WEBGL20.DrawElements(JSBind_WEBGL20.TRIANGLES, 6, JSBind_WEBGL20.UNSIGNED_SHORT, 0);
        }

        private static void BindAttribute(int location, int size, int type, bool normalized, int stride, int offset, int divisor)
        {
            JSBind_WEBGL20.EnableVertexAttribArray(location);
            JSBind_WEBGL20.VertexAttribPointer(location, size, type, normalized, stride, offset);
            JSBind_WEBGL20.VertexAttribDivisor(location, divisor);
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
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_vertexBuffer);
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_indexBuffer);
            JSBind_WEBGL20.DeleteVertexArray(_jsHandle_vertexArray);
        }
    }
}
