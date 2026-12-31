using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// URP Cocos 式（合并 VB）VAO：CPU 把至多 <see cref="MaxQuads"/> 个单位四边形展开进一份动态 VB，
    /// 每顶点 5 个 float（x, y, u, v, aDynBatchId），对应 Cocos 的 <c>a_dyn_batch_id</c> + <c>CCLocalBatched</c> 定长 UBO 数组。
    /// 索引缓冲静态预建（0,1,2 / 1,3,2 逐 quad 偏移），一次 <c>drawElements</c> 画完整块。
    /// </summary>
    internal sealed class WebGL_VAO_2D_Urp_Cocos : IDisposable
    {
        public const int MaxQuads = UrpDrawData.MaxObjectsPerDraw;

        private const int VertexFloats = 5;
        private const int VertexSize = VertexFloats * sizeof(float);

        private readonly float[] _vertices = new float[MaxQuads * 4 * VertexFloats];
        private readonly int _jsHandle_vertexArray;
        private readonly int _jsHandle_vertexBuffer;
        private readonly int _jsHandle_indexBuffer;
        private bool _isDisposed;

        internal WebGL_VAO_2D_Urp_Cocos()
        {
            _jsHandle_vertexArray = JSBind_WEBGL20.CreateVertexArray();
            _jsHandle_vertexBuffer = JSBind_WEBGL20.CreateBuffer();
            _jsHandle_indexBuffer = JSBind_WEBGL20.CreateBuffer();

            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ARRAY_BUFFER, _vertices.Length * sizeof(float), JSBind_WEBGL20.DYNAMIC_DRAW);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, BuildIndices(), JSBind_WEBGL20.STATIC_DRAW);

            WebGL_ShaderFunc.BindAttribute(0, 2, JSBind_WEBGL20.FLOAT, false, VertexSize, 0, 0);
            WebGL_ShaderFunc.BindAttribute(1, 2, JSBind_WEBGL20.FLOAT, false, VertexSize, 8, 0);
            WebGL_ShaderFunc.BindAttribute(2, 1, JSBind_WEBGL20.FLOAT, false, VertexSize, 16, 0);

            JSBind_WEBGL20.BindVertexArray(0);
            // 本 VAO 不归 WebGL_SharedVAOSet 管理，直接改过绑定后必须让缓存失效。
            WebGL_SharedVAOSet.Invalidate();
        }

        internal void Bind()
        {
            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray);
            WebGL_SharedVAOSet.Invalidate();
        }

        /// <summary>把 <paramref name="quadCount"/> 个四边形展开进动态 VB，并一次 <c>drawElements</c> 提交。</summary>
        internal void DrawQuads(int quadCount)
        {
            int baseIndex = 0;
            for (int i = 0; i < quadCount; i++)
            {
                // 单位四边形 TL(0,0) / TR(1,0) / BL(0,1) / BR(1,1)，与 WebGL_VAO_2D_URP 一致。
                WriteVertex(ref baseIndex, 0f, 0f, 0f, 0f, i);
                WriteVertex(ref baseIndex, 1f, 0f, 1f, 0f, i);
                WriteVertex(ref baseIndex, 0f, 1f, 0f, 1f, i);
                WriteVertex(ref baseIndex, 1f, 1f, 1f, 1f, i);
            }

            Span<byte> bytes = MemoryMarshal.AsBytes(_vertices.AsSpan(0, baseIndex));
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ARRAY_BUFFER, 0, bytes);
            JSBind_WEBGL20.DrawElements(JSBind_WEBGL20.TRIANGLES, quadCount * 6, JSBind_WEBGL20.UNSIGNED_SHORT, 0);
        }

        private void WriteVertex(ref int index, float x, float y, float u, float v, int batchId)
        {
            _vertices[index++] = x;
            _vertices[index++] = y;
            _vertices[index++] = u;
            _vertices[index++] = v;
            _vertices[index++] = batchId;
        }

        private static byte[] BuildIndices()
        {
            ushort[] indices = new ushort[MaxQuads * 6];
            for (int i = 0; i < MaxQuads; i++)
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
            if (_isDisposed) return;
            _isDisposed = true;
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_vertexBuffer);
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_indexBuffer);
            JSBind_WEBGL20.DeleteVertexArray(_jsHandle_vertexArray);
            WebGL_SharedVAOSet.Invalidate();
        }
    }
}
