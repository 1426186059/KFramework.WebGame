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
    /// <para>
    /// 只有本程序全走动态反射：C# 侧 <see cref="WebGPU_WgslReflection"/> 对 WGSL 反射得到 uniform 结构的字段偏移与大小，
    /// 材质属性和默认值按反射结果写入；默认 2D / 3D 程序仍使用手动固定布局。
    /// </para>
    /// </summary>
    internal sealed class WebGPU_ShaderProgram_2D_Custom : WebGPU_ShaderProgram_2D
    {
        private readonly bool _usesMask;

        // 反射得到的 uniform 布局与对应属性应用器（只服务于自定义 WGSL）。
        private readonly WebGpuBackend.ReflectedUniformLayout _layout;
        private readonly WebGpuBackend.ReflectedShaderPropertyApplier _dynamicProperties;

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
            _layout = WebGpuBackend.ReflectedUniformLayout.FromReflection(Reflection);
            _dynamicProperties = new WebGpuBackend.ReflectedShaderPropertyApplier(backend, _layout);
        }

        /// <summary>片元源码是否引用遮罩绑定：只看源码文本，避免给未引用的绑定额外塞绑定组条目。</summary>
        private static bool UsesMaskBindings(string fragmentSource)
            => fragmentSource.Contains("uMask", System.StringComparison.Ordinal);

        protected override bool UsesMaskTexture => _usesMask;

        protected override int UniformBufferSize => _layout.Size;

        /// <summary>
        /// 自定义程序完全按 WGSL 反射布局分配 uniform 槽并应用 Effect / Block 属性；
        /// 默认 2D / 3D 继承基类的手动布局路径。
        /// </summary>
        public override void Apply(Matrix4x4 projection, Material material, ShaderPropertyBlock? block)
        {
            MaterialSampler = material.Sampler;
            ShaderEffect effect = material.Effect!;
            bool hasProperties = !effect.IsEmpty || (block is not null && !block.IsEmpty);
            int slot = Backend.AllocateTransform(projection, _layout, forceNewSlot: hasProperties);

            _dynamicProperties.SetCurrentSlot(slot);
            if (!effect.IsEmpty) _dynamicProperties.ApplyProperties(effect, material.Sampler);
            if (block is not null && !block.IsEmpty) _dynamicProperties.ApplyProperties(block, material.Sampler);
            if (hasProperties) Backend.MarkUniformSlotOverrides();
        }

        /// <summary>与 WebGL 自定义精灵程序一致：逐帧动画效果不做材质去重短路。</summary>
        public override bool IsAnimated => true;
    }
}
