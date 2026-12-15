using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 完整 2D 精灵着色器：通过 <see cref="WebGL_SharedVAOSet"/> 共享 2D VAO + 顶点缓冲 + 索引缓冲。
    /// <para>
    /// 与 <see cref="WebGL_ShaderProgram_2D_Custom"/> 共用同一份共享 VAO：各顶点源码都固定了
    /// <c>layout(location = N)</c>，属性槽位不再依赖声明顺序这个隐式契约。
    /// </para>
    /// <para>
    /// 顶点布局与 SpriteBatch 一致（<see cref="VertexPositionColorTexture"/>，28 字节：
    /// 位置 FLOAT4@0 / 颜色 UNSIGNED_BYTE4 归一化@16 / UV FLOAT2@20）。
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Full : WebGLShaderProgramBase
    {
        private const string VertexSource = """
            #version 300 es
            // 顶点输入向前兼容 Unity 精灵着色器的 appdata_t。
            // 本类按名字查 location，顺序不与共享 VAO 绑定，但 varying 接口必须与其它程序一致。
            layout(location = 0) in vec4 aPosition;
            layout(location = 1) in vec4 aColor;
            layout(location = 2) in vec2 aTexCoord;

            uniform mat4 uProjection;

            out vec2 vTexCoord;
            out vec4 vColor;
            flat out int vInstanceID;

            void main()
            {
                gl_Position = uProjection * aPosition;
                vTexCoord = aTexCoord;
                vColor = aColor;
                vInstanceID = gl_InstanceID;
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

        /// <summary>与共享 2D VAO 同容量：MaxBatchSize 个四边形。</summary>
        private const int MaxVertices = GraphicsDevice.MaxBatchSize * 4;

        private readonly int _jsHandle_projectionLocation;
        private readonly int _jsHandle_textureLocation;
        private readonly WebGL_VAO_2D _vao;

        internal int ProgramHandle => _jsHandle_program;

        internal WebGL_ShaderProgram_2D_Full()
            : base(VertexSource, FragmentSource, "完整 2D 着色器")
        {
            _jsHandle_projectionLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "uProjection");
            _jsHandle_textureLocation = JSBind_WEBGL20.GetUniformLocation(_jsHandle_program, "_MainTex");
            _vao = WebGL_SharedVAOSet.Get2D();
        }

        /// <summary>
        /// 画一段精灵顶点：上传 [start, end) 到自己的 VBO，用自己的 VAO 与索引绘制。
        /// 索引缓冲存 MaxBatchSize 个四边形的绝对下标，与 WebGL_ShaderProgram_2D_Default.Draw2D_Default 同法。
        /// </summary>
        internal void DrawBatch(in Matrix4x4 projection, VertexPositionColorTexture[] vertices,
                                int start, int end, Texture2D texture)
        {
            if (vertices is null)
            {
                throw new ArgumentNullException(nameof(vertices));
            }
            if (start < 0 || end > vertices.Length || start > end)
            {
                throw new ArgumentOutOfRangeException(nameof(start),
                    $"顶点区间 [{start}, {end}) 越出数组范围 [0, {vertices.Length})。");
            }

            int vRun = end - start;
            if (vRun <= 0)
            {
                return;
            }

            // 索引缓冲建的是 MaxBatchSize 个四边形（每个 4 顶点 / 6 索引）的绝对下标，
            // 且 DrawElements 的索引起移按 (start / 4) 算，所以 start、vRun 都必须按 4 顶点对齐。
            if (start % 4 != 0 || vRun % 4 != 0)
            {
                throw new ArgumentException(
                    $"顶点区间 [{start}, {end}) 必须按 4 顶点（一个四边形）对齐，实际 start={start}, vRun={vRun}。",
                    nameof(start));
            }
            if (end > MaxVertices)
            {
                throw new InvalidOperationException(
                    $"本批顶点数 {end} 超出容量 {MaxVertices}（MaxBatchSize={GraphicsDevice.MaxBatchSize} 个四边形）。");
            }

            JSBind_WEBGL20.UseProgram(_jsHandle_program);

            if (_jsHandle_projectionLocation != 0)
                JSBind_WEBGL20.UniformMatrix4fv(_jsHandle_projectionLocation, JSBind_WEBGL20.NO_TRANSPOSE, Unsafe.AsRef(in projection).GetSpan());
            if (_jsHandle_textureLocation != 0)
            {
                JSBind_WEBGL20.Uniform1i(_jsHandle_textureLocation, 0);
            }

            JSBind_WEBGL20.ActiveTexture(JSBind_WEBGL20.TEXTURE0);
            JSBind_WEBGL20.BindTexture(JSBind_WEBGL20.TEXTURE_2D, texture._jsHandle_texture);

            _vao.DrawRange(vertices, start, end);
        }

        /// <summary>
        /// 用本程序的共享 2D VAO 回放精灵顶点。投影 / 主贴图已由 ApplyProgram / ApplyMainTexture 下发。
        /// </summary>
        internal override void Draw2D_Default(VertexPositionColorTexture[] vertices, int start, int end)
        {
            _vao.DrawRange(vertices, start, end);
        }

        public override void Dispose()
        {
            if (isDisposed) return;
            // VAO 由 WebGL_SharedVAOSet 共享持有，统一在后端 Dispose 时释放；这里只释放本程序。
            base.Dispose();
        }
    }
}
