using KFramework.Pikafish.WebClient2.Game.Model;
using KFramework.Pikafish.WebClient2.Game.Model.Events;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2.Game.View
{
    /// <summary>
    /// 组件化界面层：加载、开局演出、提示条与 HUD/侧栏交互控件由 KCanvas / KImage / KLabel / KButton / KProgressBar 构成；
    /// 终局胜利/失败/和棋弹层拆到独立视图 <see cref="ResultOverlayLayer"/>。
    /// </summary>
    internal sealed class GameUiLayer : IDisposable
    {
        public const float IntroSeconds = 1.45f;
        public const float IntroBlockSeconds = 0.85f;
        public const int IntroEngineDelayMs = 1100;

        private enum ButtonKind { Secondary, Primary, Select, Toggle }

        private readonly MatchModel _model;
        private readonly Texture2D _white;
        private readonly Texture2D _disc;
        private readonly Texture2D _glow;
        private readonly IFont _body;
        private readonly IFont _small;
        private readonly IFont _tiny;
        private readonly IFont _heading;

        private readonly IFont _introTitleFont;
        private readonly IFont _introSubFont;
        private readonly IFont _introHintFont;
        private readonly IFont _loadingSealFont;

        private readonly KCanvas _canvas;
        private readonly KWidget _pageRoot;
        private readonly KWidget _hudRoot;
        private readonly KWidget _toastRoot;
        private readonly KWidget _loadingRoot;
        private readonly KWidget _introRoot;
        private readonly ResultOverlayLayer _resultOverlay;

        private const int CanvasLayer = 10;
        /// <summary>参考分辨率：配合 matchWidthOrHeight = 1（匹配屏幕高度）等比缩放；1080 高可容纳完整页面。</summary>
        public static readonly Vector2 DesignResolution = new Vector2(1920f, 1080f);

        private readonly Texture2D _ringTex;
        private readonly Texture2D _rayTex;
        private readonly Texture2D _fadeTex;

        private const int IntroRayCount = 8;
        private const int IntroRingCount = 3;
        private const int IntroBackDustCount = 18;
        private const int IntroFrontDustCount = 14;

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        private readonly KButton _btnUndo;
        private readonly KButton _btnHint;
        private readonly KButton _btnFlip;
        private readonly KButton _btnNewGame;
        private readonly KButton _btnDifficulty;
        private readonly KButton _btnVariant;
        private readonly KButton _btnBuild;
        private readonly KButton _btnRed;
        private readonly KButton _btnBlack;
        private readonly KButton _btnAnalysis;
        private readonly List<KButton> _hudButtons = new List<KButton>();

        private Rectangle _undoRect;
        private Rectangle _hintRect;
        private Rectangle _flipRect;
        private Rectangle _newGameRect;
        private Rectangle _difficultyRect;
        private Rectangle _variantRect;
        private Rectangle _buildRect;
        private Rectangle _redRect;
        private Rectangle _blackRect;
        private Rectangle _analysisRect;

        private readonly KImage _toastBg;
        private readonly KLabel _toastLabel;
        private string _toastText = string.Empty;
        private float _toastShownAt = -10f;
        private string _toastMessage = string.Empty;
        private long _toastExpireMs;

        private readonly KImage _loadingDim;
        private readonly KImage _loadingCard;
        private readonly KImage _loadingSealImg;
        private readonly KLabel _loadingSealLabel;
        private readonly KLabel _loadingTitle;
        private readonly KLabel _loadingSubtitle;
        private readonly KLabel _loadingDetail;
        private readonly KLabel _loadingHint;
        private readonly KProgressBar _loadingBar;
        private float _loadingShownProgress;

        // ---- 开局演出特效：全部是 KCanvas 下的 KImage 组件节点（遮罩 / 中心辉光 / 旋转光束 / 装饰光带 / 涟漪 / 微尘 / 闪白）----
        private KImage _introDim = null!;
        private KImage _introGlow = null!;
        private readonly KImage[] _introRays = new KImage[IntroRayCount];
        private readonly KImage[] _introLines = new KImage[2];
        private readonly KImage[] _introRings = new KImage[IntroRingCount];
        private readonly KImage[] _introBackDust = new KImage[IntroBackDustCount];
        private KImage _introFlash = null!;
        private readonly KImage[] _introFrontDust = new KImage[IntroFrontDustCount];
        private readonly KLabel _introTitle;
        private readonly KLabel _introSub;
        private readonly KLabel _introHint;
        private bool _introActive;
        private float _introStart = -10f;

        private float _now;
        private int _viewW;
        private int _viewH;

        public Action? NewGameRequested;
        public Action<Side>? SideSelected;
        public Action? DismissResultRequested;

        public bool ResultVisible => _resultOverlay.Visible;
        public bool IntroVisible => _introActive;
        public bool IntroBlockingInput => _introActive && (_now - _introStart) < IntroBlockSeconds;
        public bool LoadingVisible => _loadingRoot.activeSelf;

        /// <summary>页面主体（背景 / 顶栏 / 棋盘 / 侧栏 / 页脚）的组件根：位于 HUD、弹层之下。</summary>
        public KWidget PageRoot => _pageRoot;
        public KCanvas Canvas => _canvas;

        public GameUiLayer(MatchModel match,
            IFont body, IFont small, IFont tiny, IFont heading)
        {
            _model = match;
            _white = UiTheme.WhiteTexture();
            _disc = UiTheme.DiscTexture();
            _glow = UiTheme.GlowTexture();
            _body = body;
            _small = small;
            _tiny = tiny;
            _heading = heading;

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
            _pageRoot = AddGroup(true);
            _hudRoot = AddGroup(true);
            _toastRoot = AddGroup(false);
            _loadingRoot = AddGroup(false);
            _introRoot = AddGroup(false);

            _ringTex = UiTheme.RingTexture();
            _rayTex = UiTheme.RayTexture();
            _fadeTex = UiTheme.FadeLineTexture();

            _btnUndo = MakeHudButton("悔棋", _small, UiTheme.Muted, () => _model.Undo());
            _btnHint = MakeHudButton("提示", _small, UiTheme.Muted, () => _model.ShowHint());
            _btnFlip = MakeHudButton("翻转", _small, UiTheme.Muted, () => _model.ToggleFlip());
            _btnNewGame = MakeHudButton("新开一局", _body, new Color(255, 242, 220), () => NewGameRequested?.Invoke());
            _btnDifficulty = MakeHudButton(string.Empty, _body, UiTheme.Text, () => _model.CycleDifficulty());
            _btnVariant = MakeHudButton(string.Empty, _body, UiTheme.Text, () => _model.CycleVariant());
            _btnBuild = MakeHudButton(string.Empty, _body, UiTheme.Text, () => _model.CycleBuild());
            _btnRed = MakeHudButton("红方", _small, UiTheme.Text, () => SideSelected?.Invoke(Side.Red));
            _btnBlack = MakeHudButton("黑方", _small, UiTheme.Muted, () => SideSelected?.Invoke(Side.Black));
            _btnAnalysis = MakeHudButton("开", _tiny, new Color(255, 250, 240), () => _model.ToggleAnalysis());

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

            BuildIntroBack();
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
            BuildIntroFront();

            _resultOverlay = new ResultOverlayLayer(_canvas, _white, _glow, _ringTex, _rayTex, _fadeTex, _body,
                () => NewGameRequested?.Invoke(), () => DismissResultRequested?.Invoke());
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
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                Pivot = Vector2.Zero,
                AnchorOffset = AnchorRectOffset.Zero,
            };
            img.Parent = parent;
            return img;
        }

        private void BuildIntroBack()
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

        private void BuildIntroFront()
        {
            _introFlash = NewStretch(_introRoot, _white, new Color(0, 0, 0, 0));
            for (int i = 0; i < IntroFrontDustCount; i++)
                _introFrontDust[i] = NewFx(_introRoot, _glow, Half);
        }

        private KWidget AddGroup(bool active)
        {
            return new KWidget
            {
                Parent = _canvas,
                AnchorPosition = Vector2.Zero,
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                Pivot = Vector2.Zero,
                AnchorOffset = AnchorRectOffset.Zero,
                activeSelf = active,
            };
        }

        private static T StretchChild<T>(T w, KTransform parent) where T : KWidget
        {
            w.Parent = parent;
            w.MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f);
            w.Pivot = Vector2.Zero;
            w.AnchorOffset = AnchorRectOffset.Zero;
            return w;
        }

        private static T CenterChild<T>(T w, KTransform parent) where T : KWidget
        {
            w.Parent = parent;
            w.Anchor = Half;
            w.Pivot = Half;
            w.AnchorPosition = Vector2.Zero;
            return w;
        }

        private static T AnchorChild<T>(T w, KTransform parent, Vector2 anchor, Vector2 pivot) where T : KWidget
        {
            w.Parent = parent;
            w.Anchor = anchor;
            w.Pivot = pivot;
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
        public void PlaceNewGame(Rectangle r) { if (_newGameRect == r) return; _newGameRect = r; ApplyGeometry(_btnNewGame, r, ButtonKind.Primary, 11); }
        public void PlaceDifficulty(Rectangle r) { if (_difficultyRect == r) return; _difficultyRect = r; ApplyGeometry(_btnDifficulty, r, ButtonKind.Select, 10); }
        public void PlaceVariant(Rectangle r) { if (_variantRect == r) return; _variantRect = r; ApplyGeometry(_btnVariant, r, ButtonKind.Select, 10); }
        public void PlaceBuild(Rectangle r) { if (_buildRect == r) return; _buildRect = r; ApplyGeometry(_btnBuild, r, ButtonKind.Select, 10); }
        public void PlaceAnalysis(Rectangle r) { if (_analysisRect == r) return; _analysisRect = r; ApplyGeometry(_btnAnalysis, r, ButtonKind.Toggle, 11); }
        public void PlaceSideButtons(Rectangle red, Rectangle black)
        {
            if (_redRect == red && _blackRect == black) return;
            _redRect = red;
            _blackRect = black;
            ApplyGeometry(_btnRed, red, ButtonKind.Toggle, 7);
            ApplyGeometry(_btnBlack, black, ButtonKind.Toggle, 7);
        }

        // ---------- 开局 / 终局弹层的显示与隐藏 ----------

        public void ShowIntro(float now)
        {
            _introActive = true;
            _introStart = now;
            _introRoot.activeSelf = true;
        }

        public void HideIntro()
        {
            _introActive = false;
            _introRoot.activeSelf = false;
        }

        public void ShowResult(GameStatus status, Side player, int rounds, string difficultyLabel, float now)
            => _resultOverlay.Show(status, player, rounds, difficultyLabel, now);

        public void HideResult() => _resultOverlay.Hide();

        public void Dispose()
        {
            EventManager.Unsubscribe<ToastEvent>(OnToast);
            foreach (KButton b in _hudButtons) b.Unregister();
            _resultOverlay.Dispose();
            foreach (KWidget root in new[] { _pageRoot, _hudRoot, _toastRoot, _loadingRoot, _introRoot })
            {
                if (root != null) root.Parent = null;
            }
        }

        private static void PlaceCentered(KWidget w, Vector2 size, Vector2 offset)
        {
            w.Size = size;
            w.AnchorPosition = offset;
        }

        public void Tick(float now, int viewW, int viewH)
        {
            _now = now;
            _viewW = viewW;
            _viewH = viewH;
            TickLoading(viewW, viewH);
            TickToast(now, viewW, viewH);
            TickIntro(now, viewW, viewH);
            _resultOverlay.Tick(now, viewW, viewH);
            TickHud();
        }

        private void TickLoading(int viewW, int viewH)
        {
            bool loading = _model.Loading;
            _loadingRoot.activeSelf = loading;
            if (!loading)
            {
                _loadingShownProgress = 0f;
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
            float dt = MathF.Min(KTime.unscaledDeltaTime, 0.05f);
            _loadingShownProgress += (target - _loadingShownProgress) * MathF.Min(1f, dt * 12f);
            if (MathF.Abs(target - _loadingShownProgress) < 0.002f) _loadingShownProgress = target;
            _loadingBar.Progress = _loadingShownProgress;
        }

        private void OnToast(in ToastEvent evt)
        {
            _toastMessage = evt.Message ?? string.Empty;
            _toastExpireMs = evt.ExpireMs;
        }

        private void TickToast(float now, int viewW, int viewH)
        {
            string message = _toastMessage;
            long remainMs = _toastExpireMs - Environment.TickCount64;
            bool show = !string.IsNullOrEmpty(message) && remainMs > 0;
            _toastRoot.activeSelf = show;
            if (!show)
            {
                _toastText = string.Empty;
                return;
            }

            if (message != _toastText)
            {
                _toastText = message;
                _toastShownAt = now;
            }

            Vector2 textSize = _body.MeasureString(message);
            int w = (int)MathF.Ceiling(textSize.X) + 32;
            int h = 40;
            float topY = -70f;

            float tt = (now - _toastShownAt) / 0.18f;
            if (tt < 0f) tt = 0f;
            if (tt > 1f) tt = 1f;
            int slide = (int)MathF.Round((1f - tt) * 14f);

            float alpha = 1f;
            if (remainMs < 300) alpha = remainMs / 300f;
            if (alpha < 0f) alpha = 0f;
            alpha *= tt;

            Texture2D bgTex = UiTheme.RoundTexture(w, h, 10, UiTheme.PanelSolid, UiTheme.Line);
            if (!ReferenceEquals(_toastBg.Sprite.Texture, bgTex)) _toastBg.Sprite = new KSprite(bgTex);
            _toastBg.Size = new Vector2(w, h);
            _toastBg.AnchorPosition = new Vector2(-w * 0.5f, topY + slide);
            _toastBg.Color = new Color(255, 255, 255, (int)MathF.Round(alpha * 255f));

            _toastLabel.Text = message;
            _toastLabel.Size = new Vector2(w, h);
            _toastLabel.AnchorPosition = new Vector2(-w * 0.5f, topY + slide);
            _toastLabel.Color = new Color((int)UiTheme.Text.R, (int)UiTheme.Text.G, (int)UiTheme.Text.B,
                (int)MathF.Round(alpha * 255f));
        }

        private void TickIntro(float now, int viewW, int viewH)
        {
            if (!_introActive) return;
            float age = now - _introStart;
            if (age >= IntroSeconds)
            {
                HideIntro();
                return;
            }
            _introRoot.activeSelf = true;

            float inT = age / 0.30f;
            if (inT > 1f) inT = 1f;
            float outT = (age - (IntroSeconds - 0.40f)) / 0.40f;
            if (outT < 0f) outT = 0f;
            if (outT > 1f) outT = 1f;
            float vis = inT * (1f - outT);

            TickIntroFx(now, age, inT, outT, vis, viewW, viewH);

            float titleScale = 0.88f + 0.12f * inT;
            _introTitle.Size = new Vector2(viewW, 72);
            _introTitle.LocalScale = new Vector2(titleScale, titleScale);
            _introTitle.AnchorPosition = new Vector2(0f, -18f + (1f - inT) * 24f);
            _introTitle.Color = new Color(255, 244, 222, (int)MathF.Round(vis * 255f));

            float subRaw = (age - 0.12f) / 0.32f;
            if (subRaw < 0f) subRaw = 0f;
            if (subRaw > 1f) subRaw = 1f;
            _introSub.Size = new Vector2(viewW, 26);
            _introSub.AnchorPosition = new Vector2(0f, 47f + (1f - subRaw) * 10f);
            _introSub.Color = new Color(232, 198, 132, (int)MathF.Round(vis * subRaw * 255f));

            float hintRaw = (age - 0.24f) / 0.32f;
            if (hintRaw < 0f) hintRaw = 0f;
            if (hintRaw > 1f) hintRaw = 1f;
            _introHint.Size = new Vector2(viewW, 20);
            _introHint.AnchorPosition = new Vector2(0f, 78f);
            _introHint.Color = new Color(206, 188, 158, (int)MathF.Round(vis * hintRaw * 0.9f * 255f));
        }

        private static float Frac(float v) => v - MathF.Floor(v);

        private static Color WithAlpha(Color c, float a)
            => new Color(c.R, c.G, c.B, (byte)MathF.Round(Math.Clamp(a, 0f, 1f) * 255f));

        private static void PlaceCenter(KImage img, Texture2D tex, Vector2 center, float w, float h,
            float rotation, Color color)
        {
            img.Sprite = new KSprite(tex);
            img.Size = new Vector2(w, h);
            img.LocalPosition = center;
            img.LocalRotation = rotation;
            img.Color = color;
            img.activeSelf = true;
        }

        private void TickIntroFx(float now, float age, float inT, float outT, float vis, int viewW, int viewH)
        {
            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            float minDim = MathF.Min(viewW, viewH);

            _introDim.Color = new Color(22, 14, 9, (int)MathF.Round(0.66f * vis * 255f));

            float glowPulse = 0.86f + 0.14f * MathF.Sin(now * 2.4f);
            float glowSize = minDim * 1.32f * (0.9f + 0.1f * inT);
            PlaceCenter(_introGlow, _glow, new Vector2(cx, cy - 12f), glowSize, glowSize, 0f,
                WithAlpha(new Color(255, 196, 110), 0.34f * vis * glowPulse));

            for (int i = 0; i < IntroRayCount; i++)
            {
                float dirSign = (i % 2 == 0) ? 1f : -1f;
                float len = minDim * (1.02f + 0.10f * (i % 3)) * (0.82f + 0.18f * inT);
                float width = 96f + 26f * (i % 4);
                float rot = i * (MathF.PI * 2f / IntroRayCount) + now * 0.16f * dirSign;
                float a = 0.13f * vis * (0.75f + 0.25f * MathF.Sin(now * 1.9f + i));
                PlaceCenter(_introRays[i], _rayTex, new Vector2(cx, cy - 6f), len, width, rot,
                    WithAlpha(new Color(255, 214, 150), a));
            }

            float grow = Math.Clamp(age / 0.42f, 0f, 1f);
            for (int i = 0; i < 2; i++)
            {
                float dirSign = i == 0 ? -1f : 1f;
                float lineW = 300f * grow;
                float gap = 190f + 14f * grow;
                KImage line = _introLines[i];
                line.Sprite = new KSprite(_fadeTex);
                line.Size = new Vector2(MathF.Max(1f, lineW), 3f);
                line.LocalPosition = new Vector2(cx + dirSign * (gap + lineW * 0.5f), cy + 24f);
                line.Color = WithAlpha(new Color(214, 164, 93), 0.85f * vis * grow);
                line.activeSelf = true;
            }

            for (int i = 0; i < IntroRingCount; i++)
            {
                KImage ring = _introRings[i];
                float k = (age - i * 0.24f) / 1.05f;
                if (k <= 0f || k >= 1f) { ring.activeSelf = false; continue; }
                float radius = minDim * (0.10f + 0.78f * k);
                float half = radius / 0.93f;
                float a = (1f - k) * (1f - k) * 0.55f * vis;
                ring.activeSelf = true;
                ring.Size = new Vector2(half * 2f, half * 2f);
                ring.LocalPosition = new Vector2(cx, cy - 12f);
                ring.LocalRotation = now * 0.55f + i * 0.7f;
                ring.Color = WithAlpha(new Color(255, 214, 150), a);
            }

            for (int i = 0; i < IntroBackDustCount; i++)
            {
                float seedX = Frac(i * 0.317f + 0.13f);
                float seedY = Frac(i * 0.713f + 0.31f);
                float seedS = Frac(i * 0.531f + 0.47f);
                float x = cx + (seedX - 0.5f) * viewW * 0.92f + MathF.Sin(now * 0.85f + i * 1.3f) * 22f;
                float y = cy + (seedY - 0.5f) * viewH * 0.86f - age * (26f + seedS * 46f);
                float twinkle = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (2.2f + seedS * 2.2f) + i * 1.7f), 2f);
                float size = 9f + seedX * 16f;
                Color baseCol = (i % 3 == 0) ? new Color(255, 226, 166)
                    : (i % 3 == 1) ? new Color(232, 196, 126) : new Color(214, 164, 93);
                PlaceCenter(_introBackDust[i], _glow, new Vector2(x, y), size, size, 0f,
                    WithAlpha(baseCol, (0.40f + 0.60f * twinkle) * 0.85f * vis));
            }

            float flashA = age < 0.24f ? MathF.Pow(1f - age / 0.24f, 2f) : 0f;
            _introFlash.Color = WithAlpha(new Color(255, 246, 224), flashA * 0.30f);

            for (int i = 0; i < IntroFrontDustCount; i++)
            {
                float ang = i * (MathF.PI * 2f / IntroFrontDustCount) + now * 0.5f;
                float r = 70f + (i % 4) * 36f + age * 150f * (0.55f + 0.15f * (i % 3));
                float x = cx + MathF.Cos(ang) * r * 1.9f;
                float y = cy - 14f + MathF.Sin(ang) * r * 0.95f;
                float twinkle = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (3.0f + (i % 3)) + i * 1.9f), 2f);
                float size = 7f + (i % 3) * 5f;
                Color baseCol = (i % 4 == 0) ? new Color(255, 250, 236)
                    : (i % 4 == 1) ? new Color(255, 224, 168)
                    : (i % 4 == 2) ? new Color(240, 198, 120) : new Color(255, 210, 150);
                PlaceCenter(_introFrontDust[i], _glow, new Vector2(x, y), size, size, 0f,
                    WithAlpha(baseCol, (0.45f + 0.55f * twinkle) * 0.9f * vis));
            }
        }

        private void TickHud()
        {
            GameStatus status = _model.Game.Status();
            bool loading = _model.Loading;
            bool hudOn = !loading && !_introActive && !_resultOverlay.Visible;
            _hudRoot.activeSelf = hudOn;

            Color toolNormal = new Color(242, 232, 216);
            Color toolHi = new Color(255, 250, 240);
            Color toolPressed = new Color(205, 190, 170);
            Color toolDisabled = new Color(226, 218, 206, 110);

            SetStates(_btnUndo, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnHint, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnFlip, toolNormal, toolHi, toolPressed, toolDisabled);
            _btnUndo.Label.Color = UiTheme.Muted;
            _btnHint.Label.Color = UiTheme.Muted;
            _btnFlip.Label.Color = UiTheme.Muted;

            SetStates(_btnNewGame, new Color(244, 236, 226), Color.White,
                new Color(196, 178, 160), new Color(210, 198, 184, 140));
            _btnNewGame.Label.Color = new Color(255, 242, 220);

            SetStates(_btnDifficulty, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnVariant, toolNormal, toolHi, toolPressed, toolDisabled);
            SetStates(_btnBuild, toolNormal, toolHi, toolPressed, toolDisabled);
            _btnDifficulty.Label.Color = UiTheme.Text;
            _btnVariant.Label.Color = UiTheme.Text;
            _btnBuild.Label.Color = UiTheme.Text;

            int levelIndex = _model.Difficulty - 1;
            if (levelIndex < 0) levelIndex = 0;
            if (levelIndex >= MatchModel.Levels.Length) levelIndex = MatchModel.Levels.Length - 1;
            _btnDifficulty.Label.Text = MatchModel.Levels[levelIndex].Name;
            _btnVariant.Label.Text = _model.VariantChoice;
            _btnBuild.Label.Text = _model.BuildChoice;

            bool isRed = _model.PlayerColor == Side.Red;
            Color sideSel = new Color(255, 250, 240);
            Color sideSelHi = new Color(255, 255, 252);
            Color sideOff = new Color(255, 250, 240, 0);
            Color sideOffHi = new Color(255, 250, 240, 120);
            Color sidePressed = new Color(232, 220, 204);
            Color sideDisabled = new Color(220, 212, 200, 80);
            SetStates(_btnRed,
                isRed ? sideSel : sideOff,
                isRed ? sideSelHi : sideOffHi,
                sidePressed,
                sideDisabled);
            SetStates(_btnBlack,
                !isRed ? sideSel : sideOff,
                !isRed ? sideSelHi : sideOffHi,
                sidePressed,
                sideDisabled);
            _btnRed.Label.Color = isRed ? UiTheme.Text : UiTheme.Muted;
            _btnBlack.Label.Color = !isRed ? UiTheme.Text : UiTheme.Muted;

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
            _btnNewGame.Interactable = hudOn;
            _btnDifficulty.Interactable = hudOn;
            _btnVariant.Interactable = hudOn;
            _btnBuild.Interactable = hudOn;
            _btnRed.Interactable = hudOn;
            _btnBlack.Interactable = hudOn;
            _btnAnalysis.Interactable = hudOn && _model.EngineReady;
        }
    }
}
