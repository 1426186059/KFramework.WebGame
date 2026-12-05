namespace KFramework.MonoGame
{
    /// <summary>
    /// 图形设备设置：纯数据类，只记录"希望怎么创建 / 配置 GraphicsDevice"。
    /// 设备的创建、呈现参数应用、事件触发和释放都由 <see cref="Game"/> 负责。
    /// </summary>
    public class GraphicsDeviceSetting
    {
        /// <summary>把本设置登记并应用到 <see cref="Game.Current"/>。</summary>
        public void Apply()
        {
            Game game = Game.Current ?? throw new InvalidOperationException("Game.Current 尚未初始化，无法应用图形设置。");
            game.ApplyGraphicsSettings(this);
        }

        /// <summary>
        /// 画布抗锯齿开关：对应创建 WebGL / WebGPU 上下文时的 antialias 选项，只能在建上下文时决定，运行时改不了。
        /// 这里只开或关，具体用哪种抗锯齿算法（多重采样 MSAA、超级采样 SSAA 等）由浏览器 / 驱动决定，不由本引擎指定。
        /// 离屏 RenderTarget 的多重采样是另一回事，由 <see cref="RenderTarget2D.MultiSampleCount"/> 单独控制，与本开关无关。
        /// </summary>
        public bool Antialias { get; set; } = false;

        /// <summary>实际用于创建 / 配置设备的呈现参数。</summary>
        public PresentationParameters PresentationParameters { get; set; } = new();

        /// <summary>期望的后备缓冲像素格式。</summary>
        public SurfaceFormat PreferredBackBufferFormat
        {
            get => PresentationParameters.BackBufferFormat;
            set => PresentationParameters.BackBufferFormat = value;
        }

        /// <summary>期望的深度 / 模板缓冲格式。</summary>
        public DepthFormat PreferredDepthStencilFormat
        {
            get => PresentationParameters.DepthStencilFormat;
            set => PresentationParameters.DepthStencilFormat = value;
        }

        /// <summary>是否使用 DX9 风格的像素寻址（XNA 兼容）。</summary>
        public bool PreferHalfPixelOffset { get; set; }

        /// <summary>
        /// 期望的呈现间隔 —— 也就是「限帧」。
        /// 浏览器强制 VSync，这里不是垂直同步开关，只是按 rAF 隔帧绘制。
        /// </summary>
        public PresentInterval PreferredPresentInterval
        {
            get => PresentationParameters.PresentationInterval;
            set => PresentationParameters.PresentationInterval = value;
        }

        /// <summary>设备旋转时允许的方向。本后端仅记录。</summary>
        public DisplayOrientation SupportedOrientations
        {
            get => PresentationParameters.DisplayOrientation;
            set => PresentationParameters.DisplayOrientation = value;
        }
    }
}
