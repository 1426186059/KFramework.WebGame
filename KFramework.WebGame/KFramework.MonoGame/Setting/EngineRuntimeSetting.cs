namespace KFramework.MonoGame
{
    /// <summary>
    /// 引擎运行期设置：游戏运行中可随时改并重新 <see cref="Apply"/> 生效的图形参数（呈现参数那一批）。
    /// 与 <see cref="EngineInitSetting"/> 的分工：建上下文时定死、之后改不了的（后端 / 画布 / 抗锯齿）放启动设置里。
    /// 本类只记录"希望怎么配置设备"，真正的创建 / 应用 / 事件触发 / 释放都由 <see cref="Game"/> 负责。
    /// </summary>
    public class EngineRuntimeSetting
    {
        public void Apply()
        {
            Game.Current?.ApplyGraphicsSettings();
        }

        /// <summary>实际用于配置设备的呈现参数。</summary>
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
        /// 全局预乘 alpha 开关（WebGL 上传纹理时 GPU 把 RGB×alpha，pixelStorei UNPACK_PREMULTIPLY_ALPHA_WEBGL）。
        /// <para>预乘是全局约定，不逐纹理设置：开启时所有纹理、顶点色、清屏色统一预乘，
        /// 配套混合须用 <see cref="BlendState.AlphaBlend"/>（源因子 One）；
        /// 引擎默认 false，保持原非预乘行为。</para>
        /// </summary>
        public bool PremultiplyAlpha { get; set; }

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

        /// <summary>每帧绘制前的清屏色。</summary>
        public Color ClearColor { get; set; } = new Color(12, 14, 24);

        /// <summary>
        /// 是否使用固定时间步长（经典 MonoGame 行为）。
        /// <list type="bullet">
        /// <item><description>true：主循环按 <see cref="TargetElapsedTime"/> 恒定间隔跑 Update，攒够一个间隔跑一次（可一帧多次），
        /// 不足一个间隔则跳过本帧渲染——Draw 被压到固定率，渲染与逻辑天然同频，因此无需渲染插值。</description></item>
        /// <item><description>false（本引擎默认，推荐用于 Web）：每渲染帧跑一次 Update，dt 用两次 rAF 的真实间隔（可变 dt）。
        /// 需要“稳定步长的物理”时在 Update 里用 <see cref="FixedUpdteFunc"/> 自行固定步进，
        /// 并可用其 <see cref="FixedUpdteFunc.InterpolationAlpha"/> 做渲染插值消除高刷屏抖动。</description></item>
        /// </list>
        /// 注：本引擎默认 true，与 MonoGame 一致；Web 上更推荐设 false 用“可变 dt + FixedUpdteFunc”。
        /// </summary>
        public bool IsFixedTimeStep { get; set; } = true;

        /// <summary>固定步长模式下单次 Update 的间隔（默认 1/60 秒）。仅当 <see cref="IsFixedTimeStep"/> 为 true 时生效。</summary>
        public TimeSpan TargetElapsedTime { get; set; } = TimeSpan.FromTicks(TimeSpan.TicksPerSecond / 60);
    }
}
