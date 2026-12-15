using System.Numerics;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2.0 的 3D 网格着色器程序：把"真实 3D 顶点 + MVP 矩阵"投到裁剪空间，
    /// 由硬件深度缓冲做遮挡（不再用画家算法做排序）。
    /// <para>顶点布局与 <see cref="VertexPositionColorTexture"/> 严格一致：
    /// position(vec4)@0 / color(unorm8x4)@16 / uv(vec2)@20，步长 28。</para>
    /// <para>片元 = 纹理 × 逐顶点颜色。当纹理用 1×1 白图时，结果即为逐顶点 Lambert 色。</para>
    /// <para>通过 <see cref="WebGL_SharedVAOSet"/> 共享独立的 3D VAO + VBO + IBO，不与 2D 精灵 VAO 混用。</para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_3D : WebGLShaderProgramBase
    {
        private const string VertexSource = """
            #version 300 es
            layout(location = 0) in vec4 aPosition;
            layout(location = 1) in vec4 aColor;
            layout(location = 2) in vec2 aTexCoord;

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

        private readonly int _jsHandle_mvpLocation;
        private readonly int _jsHandle_textureLocation;
        private readonly WebGL_VAO_3D _vao;

        internal WebGL_ShaderProgram_3D()
            : base(VertexSource, FragmentSource, "3D 着色器")
        {
            _jsHandle_mvpLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "uMVP");
            _jsHandle_textureLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "_MainTex");
            _vao = WebGL_SharedVAOSet.Get3D();
        }

        /// <summary>
        /// 硬件深度缓冲下的 3D 网格绘制：上传顶点（position + 逐顶点 color + uv）与索引，
        /// 按 <paramref name="mvp"/> 投影并启用深度测试。与 2D 精灵批次完全隔离（独立程序 / 缓冲 / VAO）。
        /// 绘制前上层必须已把 <c>DepthStencilState</c> 设为启用深度（如 <c>DepthStencilState.Default</c>）。
        /// </summary>
        internal override void Draw3D_Default(VertexPositionColorTexture[] vertices, ushort[] indices, Matrix4x4 mvp, Texture2D texture)
        {
            if (vertices == null || vertices.Length == 0 || indices == null || indices.Length == 0) return;
            if (vertices.Length > _vao.MaxVertexCount)
                throw new InvalidOperationException($"[webgl20] 3D 顶点超出容量（上限 {_vao.MaxVertexCount} 个）。");
            if (indices.Length > _vao.MaxIndexCount)
                throw new InvalidOperationException($"[webgl20] 3D 索引超出容量（上限 {_vao.MaxIndexCount} 个）。");

            JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0);
            JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);
            JSBind_WEBGL20.UseProgram(_jsHandle_program);
            if (_jsHandle_mvpLocation != 0)
                JSBind_WEBGL20.UniformMatrix4fv(_jsHandle_mvpLocation, JSBind_WEBGL20.NO_TRANSPOSE, mvp.GetSpan());
            if (_jsHandle_textureLocation != 0)
                JSBind_WEBGL20.Uniform1i(_jsHandle_textureLocation, 0);

            _vao.DrawMesh(vertices, indices);
        }

        public override void Dispose()
        {
            if (isDisposed) return;
            // VAO 由 WebGL_SharedVAOSet 共享持有，统一在后端 Dispose 时释放；这里只释放本程序。
            base.Dispose();
        }
    }
}
