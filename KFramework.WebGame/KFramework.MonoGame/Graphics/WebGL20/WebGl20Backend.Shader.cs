using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— Shader 程序创建、顶点属性配置与 3D 网格程序。
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        private WebGL_ShaderProgram_2D_Default _default2D = null!;

        // —— 3D 网格绘制路径（与 2D 精灵批次完全隔离；VAO / 缓冲 / 属性由 Shader 自己持有）——
        private WebGL_ShaderProgram_3D _mesh3D = null!;

        /// <summary>
        /// 创建并链接一个 GLSL program：编译顶点/片元 → 附加 → 链接 → 校验 → 释放中间 shader。
        /// 所有 WebGL shader 程序共用本方法；<paramref name="label"/> 只用于错误信息（如 "URP 着色器"）。
        /// </summary>
        internal static int CreateProgram(string vertexSource, string fragmentSource, string label)
        {
            int _jsHandle_program = JSBind_WEBGL20.CreateProgram();
            int _jsHandle_vertexShader = CompileShader(JSBind_WEBGL20.VERTEX_SHADER, vertexSource, label);
            int _jsHandle_fragmentShader = CompileShader(JSBind_WEBGL20.FRAGMENT_SHADER, fragmentSource, label);

            JSBind_WEBGL20.AttachShader(_jsHandle_program, _jsHandle_vertexShader);
            JSBind_WEBGL20.AttachShader(_jsHandle_program, _jsHandle_fragmentShader);
            JSBind_WEBGL20.LinkProgram(_jsHandle_program);

            if (JSBind_WEBGL20.GetProgramParameter(_jsHandle_program, JSBind_WEBGL20.LINK_STATUS) == 0)
            {
                string log = JSBind_WEBGL20.GetProgramInfoLog(_jsHandle_program);
                JSBind_WEBGL20.DeleteProgram(_jsHandle_program);
                throw new InvalidOperationException($"{label}链接失败: {log}");
            }

            JSBind_WEBGL20.DeleteShader(_jsHandle_vertexShader);
            JSBind_WEBGL20.DeleteShader(_jsHandle_fragmentShader);
            return _jsHandle_program;
        }

        private static int CompileShader(int type, string source, string label)
        {
            int _jsHandle_shader = JSBind_WEBGL20.CreateShader(type);
            JSBind_WEBGL20.ShaderSource(_jsHandle_shader, source);
            JSBind_WEBGL20.CompileShader(_jsHandle_shader);
            if (JSBind_WEBGL20.GetShaderParameter(_jsHandle_shader, JSBind_WEBGL20.COMPILE_STATUS) == 0)
            {
                string log = JSBind_WEBGL20.GetShaderInfoLog(_jsHandle_shader);
                JSBind_WEBGL20.DeleteShader(_jsHandle_shader);
                throw new InvalidOperationException($"{label}编译失败: {log}");
            }
            return _jsHandle_shader;
        }

        public IShaderProgram CreateShaderProgram()
        {
            return _default2D;
        }

        public IShaderProgram CreateCustomShaderProgram(string vertexSource, string fragmentSource)
        {
            return new WebGL_ShaderProgram_2D_Custom(fragmentSource);
        }

        private static WebGLShaderProgramBase AsWebGL(IShaderProgram program)
        {
            return program as WebGLShaderProgramBase
                ?? throw new InvalidOperationException($"[webgl20] 期望 WebGL 着色器程序，实际是 {program?.GetType().Name ?? "null"}。");
        }

        public void ApplyProgram(IShaderProgram program, Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
            => AsWebGL(program).Apply(projection, material, block);

        public void ApplyMainTexture(IShaderProgram program, Texture2D texture)
            => AsWebGL(program).ApplyMainTexture(texture);

        public bool IsProgramAnimated(IShaderProgram program)
            => AsWebGL(program).IsAnimated;

        public int GetProgramCapacity(IShaderProgram program)
            => AsWebGL(program).Capacity;

        public void DrawGpuInstances(IShaderProgram program, in Matrix4x4 transform, Span<GpuInstance> instances, int count, Texture2D texture)
            => AsWebGL(program).Draw(transform, instances, count, texture);

        public int DrawUrpSegment(IShaderProgram program, in Matrix4x4 projection, Span<UrpDrawData> draws, int count,
                                  Texture2D texture, in Vector4 materialColor, bool uploadMaterial)
            => AsWebGL(program).DrawSegment(projection, draws, count, texture, materialColor, uploadMaterial);

        /// <summary>WebGL2 支持 SRP-Batcher 式的 UBO 绘制（uniform buffer + bindBufferRange）。</summary>
        public bool SupportsUrpBatching
        {
            get { return true; }
        }

        /// <summary>WebGL2 原生支持 GPU 实例化（drawElementsInstanced + vertexAttribDivisor）。</summary>
        public bool SupportsGpuInstancing
        {
            get { return true; }
        }

        /// <summary>创建 SRP-Batcher 式程序：逐物体缓冲按需增长，不需要容量参数。</summary>
        public IShaderProgram CreateUrpProgram(string? fragmentSource)
        {
            return new WebGL_ShaderProgram_2D_Urp(fragmentSource);
        }

        /// <summary>创建 GPU 实例化程序。</summary>
        public IShaderProgram CreateGpuInstanceProgram(string? fragmentSource, int capacity)
        {
            return new WebGL_ShaderProgram_2D_Instanced(fragmentSource, capacity);
        }

        /// <summary>3D 网格绘制转发给 3D Shader：绘制实现与自有缓冲都在 Shader 内部。</summary>
        public void DrawPrimitives3D(VertexPositionColorTexture[] vertices, ushort[] indices, Matrix4x4 mvp, Texture2D texture)
            => _mesh3D.DrawPrimitives3D(vertices, indices, mvp, texture);
    }
}
