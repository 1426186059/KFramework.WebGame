using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— Shader 程序创建、顶点属性配置与 3D 网格程序。
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        private WebGL_ShaderProgram_2D_Default _default2D = null!;

        /// <summary>
        /// 最近一次 ApplyProgram 下发的 2D 程序：SpriteBatch 回放精灵时由它自己的方法驱动绘制，
        /// 不再写死 _default2D（照 WebGPU 后端 CurrentShaderProgram 的语义）。非 2D 程序记为 null，回落到默认程序。
        /// </summary>
        private WebGLShaderProgramBase? CurrentShaderProgram;

        // —— 3D 网格绘制路径（与 2D 精灵批次完全隔离）——
        private WebGL_ShaderProgram_3D _mesh3D = null!;

        // 各 Shader 从 WebGL_SharedVAOSet 取共享 VAO（每种类型全局一份，与 program 解耦）。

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

        private static WebGLShaderProgramBase AsWebGL(IShaderProgram program)
        {
            return program as WebGLShaderProgramBase
                ?? throw new InvalidOperationException($"[webgl20] 期望 WebGL 着色器程序，实际是 {program?.GetType().Name ?? "null"}。");
        }

        public void ApplyProgram(IShaderProgram program, Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
        {
            WebGLShaderProgramBase glProgram = AsWebGL(program);
            glProgram.Apply(projection, material, block);
            // 只有走 2D 精灵顶点布局的程序才接管 Draw2D_Default；3D / URP / 实例化各有自己的绘制入口。
            CurrentShaderProgram = glProgram;
        }

        public void ApplyMainTexture(IShaderProgram program, Texture2D texture)
            => AsWebGL(program).ApplyMainTexture(texture);

        public bool IsProgramAnimated(IShaderProgram program)
            => AsWebGL(program).IsAnimated;

        public int GetProgramCapacity(IShaderProgram program)
            => AsWebGL(program).Capacity;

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

        /// <summary>创建 GPU 实例化程序（VAO 由程序自己持有）。</summary>
        public IShaderProgram CreateGpuInstanceProgram(string? fragmentSource, int capacity)
        {
            return new WebGL_ShaderProgram_2D_GpuInstance(fragmentSource, capacity);
        }

        /// <summary>3D 网格绘制转发给 3D Shader：绘制实现与自有缓冲都在 Shader 内部。</summary>
        public void DrawPrimitives3D(
            VertexPositionColorTexture[] vertices, 
            ushort[] indices, 
            Matrix4x4 mvp, 
            Texture2D texture)
        {
            _mesh3D.Draw3D_Default(vertices, indices, mvp, texture);
        }

        public void DrawGpuInstances(
            IShaderProgram program, 
            in Matrix4x4 transform, 
            Span<GpuInstance> instances, 
            int count, 
            Texture2D texture)
        {
            AsWebGL(program).Draw2D_GpuInstance(transform, instances, count, texture);
        }

        public int DrawUrpSegment(
            IShaderProgram program, 
            in Matrix4x4 projection, 
            Span<UrpDrawData> draws, 
            int count,
            Texture2D texture, 
            in Vector4 materialColor, 
            bool uploadMaterial)
        {
            AsWebGL(program).Draw2D_URP(projection, draws, count, texture, materialColor, uploadMaterial);
        }

    }
}
