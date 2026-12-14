namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 着色器程序的公共虚基类：持有后端引用与本程序的 WGSL shader module 句柄（照 WebGL 侧
    /// <see cref="WebGLShaderProgramBase"/> 持有 program 句柄的分工），并提供 <see cref="IShaderProgram"/>
    /// 标记之外所有 WebGPU 程序共用的操作。WebGPU 目前只有默认精灵 / 3D 网格管线，故这里实现的是默认行为；
    /// 实例化 / URP 尚未接入（后端能力查询返回 false，不会走到这里）。
    /// </summary>
    internal abstract class WebGPUShaderProgramBase : IShaderProgram, IDisposable
    {
        protected readonly WebGpuBackend Backend;

        /// <summary>WGSL 编译出的着色器模块句柄：基类统一创建，后端建管线时复用。</summary>
        internal readonly int _jsHandle_shaderModule;

        protected WebGPUShaderProgramBase(WebGpuBackend backend, string wgslSource, string label)
        {
            Backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _jsHandle_shaderModule = JSBind_WebGPU.CreateShaderModule(wgslSource);
            if (_jsHandle_shaderModule == 0)
                throw new InvalidOperationException($"[webgpu] 创建 {label} 着色器模块失败。");
        }

        /// <summary>Write 投影矩阵到一个新的 uniform 槽位（着色器属性无对应槽位，material/block 忽略）。</summary>
        public virtual void Apply(Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
        {
            Backend.AllocateTransform(projection);
        }

        public virtual void ApplyMainTexture(Texture2D texture)
        {
            Backend.BindTexture(texture);
        }

        public virtual bool IsAnimated => false;

        public virtual void Dispose() { }
    }
}
