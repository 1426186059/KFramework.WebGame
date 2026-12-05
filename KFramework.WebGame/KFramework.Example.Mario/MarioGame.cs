namespace KFramework.Example.Mario
{

    /// <summary>
    /// 超级马里奥（移植自 FCGame_MonoGame）的 Web 宿主：组件式接入 MonoGameExtend —— 只挂一个
    /// <see cref="KEngineComponent"/>，输入、KTime、场景树、KTween / KTimer 都交给它驱动，
    /// 本类只负责默认字体与内容加载，真正的游戏逻辑都在 MainScene 里。
    /// </summary>
    public sealed class MarioGame : Game
    {
        private static readonly EngineInitSetting InitSetting = new EngineInitSetting
        {
            Backend = GraphicsBackendKind.WebGL20,
            CanvasSelector = "#game",
        };

        public MarioGame() : base(InitSetting)
        {
            // 原来的 Draw 里额外 Clear(CornflowerBlue)；引擎每帧已按 ClearColor 清屏。
            EngineRuntimeSetting.ClearColor = Color.CornflowerBlue;
            EngineRuntimeSetting.Apply();

            Components.Add(new KEngineComponent(this));
        }

        protected override async Task LoadContentAsync()
        {
            // 节点树 UI 文本需要默认字体（程序化生成，避免依赖 .spritefont 内容文件）
            KDefaultRes.DefaultSpriteFont = new SpriteFont(18f);
            await ContentManager.Default.LoadAsync().ConfigureAwait(false);
            await KSceneMgr.SetMainSceneAsync(new MainScene());
        }
    }

}
