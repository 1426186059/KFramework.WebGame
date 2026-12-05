using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace KFramework.Test.WebGPU
{

    /// <summary>
    /// 例子3：WebGPU 渲染专项测试宿主。
    /// <para>
    /// 设备由 Game 在 Run 进入 Initialize 之前异步创建（照 MonoGame 的 DoInitialize）：
    /// 构造时指定 <see cref="GraphicsBackendKind.WebGPU"/>，Game 内部 <c>await GraphicsDevice.CreateAsync</c>
    /// （WebGPU 优先，不支持回落 WebGL 2.0），因此本类不再自己建设备、也不在构造里收 device。
    /// 启动进入 <see cref="Tests.MainScene"/> 总纲页，可点条目或按数字键进入各测试页。
    /// 若浏览器不支持 WebGPU，<see cref="GraphicsDevice.CreateAsync"/> 会回落到 WebGL 2.0，
    /// 此时各页面仍可运行，只是总纲页显示的后端名会变成 "WebGL2"。
    /// </para>
    /// </summary>
    public sealed class WebGpuTestGame : Game
    {
        /// <summary>
        /// 图形设备设置：<see cref="GraphicsDeviceSetting.Apply"/> 把本设置登记给 Game，
        /// 设备创建后由 Game 按其中的呈现参数配置画布。构造完立刻 Apply，不放到 Initialize。
        /// </summary>
        private readonly GraphicsDeviceSetting _graphics;

        public WebGpuTestGame() : base(GraphicsBackendKind.WebGPU, "#game")
        {
            ClearColor = new Color(10, 12, 20);
            IsFixedTimeStep = false;

            // Antialias 是【画布】的抗锯齿开关（离屏 RT 的多重采样由各自 MultiSampleCount 决定，与此无关）。
            // 当前用 false：WebGPU 下画布一旦开抗锯齿（带多重采样 + 解析目标），切回画布时用 load 续画就保不住内容
            // （"测试来回切"会丢掉切换前画的东西）。这是验证该问题的临时设置。
            _graphics = new GraphicsDeviceSetting
            {
                Antialias = false,
                PreferredBackBufferFormat = SurfaceFormat.Color,
                PreferredDepthStencilFormat = DepthFormat.Depth24,
            };
            _graphics.Apply();

            // 组件式接入 MonoGameExtend：输入、KTime、场景树、KTween / KTimer 等全由它每帧驱动，
            // 本类不再重写 Draw 转发。键盘保持默认的 window 全局捕获（而非画布）：画布监听要求画布处于焦点，
            // 一旦焦点被页面或开发者工具抢走，键盘就完全收不到事件。
            Components.Add(new KEngineComponent(this));
        }

        protected override void Initialize()
        {
            base.Initialize();
        }

        protected override async Task LoadContentAsync()
        {
            KDefaultRes.DefaultSpriteFont = new SpriteFont(20f);

            await KSceneMgr.SetMainSceneAsync(new Tests.MainScene());
            return;
        }

        protected override void Update(GameTime gameTime)
        {
            // 输入 / KTime / 场景树由 KEngineComponent 驱动，这里只处理全局按键切页。
            HandleGlobalKeys();
        }

        /// <summary>
        /// 全局按键：在任何测试页都能切换，不必先退回总纲。
        /// 数字 1..3 直达对应测试页，Esc 回总纲（各页左上角的「← 总纲」按钮同样有效）。
        /// </summary>
        private async void HandleGlobalKeys()
        {
            if (Input_KeyBoard.GetKeyDown(Keys.Escape))
            {
                await KSceneMgr.SetMainSceneAsync(new Tests.MainScene());
                return;
            }

            Keys[] digits = [Keys.Digit1, Keys.Digit2, Keys.Digit3, Keys.Digit4];
            for (int i = 0; i < Tests.TestRegistry.Entries.Count && i < digits.Length; i++)
            {
                if (Input_KeyBoard.GetKeyDown(digits[i]))
                {
                    await KSceneMgr.SetMainSceneAsync(Tests.TestRegistry.Entries[i].Factory());
                    return;
                }
            }
        }
    }

}
