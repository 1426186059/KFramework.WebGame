namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 着色器程序的公共虚基类：持有后端引用与本程序的 WGSL shader module 句柄（照 WebGL 侧
    /// <see cref="WebGLShaderProgramBase"/> 持有 program 句柄的分工），并提供 <see cref="IShaderProgram"/>
    /// 标记之外所有 WebGPU 程序共用的操作，并照 WebGL 侧持有手动固定布局的 <see cref="WebGpuBackend.ManualShaderPropertyApplier"/>：
    /// Effect 默认属性先写、Block 覆盖后写。WebGPU 目前只有默认精灵 / 3D 网格管线走这里（手动布局）；
    /// 自定义 WGSL（<see cref="WebGPU_ShaderProgram_2D_Custom"/>）重写 <see cref="Apply"/> 走反射布局。
    /// 实例化 / URP 尚未接入（后端能力查询返回 false，不会走到这里）。
    /// </summary>
    internal abstract class WebGPUShaderProgramBase : IShaderProgram, IDisposable
    {
        protected readonly WebGpuBackend Backend;
        protected readonly WebGpuBackend.ManualShaderPropertyApplier ManualProperties;

        /// <summary>材质全局采样器，Apply 时记住，供 ApplyMainTexture 回退。</summary>
        protected SamplerState MaterialSampler = SamplerState.Point;

        /// <summary>WGSL 编译出的着色器模块句柄：基类统一创建，后端建管线时复用。</summary>
        internal readonly int _jsHandle_shaderModule;

        /// <summary>C# 侧对 WGSL 源码的反射结果（绑定组布局 + uniform 成员布局），后端建管线与自定义程序写属性共用。</summary>
        internal readonly WebGPU_WgslReflection.Reflection Reflection;

        private bool _disposed;

        protected WebGPUShaderProgramBase(WebGpuBackend backend, string wgslSource, string label)
        {
            Backend = backend ?? throw new ArgumentNullException(nameof(backend));
            ManualProperties = new WebGpuBackend.ManualShaderPropertyApplier(Backend);
            Reflection = WebGPU_WgslReflection.Reflect(wgslSource);
            _jsHandle_shaderModule = JSBind_WebGPU.CreateShaderModule(wgslSource);
            if (_jsHandle_shaderModule == 0)
                throw new InvalidOperationException($"[webgpu] 创建 {label} 着色器模块失败。");
            Backend.RegisterShaderReflection(_jsHandle_shaderModule, Reflection);
        }

        /// <summary>写投影矩阵 + Effect 默认属性 + Block 覆盖属性（同名以块为准，照 WebGL 侧调用顺序）。</summary>
        public virtual void Apply(Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
        {
            MaterialSampler = material.Sampler;
            ShaderEffect effect = material.Effect!;
            bool hasProperties = !effect.IsEmpty || (block is not null && !block.IsEmpty);
            int slot = Backend.AllocateTransform(projection, forceNewSlot: hasProperties);

            ManualProperties.SetCurrentSlot(slot);
            if (!effect.IsEmpty) ManualProperties.ApplyProperties(effect, material.Sampler);
            if (block is not null && !block.IsEmpty) ManualProperties.ApplyProperties(block, material.Sampler);
        }

        /// <summary>应用主贴图（_MainTex），走通用属性应用器。</summary>
        public virtual void ApplyMainTexture(Texture2D texture)
        {
            ManualProperties.ApplyMainTexture(texture, MaterialSampler);
        }

        public virtual bool IsAnimated => false;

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
