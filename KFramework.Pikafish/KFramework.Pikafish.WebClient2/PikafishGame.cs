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
        };

        public PikafishGame() : base(InitSetting)
        {
            EngineRuntimeSetting.ClearColor = new Color(244, 234, 216);
            EngineRuntimeSetting.IsFixedTimeStep = false;
            Components.Add(new KEngineComponent(this));
        }

        protected override async Task LoadContentAsync()
        {
            KDefaultRes.DefaultSpriteFont = new SpriteFont(22f);
            await KSceneMgr.SetMainSceneAsync(new MainScene());
        }
    }
}
