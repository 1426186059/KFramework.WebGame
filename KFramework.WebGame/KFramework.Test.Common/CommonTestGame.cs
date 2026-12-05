using KFramework.MonoGame;
using KFramework.MonoGameExtend;

using KFramework.Test.Common.Tests;

namespace KFramework.Test.Common
{

    /// <summary>
    /// 例子1：引擎功能测试宿主。
    /// 只负责初始化引擎（输入 / 场景管理器 / 默认字体）与加载内容包，
    /// 具体的测试项在 Tests/ 下「一个模块一个文件夹」地添加，由 <see cref="TestMainScene"/> 入口进入。
    /// </summary>
    public sealed class CommonTestGame : Game
    {
        /// <summary>
        /// WebGL2 画布是否开抗锯齿（对应 <see cref="GraphicsDeviceSetting.Antialias"/>）。
        /// 它只能在创建上下文时决定，运行时改不了 ——
        /// 想对比抗锯齿开 / 关，改这里的值重新运行即可。
        /// </summary>
        private const bool Antialias = true;

        /// <summary>
        /// 图形设备管理器（MonoGame 的标准用法：每个 Game 在构造函数里创建一个并持有它）。
        /// </summary>
        public GraphicsDeviceSetting Graphics { get; }

        public CommonTestGame() : base(GraphicsBackendKind.WebGL20, "#game")
        {
            ClearColor = new Color(10, 12, 20);
            IsFixedTimeStep = false;

            Graphics = new GraphicsDeviceSetting
            {
                Antialias = Antialias,
                PreferredBackBufferFormat = SurfaceFormat.Color,
                PreferredDepthStencilFormat = DepthFormat.Depth24,
            };
            Graphics.Apply();

            // 设备就绪回调：MonoGame 里通常在这里做与设备绑定的初始化（例如重建 RenderTarget、恢复纹理）。
            DeviceCreated += static (sender, _) =>
            {
                var game = (Game)sender!;
                Console.WriteLine($"[Example1] DeviceCreated：{game.GraphicsDevice.Viewport.Width} x {game.GraphicsDevice.Viewport.Height}");
            };

            // 创建设备前的最后一次改参数机会（例如按设备能力调整 PresentInterval / 后备缓冲格式）。
            PreparingDeviceSettings += static (_, args) =>
            {
                args.GraphicsDeviceSetting.PresentationParameters.RenderTargetUsage = RenderTargetUsage.DiscardContents;
            };

            // 组件式接入 MonoGameExtend：输入（自动激活键鼠/触摸）、KTime、场景树、
            // KTween / KTimer 等全由它每帧驱动，本类不再重写 Update / Draw 转发。
            Components.Add(new KEngineComponent(this));
        }

        protected override void Initialize()
        {
            base.Initialize();
        }

        protected override async Task LoadContentAsync()
        {
            // 启动时把引擎全局设置（如 createImageBitmap 选项）一次性写入 TS 侧。
            JSEngineSetting.Apply();

            // 测试界面用程序化生成的系统字体，不依赖任何字体资源
            KDefaultRes.DefaultSpriteFont = new SpriteFont(20f);

            // 加载全部 AssetBundle（含 Content/raw/Bundles/fonts 下的 ttf 字体）
            await ContentManager.Default.LoadAsync().ConfigureAwait(false);

            await KSceneMgr.SetMainSceneAsync(new TestMainScene());
        }
    }

}
