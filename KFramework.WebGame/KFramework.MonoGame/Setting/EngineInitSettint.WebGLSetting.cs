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
        public readonly struct WebGLSetting
        {
            public WebGLSetting() { }

            /// <summary>
            /// 画布抗锯齿：对应 getContext('webgl2', { antialias }) 的 antialias 属性，只能在建上下文时定死，运行时改不了。
            /// 具体用 MSAA / SSAA 由浏览器 / 驱动决定；离屏 RenderTarget 的多重采样是另一回事，
            /// 由 <see cref="RenderTarget2D.MultiSampleCount"/> 单独控制，与本开关无关。
            /// </summary>
            public bool Antialias { get; init; } = false;

            /// <summary>
            /// 画布是否带 alpha 通道。false：canvas 背景恒不透明，浏览器直接覆盖页面（无 alpha 混合）。
            /// 偏亮 / 漏底排查时可试 true 配合 <see cref="PremultipliedAlpha"/>。
            /// </summary>
            public bool Alpha { get; init; } = false;

            /// <summary>
            /// 画布内容是否按预乘 alpha 解释（对应 WebGLContextAttributes.premultipliedAlpha）。
            /// 仅当 <see cref="Alpha"/> 为 true 时才有意义。
            /// </summary>
            public bool PremultipliedAlpha { get; init; } = false;

            /// <summary>是否保留绘图缓冲（浏览器合成后不清空）。默认 false，性能更好。</summary>
            public bool PreserveDrawingBuffer { get; init; } = false;

            /// <summary>是否申请深度缓冲。默认 true；关掉可省显存，但深度测试失效。</summary>
            public bool Depth { get; init; } = true;

            /// <summary>是否申请模板缓冲。默认 true（引擎历史值）；关掉则 StencilState 形同虚设。</summary>
            public bool Stencil { get; init; } = true;

            /// <summary>GPU 功耗偏好：'high-performance' / 'low-power' / 'default'。</summary>
            public string PowerPreference { get; init; } = "high-performance";

            /// <summary>是否请求低延迟模式（少数浏览器支持，可能跳过合成缓冲）。</summary>
            public bool Desynchronized { get; init; } = false;
        }
    }
}
