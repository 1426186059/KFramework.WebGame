using System.Buffers.Binary;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2.0 的 3D 网格着色器程序：把"真实 3D 顶点 + MVP 矩阵"投到裁剪空间，
    /// 由硬件深度缓冲做遮挡（不再用画家算法做排序）。
    /// <para>顶点布局与 <see cref="VertexPositionColorTexture"/> 严格一致：
    /// position(vec4)@0 / color(unorm8x4)@16 / uv(vec2)@20，步长 28。</para>
    /// <para>片元 = 纹理 × 逐顶点颜色。当纹理用 1×1 白图时，结果即为逐顶点 Lambert 色。</para>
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

        internal int ProgramHandle => _jsHandle_program;

        internal readonly int _jsHandle_mvpLocation;
        internal readonly int _jsHandle_textureLocation;
        internal readonly int PositionLocation;
        internal readonly int ColorLocation;
        internal readonly int TexCoordLocation;

        internal WebGL_ShaderProgram_3D()
            : base(VertexSource, FragmentSource, "3D 着色器")
        {
            _jsHandle_mvpLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "uMVP");
            _jsHandle_textureLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "_MainTex");
            PositionLocation = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, "aPosition");
            ColorLocation = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, "aColor");
            TexCoordLocation = JSBind_WEBGL20.GetAttribLocation(_jsHandle_program, "aTexCoord");
        }

        public override void Dispose() => base.Dispose();
    }
}
