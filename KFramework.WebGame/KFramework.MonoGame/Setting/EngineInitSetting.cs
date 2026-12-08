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

        public static EngineInitSetting Default => new();

        public EngineInitSetting()
        {

        }

        /// <summary>
        /// 渲染后端。<see cref="GraphicsBackendKind.WebGPU"/> 的设备异步创建（requestAdapter / requestDevice），
        /// WebGL 2.0 / Canvas2D 同步创建。
        /// </summary>
        public GraphicsBackendKind Backend { get; init; } = GraphicsBackendKind.WebGL20;

        /// <summary>画布选择器或 DOM id（页面里没有时引擎自动建一块全屏画布）。</summary>
        public string CanvasSelector { get; init; } = "#game";

        /// <summary>
        /// 画布抗锯齿开关：对应创建 WebGL / WebGPU 上下文时的 antialias 选项，只能在建上下文时决定，运行时改不了。
        /// 这里只开或关，具体用哪种抗锯齿算法（多重采样 MSAA、超级采样 SSAA 等）由浏览器 / 驱动决定，不由本引擎指定。
        /// 离屏 RenderTarget 的多重采样是另一回事，由 <see cref="RenderTarget2D.MultiSampleCount"/> 单独控制，与本开关无关。
        /// </summary>
        public bool Antialias { get; init; } = false;

        /// <summary>WebGL 2.0 后端专用上下文设置（getContext 的属性）。仅 Backend=WebGL20 时生效。</summary>
        public EngineInitSetting.WebGLSetting WebGL { get; init; } = new();

        /// <summary>WebGPU 后端专用上下文设置（context.configure / adapter 选项）。仅 Backend=WebGPU 时生效。</summary>
        public EngineInitSetting.WebGPUSetting WebGPU { get; init; } = new();
    }
}
