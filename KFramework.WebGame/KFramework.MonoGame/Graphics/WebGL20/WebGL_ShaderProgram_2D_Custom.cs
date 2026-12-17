namespace KFramework.MonoGame
{
    /// <summary>
    /// 自定义 2D 精灵着色器（只换片元源码，顶点源码固定）。
    /// <para>
    /// 本类不调用 CreateVertexArray()，绘制时复用 WebGl20Backend 那份共享的 2D 精灵 VAO
    /// （属性槽位在启动时由 ConfigureAttributes() 用默认 shader 配好）。切换 program 时只换片元阶段，
    /// 顶点属性状态留在共享 VAO 里不动，所以这里的顶点源码必须和默认 shader 同序声明，
    /// 保证链接器分配相同槽位。需要独立顶点布局的程序（Instanced / URP）才自己 CreateVertexArray。
    /// </para>
    /// </summary>
    public sealed class WebGL_ShaderProgram_2D_Custom : WebGLShaderProgramBase
    {
        private const string VertexSource = @"#version 300 es
// 顶点输入对齐 Unity 精灵着色器的 appdata_t：aPosition ↔ float4 vertex : POSITION，
// aColor ↔ float4 color : COLOR，aTexCoord ↔ float2 texcoord : TEXCOORD0。
// 声明顺序必须与 WebGl20Backend.ConfigureAttributes 的槽位顺序一致（位置 → 颜色 → UV），
// 否则链接期分配到的属性位置会与后端配置好的 VAO 槽位错开。
layout(location = 0) in vec4 aPosition;
layout(location = 1) in vec4 aColor;
layout(location = 2) in vec2 aTexCoord;
uniform mat4 uProjection;
// ---- 顶点 → 片元的 varying 接口 ----
// 【契约】必须与 WebGL_ShaderProgram_2D_Default / _Instanced / _Urp 声明完全一致，
// 否则同一份片元源码换条路就编不过（典型报错：FRAGMENT varying vInstanceID does not match any VERTEX varying）。
out vec2 vTexCoord;
out vec4 vColor;
// UNITY_VERTEX_INPUT_INSTANCE_ID 在 GLSL 里的等价物：实例号是内置输入，不占顶点布局。
flat out int vInstanceID;
void main()
{
    gl_Position = uProjection * aPosition;
    vTexCoord = aTexCoord;
    vColor = aColor;
    vInstanceID = gl_InstanceID;
}";

        public WebGL_ShaderProgram_2D_Custom(GraphicsDevice device, string fragmentSource)
            : base(ResolveBackend(device), VertexSource, fragmentSource, "自定义着色器")
        {
        }

        private static WebGl20Backend ResolveBackend(GraphicsDevice device)
        {
            ArgumentNullException.ThrowIfNull(device);
            return device.Backend as WebGl20Backend
                ?? throw new InvalidOperationException(
                    $"当前设备后端是「{device.Backend.Name}」，不是 WebGL2，不能创建 WebGL 自定义着色器。");
        }

        public override bool IsAnimated => true;

        /// <summary>
        /// 复用共享 2D VAO 回放精灵顶点：本类只换片元源码，顶点布局与默认程序一致。
        /// 投影 / 主贴图已由 ApplyProgram / ApplyMainTexture 下发，这里只负责上传顶点并发起索引绘制。
        /// </summary>
        public override void Draw2D_Default(VertexPositionColorTexture[] vertices, int start, int end)
        {
            WebGL_SharedVAOSet.Get2D().DrawRange(vertices, start, end);
        }
    }
}
