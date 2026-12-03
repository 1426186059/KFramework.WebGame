using KFramework.MonoGame;
using KFramework.MonoGame.Setting;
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
        /// WebGL2 上下文是否开 MSAA（antialias）。
        /// 它只能在创建上下文时决定（Game / GraphicsDevice 构造），运行时改不了 ——
        /// 想对比 MSAA 开 / 关，改这里的值重新运行即可。
        /// </summary>
        private const bool Antialias = true;

        /// <summary>
        /// 图形设备管理器（MonoGame 的标准用法：每个 Game 在构造函数里创建一个并持有它）。
        /// </summary>
        public GraphicsDeviceManager Graphics { get; }

        public CommonTestGame() : base(GraphicsBackendKind.WebGL20, "#game", antialias: Antialias)
        {
            ClearColor = new Color(10, 12, 20);
            IsFixedTimeStep = false;

            Graphics = new GraphicsDeviceManager(this)
            {
                PreferredBackBufferFormat = SurfaceFormat.Color,
                PreferredDepthStencilFormat = DepthFormat.Depth24,
                PreferMultiSampling = Antialias,
                GraphicsProfile = GraphicsProfile.Reach,
            };

            // 设备就绪回调：MonoGame 里通常在这里做与设备绑定的初始化（例如重建 RenderTarget、恢复纹理）。
            Graphics.DeviceCreated += static (sender, _) =>
            {
                var manager = (GraphicsDeviceManager)sender!;
                Console.WriteLine($"[Example1] DeviceCreated：{manager.GraphicsDevice.Viewport.Width} x {manager.GraphicsDevice.Viewport.Height}");
            };

            // 创建设备前的最后一次改参数机会（例如按设备能力调整 PresentInterval / 后备缓冲格式）。
            Graphics.PreparingDeviceSettings += static (_, args) =>
            {
                args.GraphicsDeviceInformation.PresentationParameters.RenderTargetUsage = RenderTargetUsage.DiscardContents;
            };

            // 组件式接入 MonoGameExtend：输入（自动激活键鼠/触摸）、KTime、场景树、
            // KTween / KTimer 等全由它每帧驱动，本类不再重写 Update / Draw 转发。
            Components.Add(new KEngineComponent(this));
        }

        protected override void Initialize()
        {
            // 把上面设置的偏好应用到设备（Game 在进入 Initialize 之前已让管理器接管 GraphicsDevice）。
            Graphics.ApplyChanges();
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
