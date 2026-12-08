namespace KFramework.MonoGame
{
    /// <summary>
    /// 引擎启动设置：只在构造 <see cref="Game"/> 时传入，一旦确定就不再变化（属性只用 init 赋值）。
    /// <para>
    /// 这里放"决定图形上下文怎么建、建完就改不了"的参数：后端、画布选择器、画布抗锯齿。
    /// 运行期可以改并重新生效的参数（呈现参数等）在 <see cref="EngineRuntimeSetting"/>。
    /// </para>
    /// </summary>
    public readonly partial struct EngineInitSetting
    {
        public readonly struct WebGPUSetting
        {
            public WebGPUSetting() { }

            /// <summary>
            /// 画布多重采样数（MSAA sampleCount）：WebGPU 的 context.configure 没有 antialias 项（交换链恒为单采样），
            /// 这里指定画布按几重采样纹理 + resolveTarget 解析配置（1=不开，4=4x MSAA，见 render_webgpu.ts），只能在建上下文时定死。
            /// 实际值会被钳制到设备支持的上限（MAX_SAMPLES）。离屏 RenderTarget 的采样数由 <see cref="RenderTarget2D.MultiSampleCount"/> 单独控制。
            /// </summary>
            public int Multisampling { get; init; } = 1;

            /// <summary>
            /// 画布 alpha 合成模式：<c>"premultiplied"</c>（默认，与引擎预乘 alpha 约定一致）或 <c>"opaque"</c>。
            /// 对应 GPUCanvasConfiguration.alphaMode，影响浏览器把 canvas 贴到页面时如何解释 RGB。
            /// </summary>
            public string AlphaMode { get; init; } = "premultiplied";

            /// <summary>
            /// 画布纹理格式。默认 <c>"rgba8unorm"</c>（照现状：屏幕缓冲与离屏 RT 同格式，拷贝合法）。
            /// 可选 <c>"bgra8unorm"</c> 等浏览器支持的格式；改格式须保证管线 colorFormat 一致。
            /// </summary>
            public string CanvasFormat { get; init; } = "rgba8unorm";

            /// <summary>
            /// requestAdapter 的功耗偏好：<c>"high-performance"</c> / <c>"low-power"</c> / 空串（浏览器默认）。
            /// </summary>
            public string PowerPreference { get; init; } = "high-performance";

            /// <summary>requestAdapter 的 forceFallbackAdapter（强制使用软件 / 回退适配器，调试用）。</summary>
            public bool ForceFallbackAdapter { get; init; } = false;

            /// <summary>
            /// 是否请求纹理压缩特性（bc / etc2 / astc，仅 adapter 支持时）。默认 true，与现状一致。
            /// 关掉可让 KTX2 走 RGBA8 回退路径，便于排查压缩纹理相关问题。
            /// </summary>
            public bool EnableTextureCompressionFeatures { get; init; } = true;
        }
    }
}
