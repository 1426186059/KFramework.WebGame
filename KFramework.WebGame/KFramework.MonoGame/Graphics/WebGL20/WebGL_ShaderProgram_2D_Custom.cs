using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    internal sealed class WebGL_ShaderProgram_2D_Custom : IShaderProgram
    {
        private const string VertexSource = @"#version 300 es
// 顶点输入对齐 Unity 精灵着色器的 appdata_t：aPosition ↔ float4 vertex : POSITION，
// aColor ↔ float4 color : COLOR，aTexCoord ↔ float2 texcoord : TEXCOORD0。
// 声明顺序必须与 WebGl20Backend.ConfigureAttributes 的槽位顺序一致（位置 → 颜色 → UV），
// 否则链接期分配到的属性位置会与后端配置好的 VAO 槽位错开。
in vec4 aPosition;
in vec4 aColor;
in vec2 aTexCoord;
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

        private readonly JSObject _program;
        /// <summary>通用材质属性应用器（uniform location / 贴图单元 / 矩阵缓冲都按本 program 缓存在里面）。</summary>
        private readonly WebGl20Backend.ShaderPropertyApplier _properties;

        internal WebGL_ShaderProgram_2D_Custom(string fragmentSource)
        {
            _program = JSBind_WEBGL20.CreateProgram();

            JSObject vertexShader = Compile(JSBind_WEBGL20.VERTEX_SHADER, VertexSource);
            JSObject fragmentShader = Compile(JSBind_WEBGL20.FRAGMENT_SHADER, fragmentSource);

            JSBind_WEBGL20.AttachShader(_program, vertexShader);
            JSBind_WEBGL20.AttachShader(_program, fragmentShader);
            JSBind_WEBGL20.LinkProgram(_program);

            if (JSBind_WEBGL20.GetProgramParameter(_program, JSBind_WEBGL20.LINK_STATUS) == 0)
            {
                throw new InvalidOperationException("自定义着色器链接失败: " + JSBind_WEBGL20.GetProgramInfoLog(_program));
            }

            JSBind_WEBGL20.DeleteShader(vertexShader);
            JSBind_WEBGL20.DeleteShader(fragmentShader);

            _properties = new WebGl20Backend.ShaderPropertyApplier(_program);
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
                throw new InvalidOperationException($"自定义着色器编译失败: {log}");
            }
            return shader;
        }

        public bool IsAnimated => true;

        /// <summary>材质全局采样器（SpriteBatch.Begin 传入），Apply 时记住，供 ApplyMainTexture 回退。</summary>
        private SamplerState _materialSampler = SamplerState.Point;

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
        /// 应用主贴图（_MainTex）：由通用应用器按属性名取单元 + 绑定纹理 + 写 sampler uniform + 应用逐贴图采样器。
        /// </summary>
        public void ApplyMainTexture(Texture2D texture)
        {
            _properties.ApplyMainTexture(texture, _materialSampler);
        }

        public void Dispose() => JSBind_WEBGL20.DeleteProgram(_program);
    }
}
