using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// UI 总管理器：只持有 KUIBase 子面板与 UI 资源，负责 KCanvas 初始化、顶层节点顺序与显示调度，
    /// 具体界面逻辑全部在各独立面板中：
    /// <see cref="GamePagePanel"/>（页面主体，挂在 <see cref="PageRoot"/>）、
    /// <see cref="HudPanel"/>、<see cref="StartScreenPanel"/>、<see cref="ResultOverlayPanel"/>、
    /// <see cref="LoadingPanel"/>、<see cref="IntroPanel"/>、<see cref="ToastPanel"/>。
    /// </summary>
    internal sealed class UIManager : KUIBase
    {
        /// <summary>参考分辨率：配合 matchWidthOrHeight = 1（匹配屏幕高度）等比缩放；1080 高可容纳完整页面。</summary>
        public static readonly Vector2 DesignResolution = new Vector2(1920f, 1080f);

        private MatchModel _model;

        // ---- 顶层布局 ----
        private KCanvas _canvas;
        private KWidget _pageRoot;

        // ---- 子面板 ----
        private HudPanel _hud;
        private StartScreenPanel _startScreen;
        private ResultOverlayPanel _resultOverlay;
        private LoadingPanel _loading;
        private IntroPanel _intro;
        private ToastPanel _toast;
        private bool _startScreenVisible = true;

        public Action? NewGameRequested;
        public Action? StartGameRequested;
        public Action? SettingsRequested;
        public Action? DismissResultRequested;

        public bool StartScreenVisible
        {
            get
            {
                return _startScreenVisible;
            }
        }
        public bool ResultVisible
        {
            get
            {
                return _resultOverlay.Visible;
            }
        }
        public bool IntroVisible
        {
            get
            {
                return _intro.Visible;
            }
        }
        public bool IntroBlockingInput
        {
            get
            {
                return _intro.Blocking;
            }
        }
        public bool LoadingVisible
        {
            get
            {
                return _loading.Visible;
            }
        }

        /// <summary>页面主体（背景 / 顶栏 / 棋盘 / 侧栏 / 页脚）的组件根：位于 HUD、弹层之下。</summary>
        public KWidget PageRoot
        {
            get
            {
                return _pageRoot;
            }
        }
        public KCanvas Canvas
        {
            get
            {
                return _canvas;
            }
        }

        public UIManager(MatchModel match)
        {
            _model = match;
            Init();
        }

        protected override void Init()
        {
            if (bInit) return;
            base.Init();
            _canvas = KUIRoot.Instance.GetCanvas(KCanvasLayer.Main);
            _canvas.uiScaleMode = KCanvas.ScaleMode.ScaleWithScreenSize;
            _canvas.screenMatchMode = KCanvas.ScreenMatchMode.MatchWidthOrHeight;
            _canvas.matchWidthOrHeight = 1f;
            _canvas.referenceResolution = DesignResolution;
            _canvas.OnWindowSizeChanged(_canvas, EventArgs.Empty);
            Parent = _canvas;
            Pivot = Vector2.Zero;
            MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f);
            AnchorOffset = AnchorRectOffset.Zero;
            AnchorPosition = Vector2.Zero;

            // 顶层节点顺序：页面主体 → HUD → 开始界面 → Toast → 加载 → 开场演出（终局弹层单独挂 canvas 最上层）。
            _pageRoot = AddGroup(false);
            _hud = new HudPanel(_model, () => SettingsRequested?.Invoke()) { Parent = this };
            _startScreen = new StartScreenPanel(_model, () => StartGameRequested?.Invoke())
            {
                Parent = this,
                Visible = _startScreenVisible,
            };
            _toast = new ToastPanel() { Parent = this };
            _loading = new LoadingPanel(_model) { Parent = this };
            _intro = new IntroPanel(_canvas) { Parent = this };
            _resultOverlay = new ResultOverlayPanel(
                () => NewGameRequested?.Invoke(), () => SettingsRequested?.Invoke())
            {
                Parent = _canvas,
            };
        }

        private KWidget AddGroup(bool active)
        {
            return new KWidget
            {
                Parent = this,
                Pivot = Vector2.Zero,
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                AnchorOffset = AnchorRectOffset.Zero,
                AnchorPosition = Vector2.Zero,
                activeSelf = active,
            };
        }

        // ---------- 供 GamePagePanel / AnalysisPanel 摆放 HUD 按钮 ----------

        public void PlaceUndo(Rectangle r)
        {
            _hud.PlaceUndo(r);
        }
        public void PlaceHint(Rectangle r)
        {
            _hud.PlaceHint(r);
        }
        public void PlaceFlip(Rectangle r)
        {
            _hud.PlaceFlip(r);
        }
        public void PlaceSettings(Rectangle r)
        {
            _hud.PlaceSettings(r);
        }
        public void PlaceAnalysis(Rectangle r)
        {
            _hud.PlaceAnalysis(r);
        }

        // ---------- 顶层显示调度（具体逻辑在各 Panel 内） ----------

        public void ShowStartScreen()
        {
            _startScreenVisible = true;
            _startScreen.Visible = true;
            _pageRoot.activeSelf = false;
        }

        public void HideStartScreen()
        {
            _startScreenVisible = false;
            _startScreen.Visible = false;
            _pageRoot.activeSelf = true;
        }

        public void ShowIntro()
        {
            _intro.ShowIntro();
        }
        public void HideIntro()
        {
            _intro.HideIntro();
        }

        public void ShowResult(GameStatus status, Side player, int rounds, string difficultyLabel)
        {
            _resultOverlay.Show(status, player, rounds, difficultyLabel);
        }

        public void HideResult()
        {
            _resultOverlay.Hide();
        }

        public void Tick(int viewW, int viewH)
        {
            _loading.Tick();
            _startScreen.Tick(viewW, viewH);
            bool hudOn = !_model.Loading && !_intro.Visible && !_resultOverlay.Visible && !_startScreenVisible;
            _hud.Tick(hudOn);
        }

        public override void Dispose()
        {
            _hud.Dispose();
            _toast.Dispose();
            _startScreen.Dispose();
            _loading.Dispose();
            _intro.Dispose();
            _resultOverlay.Dispose();
            _pageRoot.Parent = null;
            base.Dispose();
        }
    }
}
