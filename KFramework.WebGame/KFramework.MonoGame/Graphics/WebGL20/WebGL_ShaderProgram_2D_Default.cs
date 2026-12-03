using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{

    /// <summary>
    /// WebGL 2D 的默认着色器程序（GLSL ES 3.00）：SpriteBatch 未指定自定义 Effect 时用它。
    /// 顶点为 位置(float4)+颜色+UV，片元做一次纹理采样与颜色相乘。
    /// </summary>
    internal sealed class WebGL_ShaderProgram_2D_Default : IShaderProgram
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

        private readonly JSObject _program;
        private readonly WebGl20Backend.ShaderPropertyApplier _properties;

        /// <summary>材质全局采样器（SpriteBatch.Begin 传入），Apply 时记住，供 ApplyMainTexture 回退。</summary>
        private SamplerState _materialSampler = SamplerState.Point;

        internal readonly int PositionLocation;
        internal readonly int TexCoordLocation;
        internal readonly int ColorLocation;

        internal JSObject Program => _program;

        internal WebGL_ShaderProgram_2D_Default()
        {
            _program = JSBind_WEBGL20.CreateProgram();

            JSObject vertexShader = Compile(JSBind_WEBGL20.VERTEX_SHADER, VertexSource);
            JSObject fragmentShader = Compile(JSBind_WEBGL20.FRAGMENT_SHADER, FragmentSource);

            JSBind_WEBGL20.AttachShader(_program, vertexShader);
            JSBind_WEBGL20.AttachShader(_program, fragmentShader);
            JSBind_WEBGL20.LinkProgram(_program);

            if (JSBind_WEBGL20.GetProgramParameter(_program, JSBind_WEBGL20.LINK_STATUS) == 0)
            {
                throw new InvalidOperationException("着色器链接失败: " + JSBind_WEBGL20.GetProgramInfoLog(_program));
            }

            JSBind_WEBGL20.DeleteShader(vertexShader);
            JSBind_WEBGL20.DeleteShader(fragmentShader);

            _properties = new WebGl20Backend.ShaderPropertyApplier(_program);
            PositionLocation = JSBind_WEBGL20.GetAttribLocation(_program, "aPosition");
            TexCoordLocation = JSBind_WEBGL20.GetAttribLocation(_program, "aTexCoord");
            ColorLocation = JSBind_WEBGL20.GetAttribLocation(_program, "aColor");
        }

        private static JSObject Compile(int type, string source)
        {
            JSObject shader = JSBind_WEBGL20.CreateShader(type);
            JSBind_WEBGL20.ShaderSource(shader, source);
            JSBind_WEBGL20.CompileShader(shader);
            if (JSBind_WEBGL20.GetShaderParameter(shader, JSBind_WEBGL20.COMPILE_STATUS) == 0)
            {
                string log = JSBind_WEBGL20.GetShaderInfoLog(shader);
                JSBind_WEBGL20.DeleteShader(shader);
                throw new InvalidOperationException($"着色器编译失败: {log}");
            }
            return shader;
        }

        // 实现 IShaderProgram：接口成员需为 public（接口本身与其实现类都是 internal，对外仍不可见）。
        public bool IsAnimated => false;

        public void Apply(Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
        {
            _materialSampler = material.Sampler;
            JSBind_WEBGL20.UseProgram(_program);
            _properties.SetMatrix("uProjection", projection);

            _properties.ApplyProperties(material.Effect!, material.Sampler);
            if (block is not null)
            {
                _properties.ApplyProperties(block, material.Sampler);
            }
        }

        /// <summary>
        /// 应用主贴图（_MainTex）：与材质贴图共用同一个纹理单元分配器，不再固定单元 0。
        /// </summary>
        public void ApplyMainTexture(Texture2D texture)
        {
            _properties.ApplyMainTexture(texture, _materialSampler);
        }

        public void Dispose() => JSBind_WEBGL20.DeleteProgram(_program);
    }
}
