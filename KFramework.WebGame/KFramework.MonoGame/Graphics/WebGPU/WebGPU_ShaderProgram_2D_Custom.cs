namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 自定义 2D 精灵着色器：<see cref="GraphicsDevice.CreateShaderEffect"/> 传入的片元源码按 WGSL 编译，
    /// 顶点复用标准精灵顶点着色器 <c>vs_main</c>（<see cref="WebGPU_ShaderProgram_2D.BasePreludeWgsl"/>）。
    /// <para>
    /// 片元源码的接口契约：提供 <c>@fragment fn fs_main(input : VertexOutput) -&gt; @location(0) vec4&lt;f32&gt;</c>；
    /// 可用输入 <c>input.texCoord</c> / <c>input.color</c>，采样 <c>_MainTex</c> + <c>uSampler</c>，
    /// 读取材质属性 <c>uTransform.time</c> / <c>uTransform.params</c> 等；若引用 <c>uMask</c> /
    /// <c>uMaskSampler</c>，前导会自动补上 3/4 号绑定并在绑定组里提供两张纹理。
    /// </para>
    /// </summary>
    internal sealed class WebGPU_ShaderProgram_2D_Custom : WebGPU_ShaderProgram_2D
    {
        private readonly bool _usesMask;

        internal WebGPU_ShaderProgram_2D_Custom(WebGpuBackend backend, string fragmentSource)
            : this(backend, fragmentSource, UsesMaskBindings(fragmentSource))
        {
        }

        private WebGPU_ShaderProgram_2D_Custom(WebGpuBackend backend, string fragmentSource, bool usesMask)
            : base(backend,
                   (usesMask ? WebGPU_ShaderProgram_2D.MaskPreludeWgsl : WebGPU_ShaderProgram_2D.BasePreludeWgsl)
                   + "\n" + fragmentSource,
                   "自定义着色器")
        {
            _usesMask = usesMask;
        }

        /// <summary>片元源码是否引用遮罩绑定：只看源码文本，避免给未引用的绑定额外塞绑定组条目。</summary>
        private static bool UsesMaskBindings(string fragmentSource)
            => fragmentSource.Contains("uMask", System.StringComparison.Ordinal);

        protected override bool UsesMaskTexture => _usesMask;

        /// <summary>与 WebGL 自定义精灵程序一致：逐帧动画效果不做材质去重短路。</summary>
        public override bool IsAnimated => true;
    }
}
