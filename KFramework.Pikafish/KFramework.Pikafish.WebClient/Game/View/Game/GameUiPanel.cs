using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 组件化界面层：加载、开局演出、提示条与 HUD/侧栏交互控件由 KCanvas / KImage / KLabel / KButton / KProgressBar 构成；
    /// 终局胜利/失败/和棋弹层拆到独立视图 <see cref="ResultOverlayPanel"/>。
    /// </summary>
    internal sealed class GameUiPanel : KUIBase
    {
        public const float IntroSeconds = 1.45f;
        public const float IntroBlockSeconds = 0.85f;
        public const int IntroEngineDelayMs = 1100;

        private enum ButtonKind { Secondary, Primary, Select, Toggle }

        private MatchModel _model;
        private Texture2D _white;
        private Texture2D _disc;
        private Texture2D _glow;
        private IFont _body;
        private IFont _small;
        private IFont _tiny;
        private IFont _heading;

        private IFont _introTitleFont;
        private IFont _introSubFont;
        private IFont _introHintFont;
        private IFont _loadingSealFont;

        private KCanvas _canvas;
        private KWidget _pageRoot;
        private KWidget _hudRoot;
        private KWidget _startRoot;
        private KWidget _toastRoot;
        private KWidget _loadingRoot;
        private KWidget _introRoot;
        private StartScreenPanel _startScreen;
        private ResultOverlayPanel _resultOverlay;
        private bool _startScreenVisible = true;

        internal const int CanvasLayer = 10;
        /// <summary>参考分辨率：配合 matchWidthOrHeight = 1（匹配屏幕高度）等比缩放；1080 高可容纳完整页面。</summary>
        public static readonly Vector2 DesignResolution = new Vector2(1920f, 1080f);

        private Texture2D _ringTex;
        private Texture2D _rayTex;
        private Texture2D _fadeTex;

        private const int IntroRayCount = 8;
        private const int IntroRingCount = 3;
        private const int IntroBackDustCount = 18;
        private const int IntroFrontDustCount = 14;

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private KButton _btnUndo;
        private KButton _btnHint;
        private KButton _btnFlip;
        private KButton _btnSettings;
        private KButton _btnAnalysis;
        private List<KButton> _hudButtons = new List<KButton>();

        private Rectangle _undoRect;
        private Rectangle _hintRect;
        private Rectangle _flipRect;
        private Rectangle _settingsRect;
        private Rectangle _analysisRect;

        private KImage _toastBg;
        private KLabel _toastLabel;
        private KTween.Handle _toastTimer;

        private KImage _loadingDim;
        private KImage _loadingCard;
        private KImage _loadingSealImg;
        private KLabel _loadingSealLabel;
        private KLabel _loadingTitle;
        private KLabel _loadingSubtitle;
        private KLabel _loadingDetail;
        private KLabel _loadingHint;
        private KProgressBar _loadingBar;
        private float _loadingShownProgress;
        private float _loadingProgressTarget;
        private KTween.Handle _loadingProgressTween;

        // ---- 开局演出特效：全部是 KCanvas 下的 KImage 组件节点（遮罩 / 中心辉光 / 旋转光束 / 装饰光带 / 涟漪 / 微尘 / 闪白）----
        private KImage _introDim = null!;
        private KImage _introGlow = null!;
        private KImage[] _introRays = new KImage[IntroRayCount];
        private KImage[] _introLines = new KImage[2];
        private KImage[] _introRings = new KImage[IntroRingCount];
        private KImage[] _introBackDust = new KImage[IntroBackDustCount];
        private KImage _introFlash = null!;
        private KImage[] _introFrontDust = new KImage[IntroFrontDustCount];
        private KLabel _introTitle;
        private KLabel _introSub;
        private KLabel _introHint;
        private bool _introActive;
        private bool _introBlocking;
        private const float IntroInSeconds = 0.30f;
        private const float IntroOutSeconds = 0.40f;
        private const float IntroOutStart = IntroSeconds - IntroOutSeconds;
        private const int IntroDustSamples = 12;

        public Action? NewGameRequested;
        public Action? StartGameRequested;
        public Action? SettingsRequested;
        public Action? DismissResultRequested;

        public bool StartScreenVisible => _startScreenVisible;
        public bool ResultVisible => _resultOverlay.Visible;
        public bool IntroVisible => _introActive;
        public bool IntroBlockingInput => _introBlocking;
        public bool LoadingVisible => _loadingRoot.activeSelf;

        /// <summary>页面主体（背景 / 顶栏 / 棋盘 / 侧栏 / 页脚）的组件根：位于 HUD、弹层之下。</summary>
        public KWidget PageRoot => _pageRoot;
        public KCanvas Canvas => _canvas;

        public GameUiPanel(MatchModel match,
            IFont body, IFont small, IFont tiny, IFont heading)
        {
            _model = match;
            _body = body;
            _small = small;
            _tiny = tiny;
            _heading = heading;
            Init();
        }

        protected override void Init()
        {
            if (bInit) return;
            base.Init();
            _white = UiTheme.WhiteTexture();
            _disc = UiTheme.DiscTexture();
            _glow = UiTheme.GlowTexture();

            _introTitleFont = UiTheme.Font(46f, UiTheme.DisplayFont, bold: true);
            _introSubFont = UiTheme.Font(16f, UiTheme.DisplayFont);
            _introHintFont = UiTheme.Font(12f, UiTheme.BodyFont);
            _loadingSealFont = UiTheme.Font(27f, UiTheme.DisplayFont, bold: true);

            _canvas = KUIRoot.Instance.GetCanvas(CanvasLayer);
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
            _pageRoot = AddGroup(false);
            _hudRoot = AddGroup(false);
            _startRoot = AddGroup(true);
            _toastRoot = AddGroup(false);
            _loadingRoot = AddGroup(false);
            _introRoot = AddGroup(false);

            _ringTex = UiTheme.RingTexture();
            _rayTex = UiTheme.RayTexture();
            _fadeTex = UiTheme.FadeLineTexture();

            _btnUndo = MakeHudButton("悔棋", _small, UiTheme.Muted, () => _model.Undo());
            _btnHint = MakeHudButton("提示", _small, UiTheme.Muted, () => _model.ShowHint());
            _btnFlip = MakeHudButton("翻转", _small, UiTheme.Muted, () => _model.ToggleFlip());
            _btnSettings = MakeHudButton("设置", _small, UiTheme.Text, () => SettingsRequested?.Invoke());
            _btnAnalysis = MakeHudButton("关", _tiny, UiTheme.Muted, () => _model.ToggleAnalysis());

            _startScreen = new StartScreenPanel(_model, () => StartGameRequested?.Invoke())
            {
                Parent = _startRoot,
                Visible = _startScreenVisible,
            };

            _toastBg = AnchorChild(new KImage { Sprite = new KSprite(_white) }, _toastRoot, new Vector2(0.5f, 1f), Vector2.Zero);
            _toastLabel = AnchorChild(new KLabel(string.Empty, UiTheme.Text, _body)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _toastRoot, new Vector2(0.5f, 1f), Vector2.Zero);

            _loadingDim = StretchChild(new KImage { Sprite = new KSprite(_white), Color = new Color(244, 234, 216, 184) }, _loadingRoot);
            _loadingCard = CenterChild(new KImage(), _loadingRoot);
            _loadingSealImg = CenterChild(new KImage(), _loadingRoot);
            _loadingSealLabel = CenterChild(new KLabel("象", new Color(251, 235, 209), _loadingSealFont)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _loadingRoot);
            _loadingTitle = CenterChild(new KLabel("正在加载 Pikafish", UiTheme.Text, _heading)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _loadingRoot);
            _loadingSubtitle = CenterChild(new KLabel(string.Empty, UiTheme.Muted, _small)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _loadingRoot);
            _loadingDetail = CenterChild(new KLabel(string.Empty, UiTheme.Muted, _tiny)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _loadingRoot);
            _loadingHint = CenterChild(new KLabel("首次加载约 48 MB，之后会从缓存读取。", UiTheme.Muted, _tiny)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _loadingRoot);
            _loadingBar = new KProgressBar
            {
                Anchor = Half,
                Pivot = Vector2.Zero,
                Size = new Vector2(300, 6),
                BackgroundColor = new Color(120, 90, 58, 36),
                Color = new Color(120, 90, 58, 36),
                FillColor = UiTheme.Gold,
            };
            _loadingBar.Parent = _loadingRoot;
            _loadingBar.SetTextVisible(false);

            InitIntroBack();
            _introTitle = CenterChild(new KLabel("楚河汉界", new Color(255, 244, 222), _introTitleFont)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _introRoot);
            _introSub = CenterChild(new KLabel("新局开始 · 红方先行", new Color(232, 198, 132), _introSubFont)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _introRoot);
            _introHint = CenterChild(new KLabel("请点击红方棋子开始对局", new Color(206, 188, 158), _introHintFont)
            {
                Alignment = TextAnchor.MiddleCenter,
            }, _introRoot);
            InitIntroFront();

            _resultOverlay = new ResultOverlayPanel(_white, _glow, _ringTex, _rayTex, _fadeTex, _body,
                () => NewGameRequested?.Invoke(), () => SettingsRequested?.Invoke())
            {
                Parent = _canvas,
            };
            EventManager.Subscribe<ToastEvent>(OnToast);
        }

        /// <summary>创建一个特效 KImage 组件节点（Pivot 定旋转/缩放中心，Sprite 取传入纹理，初始隐藏/透明）。</summary>
        private static KImage NewFx(KTransform parent, Texture2D tex, Vector2 pivot, bool active = true)
        {
            return new KImage
            {
                Parent = parent,
                Sprite = new KSprite(tex),
                Pivot = pivot,
                Color = new Color(255, 255, 255, 0),
                activeSelf = active,
            };
        }

        private static KImage NewStretch(KTransform parent, Texture2D tex, Color color)
        {
            KImage img = new KImage
            {
                Sprite = new KSprite(tex),
                Color = color,
                Pivot = Vector2.Zero,
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                AnchorOffset = AnchorRectOffset.Zero,
            };
            img.Parent = parent;
            return img;
        }

        private void InitIntroBack()
        {
            _introDim = NewStretch(_introRoot, _white, new Color(0, 0, 0, 0));
            _introGlow = NewFx(_introRoot, _glow, Half);
            for (int i = 0; i < IntroRayCount; i++)
                _introRays[i] = NewFx(_introRoot, _rayTex, new Vector2(0f, 0.5f));
            for (int i = 0; i < 2; i++)
                _introLines[i] = NewFx(_introRoot, _fadeTex, Half);
            for (int i = 0; i < IntroRingCount; i++)
                _introRings[i] = NewFx(_introRoot, _ringTex, Half, false);
            for (int i = 0; i < IntroBackDustCount; i++)
                _introBackDust[i] = NewFx(_introRoot, _glow, Half);
        }

        private void InitIntroFront()
        {
            _introFlash = NewStretch(_introRoot, _white, new Color(0, 0, 0, 0));
            for (int i = 0; i < IntroFrontDustCount; i++)
                _introFrontDust[i] = NewFx(_introRoot, _glow, Half);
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

        private static T StretchChild<T>(T w, KTransform parent) where T : KWidget
        {
            w.Parent = parent;
            w.Pivot = Vector2.Zero;
            w.MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f);
            w.AnchorOffset = AnchorRectOffset.Zero;
            return w;
        }

        private static T CenterChild<T>(T w, KTransform parent) where T : KWidget
        {
            w.Parent = parent;
            w.Pivot = Half;
            w.Anchor = Half;
            w.AnchorPosition = Vector2.Zero;
            return w;
        }

        private static T AnchorChild<T>(T w, KTransform parent, Vector2 anchor, Vector2 pivot) where T : KWidget
        {
            w.Parent = parent;
            w.Pivot = pivot;
            w.Anchor = anchor;
            w.AnchorPosition = Vector2.Zero;
            return w;
        }

        private KButton MakeHudButton(string text, IFont font, Color textColor, Action onClick)
        {
            KButton b = new KButton
            {
                Parent = _hudRoot,
                Size = new Vector2(64, 32),
                Label = new KLabel(text, textColor, font) { Alignment = TextAnchor.MiddleCenter },
                // HUD 初始隐藏（加载/开始界面/演出/终局期间），由 TickHud 按可见状态逐帧启用，初始先禁用。
                Interactable = false,
            };
            b.PointerClickEvent += (_, _) => onClick();
            _hudButtons.Add(b);
            return b;
        }

        private void ApplyGeometry(KButton b, Rectangle r, ButtonKind kind, int radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            Texture2D tex = kind switch
            {
                ButtonKind.Primary => UiTheme.PrimaryButtonTexture(radius),
                ButtonKind.Toggle => UiTheme.WhiteRoundTexture(r.Width, r.Height, radius),
                _ => UiTheme.RoundTexture(r.Width, r.Height, radius, UiTheme.PanelSolid, UiTheme.Line),
            };
            b.Sprite = new KSprite(tex);
            b.Size = new Vector2(r.Width, r.Height);
            b.LocalPosition = new Vector2(r.X, r.Y);
        }

        private static void SetStates(KButton b, Color normal, Color highlight, Color pressed, Color disabled)
        {
            b.NormalColor = normal;
            b.HighlightedColor = highlight;
            b.PressedColor = pressed;
            b.DisabledColor = disabled;
        }

        // ---------- 供 MainScene 在绘制布局时摆放 HUD 按钮 ----------

        public void PlaceUndo(Rectangle r) { if (_undoRect == r) return; _undoRect = r; ApplyGeometry(_btnUndo, r, ButtonKind.Secondary, 9); }
        public void PlaceHint(Rectangle r) { if (_hintRect == r) return; _hintRect = r; ApplyGeometry(_btnHint, r, ButtonKind.Secondary, 9); }
        public void PlaceFlip(Rectangle r) { if (_flipRect == r) return; _flipRect = r; ApplyGeometry(_btnFlip, r, ButtonKind.Secondary, 9); }
        public void PlaceSettings(Rectangle r) { if (_settingsRect == r) return; _settingsRect = r; ApplyGeometry(_btnSettings, r, ButtonKind.Secondary, 9); }
        public void PlaceAnalysis(Rectangle r) { if (_analysisRect == r) return; _analysisRect = r; ApplyGeometry(_btnAnalysis, r, ButtonKind.Toggle, 11); }

        // ---------- 开始界面 / 开局 / 终局弹层的显示与隐藏 ----------

        public void ShowStartScreen()
        {
            _startScreenVisible = true;
            _startScreen.Visible = true;
            _pageRoot.activeSelf = false;
            _hudRoot.activeSelf = false;
        }

        public void HideStartScreen()
        {
            _startScreenVisible = false;
            _startScreen.Visible = false;
            _pageRoot.activeSelf = true;
        }

        public void ShowIntro()
        {
            // 重新开始前先取消上一轮尚未结束的演出补间与定时器。
            HideIntro();
            _introActive = true;
            _introBlocking = true;
            _introRoot.activeSelf = true;

            Vector2 canvasSize = _canvas.Size;
            int viewW = Math.Max(1, (int)MathF.Round(canvasSize.X));
            int viewH = Math.Max(1, (int)MathF.Round(canvasSize.Y));
            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            float minDim = MathF.Min(viewW, viewH);

            // ---- 文字：标题 / 副标题 / 提示（KTweenEx 位移、缩放 + KTween 颜色补间）----
            Color titleColor = new Color(255, 244, 222);
            Color subColor = new Color(232, 198, 132);
            Color hintColor = new Color(206, 188, 158);

            _introTitle.Size = new Vector2(viewW, 72);
            _introTitle.AnchorPosition = new Vector2(0f, -18f);
            Vector2 titleTarget = _introTitle.LocalPosition;
            _introTitle.LocalPosition = titleTarget + new Vector2(0f, 24f);
            _introTitle.LocalScale = new Vector2(0.88f, 0.88f);
            _introTitle.Color = WithAlpha(titleColor, 0f);
            KTweenEx.moveLocal(_introTitle, titleTarget, IntroInSeconds).SetEase(KTweenType.easeOutCubic);
            KTweenEx.scale(_introTitle, Vector2.One, IntroInSeconds).SetEase(KTweenType.easeOutCubic);
            TweenLabelColor(_introTitle, WithAlpha(titleColor, 0f), WithAlpha(titleColor, 1f), IntroInSeconds);
            KTween.delayedCall(_introTitle, IntroOutStart,
                () => TweenLabelColor(_introTitle, WithAlpha(titleColor, 1f), WithAlpha(titleColor, 0f), IntroOutSeconds));

            _introSub.Size = new Vector2(viewW, 26);
            _introSub.AnchorPosition = new Vector2(0f, 47f);
            Vector2 subTarget = _introSub.LocalPosition;
            _introSub.LocalPosition = subTarget + new Vector2(0f, 10f);
            _introSub.Color = WithAlpha(subColor, 0f);
            KTweenEx.moveLocal(_introSub, subTarget, 0.32f).SetDelay(0.12f).SetEase(KTweenType.easeOutCubic);
            TweenLabelColor(_introSub, WithAlpha(subColor, 0f), WithAlpha(subColor, 1f), 0.32f, 0.12f);
            KTween.delayedCall(_introSub, IntroOutStart,
                () => TweenLabelColor(_introSub, WithAlpha(subColor, 1f), WithAlpha(subColor, 0f), IntroOutSeconds));

            _introHint.Size = new Vector2(viewW, 20);
            _introHint.AnchorPosition = new Vector2(0f, 78f);
            _introHint.Color = WithAlpha(hintColor, 0f);
            TweenLabelColor(_introHint, WithAlpha(hintColor, 0f), WithAlpha(hintColor, 0.9f), 0.32f, 0.24f);
            KTween.delayedCall(_introHint, IntroOutStart,
                () => TweenLabelColor(_introHint, WithAlpha(hintColor, 0.9f), WithAlpha(hintColor, 0f), IntroOutSeconds));

            // ---- 遮罩与开场闪白 ----
            Color dimTint = new Color(22, 14, 9);
            _introDim.activeSelf = true;
            _introDim.Color = WithAlpha(dimTint, 0f);
            KTweenEx.color(_introDim, WithAlpha(dimTint, 0.66f), IntroInSeconds);
            KTween.delayedCall(_introDim, IntroOutStart,
                () => KTweenEx.color(_introDim, WithAlpha(dimTint, 0f), IntroOutSeconds));

            Color flashTint = new Color(255, 246, 224);
            _introFlash.activeSelf = true;
            _introFlash.Color = WithAlpha(flashTint, 0.30f);
            KTweenEx.color(_introFlash, WithAlpha(flashTint, 0f), 0.24f).SetEase(KTweenType.easeOutQuad);

            // ---- 中心辉光：缩放呼吸 + 淡入淡出 ----
            Color glowColor = new Color(255, 196, 110);
            float glowSize = minDim * 1.32f;
            PlaceCenterStatic(_introGlow, _glow, new Vector2(cx, cy - 12f), glowSize, glowSize, 0f);
            _introGlow.LocalScale = new Vector2(0.98f, 0.98f);
            _introGlow.Color = WithAlpha(glowColor, 0f);
            KTweenEx.color(_introGlow, WithAlpha(glowColor, 0.31f), IntroInSeconds);
            KTweenEx.scale(_introGlow, new Vector2(1.02f, 1.02f), 1.3f)
                .SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
            KTween.delayedCall(_introGlow, IntroOutStart,
                () => KTweenEx.color(_introGlow, WithAlpha(glowColor, 0f), IntroOutSeconds));

            // ---- 旋转光束：缓慢自转 + 由小展开 + 淡入淡出 ----
            Color rayColor = new Color(255, 214, 150);
            for (int i = 0; i < IntroRayCount; i++)
            {
                float dirSign = (i % 2 == 0) ? 1f : -1f;
                float len = minDim * (1.02f + 0.10f * (i % 3));
                float width = 96f + 26f * (i % 4);
                float baseRot = i * (MathF.PI * 2f / IntroRayCount);
                KImage ray = _introRays[i];
                PlaceCenterStatic(ray, _rayTex, new Vector2(cx, cy - 6f), len, width, baseRot);
                ray.LocalScale = new Vector2(0.82f, 0.82f);
                ray.Color = WithAlpha(rayColor, 0f);
                KTweenEx.scale(ray, Vector2.One, IntroInSeconds);
                KTweenEx.color(ray, WithAlpha(rayColor, 0.13f * 0.86f), IntroInSeconds);
                KTweenEx.rotateAroundLocal(ray, dirSign * 0.16f * IntroSeconds, IntroSeconds);
                KTween.delayedCall(ray, IntroOutStart,
                    () => KTweenEx.color(ray, WithAlpha(rayColor, 0f), IntroOutSeconds));
            }

            // ---- 两侧装饰光带：横向生长 + 外扩 ----
            Color lineColor = new Color(214, 164, 93);
            for (int i = 0; i < 2; i++)
            {
                float dirSign = i == 0 ? -1f : 1f;
                KImage line = _introLines[i];
                line.Sprite = new KSprite(_fadeTex);
                line.Size = new Vector2(300f, 3f);
                line.LocalRotation = 0f;
                line.LocalPosition = new Vector2(cx + dirSign * 190f, cy + 24f);
                line.LocalScale = new Vector2(0.0001f, 1f);
                line.Color = WithAlpha(lineColor, 0f);
                line.activeSelf = true;
                KTweenEx.moveLocal(line, new Vector2(cx + dirSign * 354f, cy + 24f), 0.42f);
                KTweenEx.scale(line, Vector2.One, 0.42f);
                KTweenEx.color(line, WithAlpha(lineColor, 0.85f), 0.42f);
                KTween.delayedCall(line, IntroOutStart,
                    () => KTweenEx.color(line, WithAlpha(lineColor, 0f), IntroOutSeconds));
            }

            // ---- 扩散圆环：错峰启动，放大并渐隐 ----
            Color ringColor = new Color(255, 214, 150);
            float finalRadius = minDim * 0.88f;
            float finalHalf = finalRadius / 0.93f;
            float ringStartScale = 0.10f / 0.88f;
            for (int i = 0; i < IntroRingCount; i++)
            {
                KImage ring = _introRings[i];
                KTween.Cancel(ring);
                ring.activeSelf = false;
                ring.Sprite = new KSprite(_ringTex);
                ring.Size = new Vector2(finalHalf * 2f, finalHalf * 2f);
                ring.LocalPosition = new Vector2(cx, cy - 12f);
                ring.LocalRotation = i * 0.7f;
                ring.LocalScale = new Vector2(ringStartScale, ringStartScale);
                ring.Color = WithAlpha(ringColor, 0.55f);
                float delay = i * 0.24f;
                if (delay > 0f)
                    KTween.delayedCall(ring, delay, () => StartIntroRing(ring, ringStartScale, ringColor, 1.05f));
                else
                    StartIntroRing(ring, ringStartScale, ringColor, 1.05f);
            }

            // ---- 背景微尘：按采样路径上浮 + 闪烁缩放 + 淡入淡出 ----
            for (int i = 0; i < IntroBackDustCount; i++)
            {
                float seedX = Frac(i * 0.317f + 0.13f);
                float seedY = Frac(i * 0.713f + 0.31f);
                float seedS = Frac(i * 0.531f + 0.47f);
                float size = 9f + seedX * 16f;
                Color baseCol = (i % 3 == 0) ? new Color(255, 226, 166)
                    : (i % 3 == 1) ? new Color(232, 196, 126) : new Color(214, 164, 93);
                float twinkle = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(i * 1.13f), 2f);
                float alphaPeak = (0.40f + 0.60f * twinkle) * 0.85f;
                KImage dust = _introBackDust[i];
                dust.Sprite = new KSprite(_glow);
                dust.Size = new Vector2(size, size);
                dust.LocalRotation = 0f;
                dust.Color = WithAlpha(baseCol, 0f);
                dust.activeSelf = true;

                Vector2[] path = new Vector2[IntroDustSamples + 1];
                for (int j = 0; j <= IntroDustSamples; j++)
                {
                    float age = IntroSeconds * j / IntroDustSamples;
                    float x = cx + (seedX - 0.5f) * viewW * 0.92f + MathF.Sin(age * 0.85f + i * 1.3f) * 22f;
                    float y = cy + (seedY - 0.5f) * viewH * 0.86f - age * (26f + seedS * 46f);
                    path[j] = new Vector2(x, y);
                }
                dust.LocalPosition = path[0];
                dust.LocalScale = new Vector2(0.82f, 0.82f);
                KTweenEx.moveLocal(dust, path, IntroSeconds);
                KTweenEx.color(dust, WithAlpha(baseCol, alphaPeak), IntroInSeconds);
                KTweenEx.scale(dust, Vector2.One, MathF.PI / (1.1f + seedS * 1.1f))
                    .SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
                KTween.delayedCall(dust, IntroOutStart,
                    () => KTweenEx.color(dust, WithAlpha(baseCol, 0f), IntroOutSeconds));
            }

            // ---- 前景微尘：沿环形外扩路径散开 + 闪烁缩放 + 淡入淡出 ----
            for (int i = 0; i < IntroFrontDustCount; i++)
            {
                float size = 7f + (i % 3) * 5f;
                Color baseCol = (i % 4 == 0) ? new Color(255, 250, 236)
                    : (i % 4 == 1) ? new Color(255, 224, 168)
                    : (i % 4 == 2) ? new Color(240, 198, 120) : new Color(255, 210, 150);
                float twinkle = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(i * 1.9f), 2f);
                float alphaPeak = (0.45f + 0.55f * twinkle) * 0.9f;
                KImage dust = _introFrontDust[i];
                dust.Sprite = new KSprite(_glow);
                dust.Size = new Vector2(size, size);
                dust.LocalRotation = 0f;
                dust.Color = WithAlpha(baseCol, 0f);
                dust.activeSelf = true;

                Vector2[] path = new Vector2[IntroDustSamples + 1];
                for (int j = 0; j <= IntroDustSamples; j++)
                {
                    float age = IntroSeconds * j / IntroDustSamples;
                    float ang = i * (MathF.PI * 2f / IntroFrontDustCount) + age * 0.5f;
                    float r = 70f + (i % 4) * 36f + age * 150f * (0.55f + 0.15f * (i % 3));
                    float x = cx + MathF.Cos(ang) * r * 1.9f;
                    float y = cy - 14f + MathF.Sin(ang) * r * 0.95f;
                    path[j] = new Vector2(x, y);
                }
                dust.LocalPosition = path[0];
                dust.LocalScale = new Vector2(0.85f, 0.85f);
                KTweenEx.moveLocal(dust, path, IntroSeconds);
                KTweenEx.color(dust, WithAlpha(baseCol, alphaPeak), IntroInSeconds);
                KTweenEx.scale(dust, Vector2.One, MathF.PI / (1.5f + (i % 3) * 0.5f))
                    .SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
                KTween.delayedCall(dust, IntroOutStart,
                    () => KTweenEx.color(dust, WithAlpha(baseCol, 0f), IntroOutSeconds));
            }

            // 入场输入保护 & 整段演出结束隐藏（KTween 计时器）。
            KTween.delayedCall(_introRoot, IntroBlockSeconds, () => _introBlocking = false);
            KTween.delayedCall(_introRoot, IntroSeconds, HideIntro);
        }

        /// <summary>启动单圈扩散圆环：KTweenEx 放大、旋转，颜色按 easeOutQuad 渐隐。</summary>
        private static void StartIntroRing(KImage ring, float startScale, Color color, float duration)
        {
            ring.LocalScale = new Vector2(startScale, startScale);
            ring.Color = WithAlpha(color, 0.55f);
            ring.activeSelf = true;
            KTweenEx.scale(ring, Vector2.One, duration);
            KTweenEx.color(ring, WithAlpha(color, 0f), duration)
                .SetEase(KTweenType.easeOutQuad)
                .SetOnCompleteFunc(() => ring.activeSelf = false);
            KTweenEx.rotateAroundLocal(ring, 0.55f * duration, duration);
        }

        public void HideIntro()
        {
            _introActive = false;
            _introBlocking = false;
            _introRoot.activeSelf = false;
            CancelIntroTweens();
        }

        /// <summary>取消全部开局演出补间与定时器（绑定到各节点，逐个 Cancel）。</summary>
        private void CancelIntroTweens()
        {
            KTween.Cancel(_introRoot);
            KTween.Cancel(_introDim);
            KTween.Cancel(_introGlow);
            KTween.Cancel(_introFlash);
            KTween.Cancel(_introTitle);
            KTween.Cancel(_introSub);
            KTween.Cancel(_introHint);
            for (int i = 0; i < IntroRayCount; i++) KTween.Cancel(_introRays[i]);
            for (int i = 0; i < 2; i++) KTween.Cancel(_introLines[i]);
            for (int i = 0; i < IntroRingCount; i++) KTween.Cancel(_introRings[i]);
            for (int i = 0; i < IntroBackDustCount; i++) KTween.Cancel(_introBackDust[i]);
            for (int i = 0; i < IntroFrontDustCount; i++) KTween.Cancel(_introFrontDust[i]);
        }

        /// <summary>给 KLabel 做颜色补间（KTweenEx 的 color 只接受 KImage，KLabel 用 KTween.AddTween 驱动 Color）。</summary>
        private static KTween.TweenItem TweenLabelColor(KLabel label, Color from, Color to, float duration, float delay = 0f)
        {
            label.Color = from;
            KTween.TweenItem item = KTween.AddTween(label, duration, f => label.Color = Color.LerpPrecise(from, to, f));
            if (delay > 0f) item.SetDelay(delay);
            return item;
        }

        /// <summary>设置静态位置/尺寸/旋转（不修改 Color 与 LocalScale，用于随后由 KTweenEx 补间）。</summary>
        private static void PlaceCenterStatic(KImage img, Texture2D tex, Vector2 center, float w, float h,
            float rotation)
        {
            img.Sprite = new KSprite(tex);
            img.Size = new Vector2(w, h);
            img.LocalPosition = center;
            img.LocalRotation = rotation;
            img.activeSelf = true;
        }

        private static float Frac(float v) => v - MathF.Floor(v);

        private static Color WithAlpha(Color c, float a)
            => new Color(c.R, c.G, c.B, (byte)MathF.Round(Math.Clamp(a, 0f, 1f) * 255f));

        public void ShowResult(GameStatus status, Side player, int rounds, string difficultyLabel)
            => _resultOverlay.Show(status, player, rounds, difficultyLabel);

        public void HideResult() => _resultOverlay.Hide();

        public override void Dispose()
        {
            EventManager.Unsubscribe<ToastEvent>(OnToast);
            _toastTimer.Cancel();
            _loadingProgressTween.Cancel();
            CancelIntroTweens();
            KTween.Cancel(_toastRoot);
            KTween.Cancel(_toastBg);
            KTween.Cancel(_toastLabel);
            foreach (KButton b in _hudButtons) b.Unregister();
            _startScreen.Dispose();
            _resultOverlay.Dispose();
            foreach (KWidget root in new[] { _pageRoot, _hudRoot, _startRoot, _toastRoot, _loadingRoot, _introRoot })
            {
                if (root != null) root.Parent = null;
            }
            base.Dispose();
        }

        private static void PlaceCentered(KWidget w, Vector2 size, Vector2 offset)
        {
            w.Size = size;
            w.AnchorPosition = offset;
        }

        public void Tick(int viewW, int viewH)
        {
            TickLoading(viewW, viewH);
            _startScreen.Tick(viewW, viewH);
            TickHud();
        }

        private void TickLoading(int viewW, int viewH)
        {
            bool loading = _model.Loading;
            _loadingRoot.activeSelf = loading;
            if (!loading)
            {
                if (_loadingProgressTween.IsValid()) _loadingProgressTween.Cancel();
                _loadingShownProgress = 0f;
                _loadingProgressTarget = 0f;
                return;
            }

            const int cardW = 360;
            const int cardH = 260;
            float halfH = cardH * 0.5f;

            UiTheme.AnchorPanel(_loadingCard, Vector2.Zero, cardW, cardH, 20);
            UiTheme.AnchorSeal(_loadingSealImg, new Vector2(0f, -halfH + 24f + 29f), 58, 58, 15, Color.White);
            PlaceCentered(_loadingSealLabel, new Vector2(58, 58), new Vector2(0f, -halfH + 24f + 29f));
            PlaceCentered(_loadingTitle, new Vector2(cardW, 24), new Vector2(0f, -halfH + 98f + 12f));
            _loadingSubtitle.Text = _model.LoadingText;
            PlaceCentered(_loadingSubtitle, new Vector2(cardW, 22), new Vector2(0f, -halfH + 126f + 11f));
            _loadingBar.Size = new Vector2(300, 6);
            _loadingBar.AnchorPosition = new Vector2(-150f, -halfH + 158f);
            _loadingDetail.Text = _model.LoadingDetail;
            PlaceCentered(_loadingDetail, new Vector2(cardW, 18), new Vector2(0f, -halfH + 174f + 9f));
            PlaceCentered(_loadingHint, new Vector2(cardW, 18), new Vector2(0f, -halfH + 200f + 9f));

            float target = Math.Clamp(_model.LoadProgress, 0f, 1f);
            if (MathF.Abs(target - _loadingProgressTarget) > 0.001f)
            {
                _loadingProgressTarget = target;
                _loadingProgressTween.Cancel();
                float from = _loadingShownProgress;
                _loadingProgressTween = KTween.AddTween(_loadingBar, 0.22f,
                        f => _loadingShownProgress = from + (target - from) * f)
                    .SetEase(KTweenType.easeOutQuad).GetHandle();
            }
            _loadingBar.Progress = _loadingShownProgress;
        }

        private void OnToast(in ToastEvent evt)
        {
            _toastTimer.Cancel();
            _toastTimer = default;
            KTween.Cancel(_toastRoot);
            KTween.Cancel(_toastBg);
            KTween.Cancel(_toastLabel);

            string message = evt.Message ?? string.Empty;
            if (string.IsNullOrEmpty(message))
            {
                _toastRoot.activeSelf = false;
                return;
            }

            Vector2 textSize = _body.MeasureString(message);
            int w = (int)MathF.Ceiling(textSize.X) + 32;
            int h = 40;
            const float TopY = -70f;
            const float SlideOffset = 14f;
            const float SlideSeconds = 0.18f;
            const float HoldSeconds = 2.3f;
            const float FadeSeconds = 0.3f;

            Texture2D bgTex = UiTheme.RoundTexture(w, h, 10, UiTheme.PanelSolid, UiTheme.Line);
            if (!ReferenceEquals(_toastBg.Sprite.Texture, bgTex)) _toastBg.Sprite = new KSprite(bgTex);
            _toastBg.Size = new Vector2(w, h);
            _toastLabel.Text = message;
            _toastLabel.Size = new Vector2(w, h);

            // 终态锚点 → 换算成本地坐标；起点向下偏移 14px。
            Vector2 finalAnchor = new Vector2(-w * 0.5f, TopY);
            _toastBg.AnchorPosition = finalAnchor;
            Vector2 bgTarget = _toastBg.LocalPosition;
            _toastBg.LocalPosition = bgTarget + new Vector2(0f, SlideOffset);
            _toastBg.Color = new Color(255, 255, 255, 0);

            _toastLabel.AnchorPosition = finalAnchor;
            Vector2 labelTarget = _toastLabel.LocalPosition;
            _toastLabel.LocalPosition = labelTarget + new Vector2(0f, SlideOffset);
            _toastLabel.Color = WithAlpha(UiTheme.Text, 0f);

            _toastRoot.activeSelf = true;
            KTweenEx.moveLocal(_toastBg, bgTarget, SlideSeconds).SetEase(KTweenType.easeOutQuad);
            KTweenEx.moveLocal(_toastLabel, labelTarget, SlideSeconds).SetEase(KTweenType.easeOutQuad);
            KTweenEx.color(_toastBg, new Color(255, 255, 255, 255), SlideSeconds).SetEase(KTweenType.easeOutQuad);
            TweenLabelColor(_toastLabel, WithAlpha(UiTheme.Text, 0f), WithAlpha(UiTheme.Text, 1f), SlideSeconds);

            _toastTimer = KTween.delayedCall(_toastRoot, SlideSeconds + HoldSeconds, () =>
            {
                _toastTimer = default;
                KTweenEx.color(_toastBg, new Color(255, 255, 255, 0), FadeSeconds);
                TweenLabelColor(_toastLabel, WithAlpha(UiTheme.Text, 1f), WithAlpha(UiTheme.Text, 0f), FadeSeconds)
                    .SetOnCompleteFunc(() =>
                    {
                        _toastRoot.activeSelf = false;
                        _toastLabel.Text = string.Empty;
                    });
            }).GetHandle();
        }

        private void TickHud()
        {
            GameStatus status = _model.Game.Status();
            bool loading = _model.Loading;
            bool hudOn = !loading && !_introActive && !_resultOverlay.Visible && !_startScreenVisible;
            _hudRoot.activeSelf = hudOn;

            Color toolNormal = new Color(242, 232, 216);
            Color toolHi = new Color(255, 250, 240);
            Color toolPressed = new Color(205, 190, 170);
            Color toolDisabled = new Color(226, 218, 206, 110);

            SetStates(_btnUndo, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnHint, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnFlip, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnSettings, toolNormal, toolHi, toolPressed, toolDisabled);
            _btnUndo.Label.Color = UiTheme.Muted;
            _btnHint.Label.Color = UiTheme.Muted;
            _btnFlip.Label.Color = UiTheme.Muted;
            _btnSettings.Label.Color = UiTheme.Text;

            bool analysisOn = _model.AnalysisOn;
            Color analysisNormal = analysisOn ? UiTheme.Green : new Color(120, 90, 58, 51);
            Color analysisHi = analysisOn ? new Color(72, 138, 106) : new Color(120, 90, 58, 96);
            Color analysisPressed = analysisOn ? new Color(40, 92, 68) : new Color(120, 90, 58, 130);
            SetStates(_btnAnalysis, analysisNormal, analysisHi, analysisPressed, new Color(170, 160, 148, 90));
            _btnAnalysis.Label.Text = analysisOn ? "开" : "关";
            _btnAnalysis.Label.Color = analysisOn ? new Color(255, 250, 240) : UiTheme.Muted;

            _btnUndo.Interactable = hudOn && !_model.Thinking && _model.Game.History.Count > 0;
            _btnHint.Interactable = hudOn && _model.EngineReady && !_model.Thinking && !status.Over;
            _btnFlip.Interactable = hudOn;
            _btnSettings.Interactable = hudOn;
            _btnAnalysis.Interactable = hudOn && _model.EngineReady;
        }
    }
}
