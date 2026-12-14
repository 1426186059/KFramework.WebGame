namespace KFramework.MonoGame
{
    /// <summary>
    /// WebGPU 自定义 2D 精灵着色器（public，外部可直接 <c>new WebGPU_ShaderProgram_2D_Custom(device, wgsl)</c> 使用）：
    /// 传入的永远是<b>完整 WGSL 程序</b>（含 struct 声明、<c>@group/@binding</c> 资源绑定、<c>@vertex vs_main</c> 与
    /// <c>@fragment fs_main</c>），引擎不再拼任何前导/顶点代码，直接编译整段 WGSL。
    /// <para>
    /// 顶点输入/输出需与标准精灵契约一致（<c>position</c> / <c>color</c> / <c>texCoord</c> 与
    /// <c>clipPosition</c> / <c>texCoord</c> / <c>color</c> / <c>instanceIndex</c>）；
    /// <c>@group(0) @binding(0)</c> 的 uniform 必须含 mat4 字段 <c>proj</c>。
    /// 是否绑定遮罩纹理由 WGSL 反射结果里是否存在名为 <c>uMask</c> 的绑定决定，不再扫描源码文本。
    /// </para>
    /// <para>
    /// 只有本程序全走动态反射：C# 侧 <see cref="WebGPU_WgslReflection"/> 对 WGSL 反射得到 uniform 结构的字段偏移与大小，
    /// 材质属性和默认值按反射结果写入；默认 2D / 3D 程序仍使用手动固定布局。
    /// </para>
    /// </summary>
    public sealed class WebGPU_ShaderProgram_2D_Custom : WebGPUShaderProgramBase
    {
        private readonly bool _usesMask;

        // 反射得到的 uniform 布局与对应属性应用器（只服务于自定义 WGSL）。
        private readonly WebGpuBackend.ReflectedUniformLayout _layout;
        private readonly WebGpuBackend.ReflectedShaderPropertyApplier _dynamicProperties;

        /// <summary>
        /// 用完整的 WGSL 程序源码创建自定义 2D 精灵着色器程序。程序归属 <paramref name="device"/> 的 WebGPU 后端，随设备释放。
        /// </summary>
        public WebGPU_ShaderProgram_2D_Custom(GraphicsDevice device, string wgslSource)
            : base(ResolveBackend(device, wgslSource), wgslSource, "自定义着色器")
        {
            _layout = WebGpuBackend.ReflectedUniformLayout.FromReflection(Reflection);
            _usesMask = HasMaskBinding();
            _dynamicProperties = new WebGpuBackend.ReflectedShaderPropertyApplier(Backend, _layout);
            Backend.OwnProgram(this);
        }

        /// <summary>从公开的 GraphicsDevice 取 WebGPU 后端，并校验 WGSL 程序源码非空。</summary>
        private static WebGpuBackend ResolveBackend(GraphicsDevice device, string wgslSource)
        {
            ArgumentNullException.ThrowIfNull(device);
            if (string.IsNullOrWhiteSpace(wgslSource))
            {
                throw new ArgumentException("自定义 WGSL 程序源码不能为空。", nameof(wgslSource));
            }
            return device.Backend as WebGpuBackend
                ?? throw new InvalidOperationException(
                    $"[webgpu] 当前设备后端「{device.BackendName}」不是 WebGPU，不能创建 WebGPU 自定义着色器。");
        }

        /// <summary>WGSL 是否声明了 <c>uMask</c> 绑定：看反射结果，不再看源码文本。</summary>
        private bool HasMaskBinding()
        {
            foreach (WebGPU_WgslReflection.BindingInfo binding in Reflection.Bindings)
            {
                if (binding.Name == "uMask")
                {
                    return true;
                }
            }
            return false;
        }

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
