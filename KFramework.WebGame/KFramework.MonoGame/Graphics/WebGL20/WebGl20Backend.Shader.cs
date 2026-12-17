using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— 绘制调用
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

        private void BindShaderProgram(IShaderProgram program)
        {
            WebGLShaderProgramBase glProgram = AsWebGLShaderProgram(program);
            if (CurrentShaderProgram != glProgram)
            {
                CurrentShaderProgram = glProgram;
                CurrentShaderProgram.BindProgram();
                CurrentShaderProgram.mUniformProperties.MarkAllDirty();
            }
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

        /// <summary>
        /// 一次 2D 绘制：材质状态、投影、属性块与主纹理都随顶点一起传入，由后端统一应用后再提交 draw call。
        /// 状态 setter 内部按引用去重；着色器程序与 uniform 由 <see cref="ApplyProgram"/> 负责。
        /// </summary>
        public void Draw2D_Default(
            Material material,
            Texture2D mainTexture,
            Matrix4x4 transform,
            VertexPositionColorTexture[] vertices,
            int start,
            int end,
            ShaderPropertyBlock? block = null)
        {
            ArgumentNullException.ThrowIfNull(material);
            ArgumentNullException.ThrowIfNull(material.Effect);

            ShaderEffect effect = material.Effect ?? ShaderEffect.Default;
            IShaderProgram program = effect.Program;

            SetBlendState(material.Blend);
            ApplyDepthStencilState(material.DepthStencil);
            ApplyRasterizerState(material.Rasterizer);
            SetSamplerState(material.BatchParam.Sampler);

            BindShaderProgram(program);
            CurrentShaderProgram!.ApplyShaderUniform(mainTexture, transform, material, block);
            CurrentShaderProgram!.Draw2D_Default(vertices, start, end);
        }

        public void Draw3D_Default(
            VertexPositionColorTexture[] vertices, 
            ushort[] indices, 
            Matrix4x4 mvp, 
            Texture2D texture)
        {
            BindShaderProgram(_mesh3D);
            CurrentShaderProgram.Draw3D_Default(vertices, indices, mvp, texture);
        }

        public void Draw2D_GpuInstance(
            Material material,
            Texture2D mainTexture,
            IShaderProgram program,
            in Matrix4x4 transform,
            Span<GpuInstance> instances,
            int count)
        {
            ArgumentNullException.ThrowIfNull(material);
            ArgumentNullException.ThrowIfNull(material.Effect);

            SetBlendState(material.Blend);
            ApplyDepthStencilState(material.DepthStencil);
            ApplyRasterizerState(material.Rasterizer);
            SetSamplerState(material.BatchParam.Sampler);

            BindShaderProgram(program);
            CurrentShaderProgram!.ApplyShaderUniform(mainTexture, transform, material, null);
            CurrentShaderProgram!.Draw2D_GpuInstance(instances, count);
        }

        public void Draw2D_URP(
            Material material,
            Texture2D mainTexture,
            IShaderProgram program,
            in Matrix4x4 transform,
            Span<UrpDrawData> draws,
            int count,
            in Vector4 materialColor,
            bool uploadMaterial)
        {
            ArgumentNullException.ThrowIfNull(material);
            ArgumentNullException.ThrowIfNull(material.Effect);

            SetBlendState(material.Blend);
            ApplyDepthStencilState(material.DepthStencil);
            ApplyRasterizerState(material.Rasterizer);
            SetSamplerState(material.BatchParam.Sampler);

            BindShaderProgram(program);
            CurrentShaderProgram!.ApplyShaderUniform(mainTexture, transform, material, null);
            CurrentShaderProgram!.Draw2D_URP(draws, count, materialColor, uploadMaterial);
        }

    }
}
