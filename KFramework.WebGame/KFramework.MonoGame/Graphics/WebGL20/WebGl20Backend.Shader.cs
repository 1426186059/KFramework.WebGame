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
 

        private static WebGLShaderProgramBase AsWebGLShaderProgram(IShaderProgram program)
        {
            return program as WebGLShaderProgramBase
                ?? throw new InvalidOperationException($"[webgl20] 期望 WebGL 着色器程序，实际是 {program?.GetType().Name ?? "null"}。");
        }

        public void ApplyProgram(IShaderProgram program, Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
        {
            CurrentShaderProgram = AsWebGLShaderProgram(program);
            CurrentShaderProgram.Apply(projection, material, block);
        }

        public void ApplyMainTexture(IShaderProgram program, Texture2D texture)
        { 
            AsWebGLShaderProgram(program).ApplyMainTexture(texture);
        }

        public bool IsProgramAnimated(IShaderProgram program)
        { 
            return AsWebGLShaderProgram(program).IsAnimated;
        }

        public int GetProgramCapacity(IShaderProgram program)
        { 
            return AsWebGLShaderProgram(program).Capacity;
        }

        public bool SupportsUrpBatching
        {
            get { return true; }
        }

        public bool SupportsGpuInstancing
        {
            get { return true; }
        }

        public IShaderProgram CreateShaderProgram()
        {
            return _default2D;
        }

        public IShaderProgram CreateUrpProgram(string? fragmentSource)
        {
            return new WebGL_ShaderProgram_2D_Urp(fragmentSource);
        }

        public IShaderProgram CreateGpuInstanceProgram(string? fragmentSource, int capacity)
        {
            return new WebGL_ShaderProgram_2D_GpuInstance(fragmentSource, capacity);
        }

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
            AsWebGLShaderProgram(program).Draw2D_GpuInstance(transform, instances, count, texture);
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
            return AsWebGLShaderProgram(program).Draw2D_URP(projection, draws, count, texture, materialColor, uploadMaterial);
        }

    }
}
