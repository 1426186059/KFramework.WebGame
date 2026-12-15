using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 3D 网格 VAO：顶点布局与 2D 精灵相同（location 0/1/2、步长 28），VBO/IBO 都是动态缓冲。
    /// </summary>
    internal sealed class WebGL_VAO_3D : WebGL_VAO_Base
    {
        private const int MaxVertices = 64 * 1024;
        private const int MaxIndices = 128 * 1024;

        private bool isDisposed;
        private int _jsHandle_vertexArray;
        private int _jsHandle_vertexBuffer;
        private int _jsHandle_indexBuffer;

        internal int MaxVertexCount => MaxVertices;
        internal int MaxIndexCount => MaxIndices;

        internal WebGL_VAO_3D()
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
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ARRAY_BUFFER,
                MaxVertices * VertexPositionColorTexture.SizeInBytes, JSBind_WEBGL20.DYNAMIC_DRAW);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER,
                MaxIndices * sizeof(ushort), JSBind_WEBGL20.DYNAMIC_DRAW);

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

        /// <summary>上传顶点与索引并发起一次索引绘制。</summary>
        internal void DrawMesh(VertexPositionColorTexture[] vertices, ushort[] indices)
        {
            WebGL_SharedVAOSet.Bind(this);
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ARRAY_BUFFER, 0,
                MemoryMarshal.AsBytes(vertices.AsSpan()));
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, 0,
                MemoryMarshal.AsBytes(indices.AsSpan()));
            JSBind_WEBGL20.DrawElements(JSBind_WEBGL20.TRIANGLES, indices.Length, JSBind_WEBGL20.UNSIGNED_SHORT, 0);
        }

        private static void BindAttribute(int location, int size, int type, bool normalized, int stride, int offset, int divisor)
        {
            JSBind_WEBGL20.EnableVertexAttribArray(location);
            JSBind_WEBGL20.VertexAttribPointer(location, size, type, normalized, stride, offset);
            JSBind_WEBGL20.VertexAttribDivisor(location, divisor);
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
