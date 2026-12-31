using System.Numerics;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGL2 后端 —— 绘制调用
    /// </summary>
    internal sealed partial class WebGl20Backend
    {
        private WebGLShaderProgramBase? CurrentShaderProgram;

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
            }
        }

        public bool SupportsUrpBatching()
        {
            return true;
        }

        public bool SupportsGpuInstancing()
        {
            return true;
        }

        public IShaderProgram CreateUrpProgram(string? fragmentSource, UrpMode mode)
        {
            // Auto 在 WebGL2 上走合并 draw（UBO 数组 + gl_InstanceID），SrpBatcher 保留作 Unity 式对照。
            if (mode == UrpMode.Auto || mode == UrpMode.Merged)
            {
                return new WebGL_ShaderProgram_2D_Urp_Cocos(this, fragmentSource);
            }
            return new WebGL_ShaderProgram_2D_Urp_Unity(this, fragmentSource);
        }

        public IShaderProgram CreateGpuInstanceProgram(string? fragmentSource)
        {
            return new WebGL_ShaderProgram_2D_GpuInstance(this, fragmentSource);
        }

        /// <summary>
        /// 一次 2D 绘制：材质状态、投影、属性块与主纹理都随顶点一起传入，由后端统一应用后再提交 draw call。
        /// 状态 setter 内部按引用去重；着色器程序与 uniform 由 <see cref="ApplyProgram"/> 负责。
        /// </summary>
        public void Draw2D_Default(
            Material material,
            Texture2D mainTexture,
            in Matrix4x4 mvpMatrix,
            VertexPositionColorTexture[] vertices,
            int start,
            int end,
            ShaderPropertyBlock? block = null)
        {
            ArgumentNullException.ThrowIfNull(material);

            ShaderEffect effect = material.Effect ?? _defaultEffect;
            IShaderProgram program = effect.Program;

            SetBlendState(material.Blend);
            ApplyDepthStencilState(material.DepthStencil);
            ApplyRasterizerState(material.Rasterizer);
            SetSamplerState(material.BatchParam.Sampler);

            BindShaderProgram(program);
            CurrentShaderProgram!.ApplyShaderUniform(mainTexture, mvpMatrix, material, effect, block);
            CurrentShaderProgram!.Draw2D_Default(vertices, start, end);
        }

        public void Draw2D_GpuInstance(
            Material material,
            Texture2D mainTexture,
            IShaderProgram program,
            in Matrix4x4 mvpMatrix,
            Span<GpuInstance> instances,
            int count)
        {
            ArgumentNullException.ThrowIfNull(material);

            ShaderEffect effect = material.Effect ?? _defaultGpuInstanceEffect;

            SetBlendState(material.Blend);
            ApplyDepthStencilState(material.DepthStencil);
            ApplyRasterizerState(material.Rasterizer);
            SetSamplerState(material.BatchParam.Sampler);

            BindShaderProgram(program);
            CurrentShaderProgram!.ApplyShaderUniform(mainTexture, mvpMatrix, material, effect, null);
            CurrentShaderProgram!.Draw2D_GpuInstance(instances, count);
        }

        public void Draw2D_URP(
            Material material,
            Texture2D mainTexture,
            IShaderProgram program,
            in Matrix4x4 mvpMatrix,
            AlignmentBufferList<UrpDrawData> draws,
            ShaderProperties[] materialProperties,
            int count)
        {
            ArgumentNullException.ThrowIfNull(material);

            ShaderEffect effect = material.Effect ?? _defaultUrpEffect;

            SetBlendState(material.Blend);
            ApplyDepthStencilState(material.DepthStencil);
            ApplyRasterizerState(material.Rasterizer);
            SetSamplerState(material.BatchParam.Sampler);

            BindShaderProgram(program);
            // 逐帧矩阵与主贴图走普通 uniform；数值材质属性由 Draw2D_URP 按逐物体打包进 UnityPerMaterial UBO。
            CurrentShaderProgram!.ApplyShaderUniformBuffer(mainTexture, mvpMatrix, material, effect, null);
            CurrentShaderProgram!.Draw2D_URP(draws, materialProperties, count);
        }

        public void Draw3D_Default(
            Material material,
            Texture2D mainTexture,
            in Matrix4x4 mvpMatrix,
            VertexPositionColorTexture[] vertices,
            ushort[] indices)
        {
            ArgumentNullException.ThrowIfNull(material);

            ShaderEffect effect = material.Effect ?? _default3DEffect;
            IShaderProgram program = effect.Program;

            SetBlendState(material.Blend);
            ApplyDepthStencilState(material.DepthStencil);
            ApplyRasterizerState(material.Rasterizer);
            SetSamplerState(material.BatchParam.Sampler);

            BindShaderProgram(program);
            CurrentShaderProgram!.ApplyShaderUniform(mainTexture, mvpMatrix, material, effect, null);
            CurrentShaderProgram!.Draw3D_Default(vertices, indices);
        }

    }
}
