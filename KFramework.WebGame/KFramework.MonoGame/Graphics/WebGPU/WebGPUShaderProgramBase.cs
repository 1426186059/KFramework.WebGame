namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 着色器程序的公共虚基类：持有后端引用，提供 <see cref="IShaderProgram"/> 标记之外
    /// 所有 WebGPU 程序共用的操作。WebGPU 目前只有默认精灵管线，故这里实现的是默认行为；
    /// 实例化 / URP 尚未接入（后端能力查询返回 false，不会走到这里）。
    /// </summary>
    internal abstract class WebGPUShaderProgramBase : IShaderProgram, IDisposable
    {
        protected readonly WebGpuBackend Backend;

        protected WebGPUShaderProgramBase(WebGpuBackend backend)
        {
            Backend = backend ?? throw new ArgumentNullException(nameof(backend));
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
