namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2D 的默认着色器程序（GLSL ES 3.00）：SpriteBatch 未指定自定义 Effect 时用它。
    /// 顶点为 位置(float4)+颜色+UV，片元做一次纹理采样与颜色相乘。
    /// <para>
    /// 通过 <see cref="WebGL_SharedVAOSet"/> 共享 <see cref="WebGL_VAO_2D"/>（VAO + VBO + IBO）：绘制走 <c>Draw2D_Default</c> 时由它绑定。
    /// Custom / Full 顶点布局与本程序相同，复用同一份共享 VAO 的属性状态。
    /// </para>
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Default : WebGLShaderProgramBase
    {
        private const string VertexSource = """
            #version 300 es
            // 顶点输入对齐 Unity 精灵着色器的 appdata_t：aPosition ↔ float4 vertex : POSITION，
            // aColor ↔ float4 color : COLOR，aTexCoord ↔ float2 texcoord : TEXCOORD0。
            // 声明顺序必须与 CreateVAOLayout 的槽位顺序一致（位置 → 颜色 → UV）。
            layout(location = 0) in vec4 aPosition;
            layout(location = 1) in vec4 aColor;
            layout(location = 2) in vec2 aTexCoord;

            uniform mat4 uProjection;

            // ---- 顶点 → 片元的 varying 接口 ----
            // 【契约】本引擎所有顶点源（本文件 / WebGL_ShaderProgram_2D_Custom / _Instanced / _Urp）
            // 必须声明完全相同的一组 varying，否则同一份片元源码换条路就编不过
            //（典型报错：FRAGMENT varying vInstanceID does not match any VERTEX varying）。
            // 这条契约就是 Unity 用一个 shader 兼顾传统与实例化的等价物：那边靠宏切换顶点输入，
            // 这边靠"接口固定、数据来源不同"——片元永远看到同一组名字。
            out vec2 vTexCoord;
            out vec4 vColor;
            // UNITY_VERTEX_INPUT_INSTANCE_ID 在 GLSL 里的等价物：实例号是内置输入，不占顶点布局。
            // 非实例化绘制里 gl_InstanceID 恒为 0。片元着色器要用它的话，声明 flat in int vInstanceID; 即可。
            flat out int vInstanceID;

            void main()
            {
                // 位置自带 w = 1，直接就是裁剪空间齐次坐标（照 D3D9 的 XYZRHW）。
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

        internal int ProgramHandle => _jsHandle_program;

        private readonly WebGL_VAO_2D _vao;

        internal WebGL_ShaderProgram_2D_Default(WebGl20Backend backend)
            : base(backend, VertexSource, FragmentSource, "默认2D着色器")
        {
            _vao = WebGL_SharedVAOSet.Get2D();
        }

        /// <summary>
        /// 把一段精灵顶点上传到本程序的 VBO 并发起索引绘制（照 MonoGame 的 DrawUserIndexedPrimitives，本引擎方法名为 Draw2D_Default）。
        /// 索引来自 CreateVAOLayout 里建好的静态 ELEMENT_ARRAY_BUFFER（已绑进本 VAO）。
        /// <para>
        /// 索引缓冲存的是 [0, MaxBatchSize*4) 的绝对下标：第 i 个四边形占 6 个索引，起始字节 i*6*2。
        /// 因此把本批顶点（从 start 顶点起）上传到 VBO 的 start*SizeInBytes 处，
        /// 并让 DrawElements 从 (start/4)*6*2 字节处读索引，即可精确引用本批顶点 ——
        /// 多纹理切批后后面的 run 不会串到前一批的几何。
        /// </para>
        /// </summary>
        public override void Draw2D_Default(VertexPositionColorTexture[] vertices, int start, int end)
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
