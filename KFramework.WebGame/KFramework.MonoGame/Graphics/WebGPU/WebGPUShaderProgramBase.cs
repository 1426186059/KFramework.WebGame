using System.Runtime.InteropServices;

namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 着色器程序的公共虚基类（所有 WebGPU_ShaderProgram_* 直接继承本类，不再有中间基类）：
    /// 持有后端引用与本程序的 WGSL shader module 句柄（照 WebGL 侧
    /// <see cref="WebGLShaderProgramBase"/> 持有 program 句柄的分工），并提供 <see cref="IShaderProgram"/>
    /// 标记之外所有 WebGPU 程序共用的操作，并照 WebGL 侧持有手动固定布局的 <see cref="ManualProperties"/>：
    /// Effect 默认属性先写、Block 覆盖后写。默认精灵 / 3D 网格管线走这里（手动布局）；
    /// 自定义 WGSL（<see cref="WebGPU_ShaderProgram_2D_Custom"/>）重写 <see cref="Apply"/> 走反射布局。
    /// 另提供 2D 精灵批次共用的索引绘制回放（<see cref="DrawUserIndexedPrimitives"/>）。
    /// 实例化 / URP 尚未接入（后端能力查询返回 false，不会走到这里）。
    /// </summary>
    public abstract class WebGPUShaderProgramBase : IShaderProgram, IDisposable
    {
        internal readonly WebGpuBackend Backend;
        internal readonly WebGpuBackend.ManualShaderPropertyApplier ManualProperties;

        /// <summary>WGSL 编译出的着色器模块句柄：基类统一创建，后端建管线时复用。</summary>
        internal readonly int _jsHandle_shaderModule;

        /// <summary>C# 侧对 WGSL 源码的反射结果（绑定组布局 + uniform 成员布局），后端建管线与自定义程序写属性共用。</summary>
        internal readonly WebGPU_WgslReflection.Reflection Reflection;

        private bool _disposed;

        internal WebGPUShaderProgramBase(string wgslSource, string label)
        {
            Backend = ResolveWebGPUBackend();
            ManualProperties = new WebGpuBackend.ManualShaderPropertyApplier(Backend);
            Reflection = WebGPU_WgslReflection.Reflect(wgslSource);
            _jsHandle_shaderModule = JSBind_WebGPU.CreateShaderModule(wgslSource);
            if (_jsHandle_shaderModule == 0)
                throw new InvalidOperationException($"[webgpu] 创建 {label} 着色器模块失败。");
            Backend.RegisterShaderReflection(_jsHandle_shaderModule, Reflection);
        }

        /// <summary>从当前设备的后端取 WebGPU 后端；当前不是 WebGPU 时直接报错（不去创建 WGSL 资源）。</summary>
        private static WebGpuBackend ResolveWebGPUBackend()
        {
            IGraphicsBackend? backend = Game.Current?.GraphicsDevice?.Backend;
            if (backend is WebGpuBackend webgpu)
            {
                return webgpu;
            }
            throw new InvalidOperationException(
                $"[webgpu] 当前渲染后端「{backend?.Name ?? "未初始化"}」不是 WebGPU，不能创建 WebGPU 着色器程序。");
        }

        /// <summary>写投影矩阵 + Effect 默认属性 + Block 覆盖属性（同名以块为准，照 WebGL 侧调用顺序）。</summary>
        public virtual void Apply(Matrix4x4 projection, Material material, ShaderEffect effect, ShaderPropertyBlock? block)
        {
            bool hasProperties = !effect.IsEmpty || (block is not null && !block.IsEmpty);
            int slot = Backend.AllocateTransform(projection, forceNewSlot: hasProperties);

            ManualProperties.SetCurrentSlot(slot);
            if (!effect.IsEmpty) ManualProperties.ApplyProperties(effect);
            if (block is not null && !block.IsEmpty) ManualProperties.ApplyProperties(block);
        }

        /// <summary>应用主贴图（_MainTex），走通用属性应用器。</summary>
        public virtual void ApplyMainTexture(Texture2D texture)
        {
            ManualProperties.ApplyMainTexture(texture);
        }

        /// <summary>2D 精灵程序绑定组是否带 uMask / uMaskSampler（默认带，自定义程序按反射结果覆盖）。</summary>
        protected virtual bool UsesMaskTexture => true;

        /// <summary>2D 精灵程序绑定组里 uniform 缓冲声明的字节数：默认 2D 用手动固定布局，自定义 WGSL 用反射得到的大小。</summary>
        protected virtual int UniformBufferSize => WebGpuBackend.FrameUniformSizeInBytes;

        /// <summary>
        /// 把一段精灵顶点上传并发起索引绘制（照 WebGL 侧 <see cref="WebGL_ShaderProgram_2D_Default.Draw2D_Default"/> 的分工）；
        /// 默认 2D 与自定义 2D 程序共用（3D 网格程序不走此路径）。
        /// <para>
        /// WebGPU 的 2D 顶点 / 索引缓冲与 uniform 槽由后端统一管理（3D 网格路径也共享同一块顶点缓冲），
        /// 因此这里通过 <see cref="Backend"/> 读取状态与记账，实际的 JSBind 下发与 DrawIndexed 由本程序完成。
        /// 静态索引以"每个四边形内部编号"为基准，靠 baseVertex 偏移到本批次顶点区间。
        /// </para>
        /// </summary>
        internal void DrawUserIndexedPrimitives(VertexPositionColorTexture[] vertices, int start, int end)
        {
            int vRun = end - start;
            if (vRun <= 0)
            {
                return;
            }

            Backend.EnsureFrameActive();

            Texture2D? boundTexture = Backend.BoundTexture;
            if (boundTexture is null || boundTexture._jsHandle_texture == 0)
            {
                // 没有绑定纹理就无从采样，跳过（WebGL 侧会绑到 0 号纹理，行为不同但 2D 链路必先绑纹理）。
                return;
            }
            int _jsHandle_texture = boundTexture._jsHandle_texture;

            int _jsHandle_pipeline = Backend.GetOrCreatePipeline(_jsHandle_shaderModule);
            // 逐贴图 ImportSetting.Sampler 优先，为空沿用 SpriteBatch.Begin 的全局采样器。
            SamplerState effectiveSampler = Backend.ResolveSampler(boundTexture);
            int _jsHandle_sampler = Backend.GetOrCreateSampler(effectiveSampler);

            int _jsHandle_maskTexture = 0;
            int _jsHandle_maskSampler = 0;
            if (UsesMaskTexture)
            {
                // uMask 未设置时用主贴图占位（uParams.w=0 时着色器不会用到它的颜色）。
                Texture2D maskTexture = Backend.BoundMaskTexture ?? boundTexture;
                _jsHandle_maskTexture = maskTexture._jsHandle_texture;
                if (_jsHandle_maskTexture == 0) _jsHandle_maskTexture = _jsHandle_texture;
                _jsHandle_maskSampler = Backend.GetOrCreateSampler(Backend.ResolveSampler(maskTexture));
            }

            int _jsHandle_bindGroup = Backend.GetOrCreateBindGroup(
                _jsHandle_pipeline, _jsHandle_texture, _jsHandle_sampler,
                _jsHandle_maskTexture, _jsHandle_maskSampler, Backend.UniformSlot, UniformBufferSize);

            if (Backend.VertexBump + vRun > WebGpuBackend.MaxSpritesPerFrame * WebGpuBackend.VerticesPerSprite)
                throw new InvalidOperationException(
                    $"[webgpu] 单帧顶点超出容量：上限 {WebGpuBackend.MaxSpritesPerFrame} 个精灵，已用 {Backend.VertexBump / WebGpuBackend.VerticesPerSprite} 个。");

            int baseVertex = Backend.VertexBump;
            JSBind_WebGPU.WriteBuffer(
                Backend._jsHandle_vertexBuffer,
                baseVertex * WebGpuBackend.VertexSizeInBytes,
                MemoryMarshal.AsBytes(vertices.AsSpan(start, vRun)));

            JSBind_WebGPU.SetPipeline(_jsHandle_pipeline);
            JSBind_WebGPU.SetVertexBuffer(0, Backend._jsHandle_vertexBuffer);
            JSBind_WebGPU.SetIndexBuffer(Backend._jsHandle_indexBuffer, "uint16");
            JSBind_WebGPU.SetBindGroup(0, _jsHandle_bindGroup);
            JSBind_WebGPU.DrawIndexed(vRun / WebGpuBackend.VerticesPerSprite * WebGpuBackend.IndicesPerSprite, 1, 0, baseVertex);

            Backend.VertexBump += vRun;
        }

        public virtual void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            Backend.UnregisterShaderReflection(_jsHandle_shaderModule);
            JSBind_WebGPU.DestroyShaderModule(_jsHandle_shaderModule);
        }
    }
}
