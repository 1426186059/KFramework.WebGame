using KFramework.Pikafish.WebClient2.Game;
using KFramework.Pikafish.WebClient2.Game.View;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace KFramework.Pikafish.WebClient2
{
    /// <summary>
    /// 象棋游戏宿主：组件式接入 MonoGameExtend —— 挂一个 <see cref="KEngineComponent"/>，
    /// 输入、KTime、场景树就由它每帧驱动；本类只负责初始化与切换主场景。
    /// </summary>
    public sealed class PikafishGame : KFramework.MonoGame.Game
    {
        private static readonly EngineInitSetting InitSetting = new EngineInitSetting
        {
            Backend = GraphicsBackendKind.WebGL20,
            CanvasSelector = "#game",
            // WasmAppHost 的 --apply-cop-headers 只给 HTML 补 COEP，模块 Worker 脚本响应缺少 CORP
            // 会被浏览器拦截（纹理解码 Worker 起不来）；改用主线程 <img> 解码，绕开 Worker 脚本请求。
            JSEngine = new EngineInitSetting.JSEngineSetting
            {
                ImageDecode = EngineInitSetting.JSEngineSetting.ImageDecodeMethod.ImgElement,
            },
        };

        public PikafishGame() : base(InitSetting)
        {
            EngineRuntimeSetting.ClearColor = UiTheme.Bg;
            EngineRuntimeSetting.IsFixedTimeStep = false;
            Components.Add(new KEngineComponent(this));
        }

        protected override async Task LoadContentAsync()
        {
            // 场景内 UI 文本需要默认字体
            KDefaultRes.DefaultSpriteFont = new SpriteFont(22f);

            await KSceneMgr.SetMainSceneAsync(new MainScene());
        }
    }
}
