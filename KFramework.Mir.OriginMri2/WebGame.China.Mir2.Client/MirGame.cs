using Client.MirGraphics;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace WebGame.Mir2.MonoGame.Client
{
    /// <summary>
    /// KFramework.MonoGame 宿主：取代原 WinForms.Forms/CMain 窗体与旧 main.js 的 rAF 循环。
    /// 构造里会把 JSBind_GameHost.Current 指向本实例，并由 KFramework.TSEngine 的 jsengine/main.js
    /// 经 requestAnimationFrame 每帧回调 JSBind_GameHost.Frame → Game.TickFrame。
    /// 本类只管宿主与启动 KMainScene；CMain 的初始化和每帧 Update/Draw 已收敛到 KMainScene 生命周期里。
    /// 采用非固定步长（IsFixedTimeStep=false），保证每帧都渲染（Mir2 自绘，避免跳帧）。
    /// </summary>
    public sealed class MirGame : Game
    {
        private static readonly EngineInitSetting InitSetting = new EngineInitSetting
        {
            Backend = GraphicsBackendKind.WebGL20,
            CanvasSelector = "#game",
            // 全局预乘 alpha：对齐原始传奇白鹭（WebGL 上传时 RGB×alpha，混合用 AlphaBlend/AdditiveFull）。
            // 所有纹理统一预乘，顶点色由 SpriteBatch 自动 premultiplyTint，MirBlend 自动配套混合。
            PremultiplyAlpha = true,
            WebGL = new() { Antialias = false },
            // 引擎全局设置：createImageBitmap 跳过浏览器色彩空间转换（更接近原始传奇 Egret 的解码表现）。
            // 由 Game 构造时自动下发到 TS 全局（早于任何纹理加载），此处不用再手动 Apply。
            JSEngine = new()
            {
                ImageDecode = EngineInitSetting.JSEngineSetting.ImageDecodeMethod.CreateImageBitmap,
                ImageBitmapOptionsFlags =
                    EngineInitSetting.JSEngineSetting.BitmapDecodeFlags.ColorSpaceNone |
                    EngineInitSetting.JSEngineSetting.BitmapDecodeFlags.Premultiply,
            },
        };

        public MirGame() : base(InitSetting)
        {
            // 非固定步长：每帧都渲染（Mir2 自绘，避免跳帧）。
            EngineRuntimeSetting.IsFixedTimeStep = false;
            Components.Add(new KEngineComponent(this));
        }

        protected override void Initialize()
        {
            // 批统一由 Game 持有（SpriteBatch 的构造函数已 internal，外部不能自己 new）；
            // Initialize 时设备已就绪，Game.SpriteBatch 必然可用。
            DXManager.Initialize(GraphicsDevice, Game.SpriteBatch);
            Window.SizeChanged += () => CMain.OnWindowSizeChanged(Window.Width, Window.Height);
        }

        protected override async Task LoadContentAsync()
        {
            // CMain 的初始化与主循环已收敛到 KMainScene（场景加载时自动 InitAsync）。
            await KSceneMgr.SetMainSceneAsync(new KMainScene()).ConfigureAwait(false);
        }
    }
}
