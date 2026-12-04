using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL 2D 的默认着色器程序（GLSL ES 3.00）：SpriteBatch 未指定自定义 Effect 时用它。
    /// 顶点为 位置(float4)+颜色+UV，片元做一次纹理采样与颜色相乘。
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Default : WebGLShaderProgramBase
    {
        private const string VertexSource = """
            #version 300 es
            // 顶点输入对齐 Unity 精灵着色器的 appdata_t：aPosition ↔ float4 vertex : POSITION，
            // aColor ↔ float4 color : COLOR，aTexCoord ↔ float2 texcoord : TEXCOORD0。
            // 声明顺序必须与 WebGl20Backend.ConfigureAttributes 的槽位顺序一致（位置 → 颜色 → UV）。
            in vec4 aPosition;
            in vec4 aColor;
            in vec2 aTexCoord;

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

        internal readonly int PositionLocation;
        internal readonly int TexCoordLocation;
        internal readonly int ColorLocation;

        internal JSObject ProgramHandle => Program;

        internal WebGL_ShaderProgram_2D_Default()
            : base(VertexSource, FragmentSource, "着色器")
        {
            PositionLocation = JSBind_WEBGL20.GetAttribLocation(Program, "aPosition");
            TexCoordLocation = JSBind_WEBGL20.GetAttribLocation(Program, "aTexCoord");
            ColorLocation = JSBind_WEBGL20.GetAttribLocation(Program, "aColor");
        }
    }
}
