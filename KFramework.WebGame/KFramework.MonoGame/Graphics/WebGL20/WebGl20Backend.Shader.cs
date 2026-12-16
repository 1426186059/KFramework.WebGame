using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— Shader 程序创建、顶点属性配置与 3D 网格程序。
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        private WebGL_ShaderProgram_2D_Default _default2D = null!;
        private WebGLShaderProgramBase? CurrentShaderProgram;
        private WebGL_ShaderProgram_3D _mesh3D = null!;
 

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

        public IShaderProgram CreateShaderProgram()
        {
            return _default2D;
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
            return AsWebGL(program).Draw2D_URP(projection, draws, count, texture, materialColor, uploadMaterial);
        }

    }
}
