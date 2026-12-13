using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2.0 的 3D 网格着色器程序：把"真实 3D 顶点 + MVP 矩阵"投到裁剪空间，
    /// 由硬件深度缓冲做遮挡（不再用画家算法做排序）。
    /// <para>顶点布局与 <see cref="VertexPositionColorTexture"/> 严格一致：
    /// position(vec4)@0 / color(unorm8x4)@16 / uv(vec2)@20，步长 28。</para>
    /// <para>片元 = 纹理 × 逐顶点颜色。当纹理用 1×1 白图时，结果即为逐顶点 Lambert 色。</para>
    /// <para>与 <see cref="WebGL_ShaderProgram_2D_Full"/> 一样自带 VAO + VBO + IBO，不复用共享精灵 VAO。</para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_3D : WebGLShaderProgramBase
    {
        private const string VertexSource = """
            #version 300 es
            in vec4 aPosition;
            in vec4 aColor;
            in vec2 aTexCoord;

            uniform mat4 uMVP;

            out vec2 vTexCoord;
            out vec4 vColor;

            void main()
            {
                gl_Position = uMVP * aPosition;
                vTexCoord = aTexCoord;
                vColor = aColor;
            }
            """;

        private const string FragmentSource = """
            #version 300 es
            precision highp float;
            in vec2 vTexCoord;
            in vec4 vColor;
            uniform sampler2D _MainTex;
            out vec4 fragColor;
            void main()
            {
                fragColor = texture(_MainTex, vTexCoord) * vColor;
            }
            """;

        /// <summary>3D 网格顶点 / 索引缓冲容量，上传前校验用。</summary>
        private const int MeshVertexBufferCapacity = 64 * 1024 * VertexPositionColorTexture.SizeInBytes;
        private const int MeshIndexBufferCapacity = 128 * 1024 * sizeof(ushort);

        private readonly int _jsHandle_mvpLocation;
        private readonly int _jsHandle_textureLocation;
        private readonly byte[] _matrixBuffer = new byte[16 * sizeof(float)];

        // 在 CreateVAOLayout() 里赋值（非构造函数体），所以不能 readonly。
        private int _jsHandle_vertexArray;
        private int _jsHandle_vertexBuffer;
        private int _jsHandle_indexBuffer;

        internal WebGL_ShaderProgram_3D()
            : base(VertexSource, FragmentSource, "3D 着色器")
        {
            _jsHandle_mvpLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "uMVP");
            _jsHandle_textureLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "_MainTex");

            CreateVAOLayout();
        }

        /// <summary>
        /// 创建并配置本程序自己的 VAO 布局：动态顶点缓冲 + 动态索引缓冲，以及 aPosition / aColor / aTexCoord 属性。
        /// <para>
        /// 顺序约束（与 <see cref="WebGL_ShaderProgram_2D_Full.CreateVAOLayout"/> 相同）：
        /// 1. 先 CreateVertexArray + BindVertexArray，ELEMENT_ARRAY_BUFFER 与属性配置才会记进自己的 VAO（不是默认 VAO）。
        /// 2. vertexAttribPointer 必须在 ARRAY_BUFFER 绑定之后，才会捕获到正确的 vertexBuffer。
        /// </para>
        /// </summary>
        protected override void CreateVAOLayout()
        {
            _jsHandle_vertexBuffer = JSBind_WEBGL20.CreateBuffer();
            _jsHandle_indexBuffer = JSBind_WEBGL20.CreateBuffer();
            _jsHandle_vertexArray = JSBind_WEBGL20.CreateVertexArray();

            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ARRAY_BUFFER, MeshVertexBufferCapacity, JSBind_WEBGL20.DYNAMIC_DRAW);

            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferDataSize(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, MeshIndexBufferCapacity, JSBind_WEBGL20.DYNAMIC_DRAW);

            int stride = VertexPositionColorTexture.SizeInBytes;
            BindVertexAttribute("aPosition", 4, JSBind_WEBGL20.FLOAT, false, stride, 0);
            BindVertexAttribute("aColor", 4, JSBind_WEBGL20.UNSIGNED_BYTE, true, stride, 16);
            BindVertexAttribute("aTexCoord", 2, JSBind_WEBGL20.FLOAT, false, stride, 20);

            // 收尾：解绑 VAO，避免污染其它绘制。
            JSBind_WEBGL20.BindVertexArray(0);
        }

        /// <summary>
        /// 硬件深度缓冲下的 3D 网格绘制：上传顶点（position + 逐顶点 color + uv）与索引，
        /// 按 <paramref name="mvp"/> 投影并启用深度测试。与 2D 精灵批次完全隔离（独立程序 / 缓冲 / VAO）。
        /// 绘制前上层必须已把 <c>DepthStencilState</c> 设为启用深度（如 <c>DepthStencilState.Default</c>）。
        /// </summary>
        internal void DrawPrimitives3D(VertexPositionColorTexture[] vertices, ushort[] indices, Matrix4x4 mvp, Texture2D texture)
        {
            if (vertices == null || vertices.Length == 0 || indices == null || indices.Length == 0) return;
            if (vertices.Length * VertexPositionColorTexture.SizeInBytes > MeshVertexBufferCapacity)
                throw new InvalidOperationException($"[webgl20] 3D 顶点超出容量（上限 {MeshVertexBufferCapacity / VertexPositionColorTexture.SizeInBytes} 个）。");
            if (indices.Length > MeshIndexBufferCapacity / sizeof(ushort))
                throw new InvalidOperationException($"[webgl20] 3D 索引超出容量（上限 {MeshIndexBufferCapacity / sizeof(ushort)} 个）。");

            JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0);
            JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);
            JSBind_WEBGL20.UseProgram(_jsHandle_program);
            if (_jsHandle_mvpLocation != 0)
            {
                WriteMeshMatrix(mvp, _matrixBuffer);
                JSBind_WEBGL20.UniformMatrix4fv(_jsHandle_mvpLocation, JSBind_WEBGL20.NO_TRANSPOSE, _matrixBuffer);
            }
            if (_jsHandle_textureLocation != 0)
                JSBind_WEBGL20.Uniform1i(_jsHandle_textureLocation, 0);

            JSBind_WEBGL20.BindVertexArray(_jsHandle_vertexArray);
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ARRAY_BUFFER, _jsHandle_vertexBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ARRAY_BUFFER, 0, MemoryMarshal.AsBytes(vertices.AsSpan()));
            JSBind_WEBGL20.BindBuffer(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, _jsHandle_indexBuffer);
            JSBind_WEBGL20.BufferSubData(JSBind_WEBGL20.ELEMENT_ARRAY_BUFFER, 0, MemoryMarshal.AsBytes(indices.AsSpan()));
            JSBind_WEBGL20.DrawElements(JSBind_WEBGL20.TRIANGLES, indices.Length, JSBind_WEBGL20.UNSIGNED_SHORT, 0);
        }

        /// <summary>行主序内存原样直发：配合 <see cref="JSBind_WEBGL20.NO_TRANSPOSE"/>，GLSL 按列读到 Mᵀ，与行向量 p×M 等价。</summary>
        private static void WriteMeshMatrix(in Matrix4x4 value, Span<byte> destination)
        {
            // C# 的 MemoryMarshal.AsBytes 和 JS 的 Float32Array 在字节序行为上一致——都跟随平台，不做标准化。
            MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.AsRef(in value), 1)).CopyTo(destination);
        }

        public override void Dispose()
        {
            if (isDisposed) return;
            isDisposed = true;

            JSBind_WEBGL20.DeleteBuffer(_jsHandle_vertexBuffer);
            JSBind_WEBGL20.DeleteBuffer(_jsHandle_indexBuffer);
            JSBind_WEBGL20.DeleteVertexArray(_jsHandle_vertexArray);
            JSBind_WEBGL20.DeleteProgram(_jsHandle_program);
        }
    }
}
