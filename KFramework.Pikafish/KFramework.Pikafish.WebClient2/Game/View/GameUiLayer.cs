using KFramework.Pikafish.WebClient2.Game.Model;
using KFramework.Pikafish.WebClient2.Game.Model.Events;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2.Game.View
{
    internal enum ResultOutcome
    {
        Victory,
        Defeat,
        Draw,
    }

    /// <summary>
    /// 1:1 屏幕像素坐标画布：KCanvas 默认按 1280 参考分辨率缩放，本类改为与视口等尺寸，
    /// 使组件矩形与 MainScene 的布局矩形、KInputMgr.MousePosition 完全一致。
    /// </summary>
    internal sealed class PixelCanvas : KCanvas
    {
        protected override void HandleScaleWithScreenSize()
        {
            Viewport v = KSceneMgr.Game.GraphicsDevice.Viewport;
            referenceResolution = new Vector2(v.Width, v.Height);
            base.HandleScaleWithScreenSize();
        }
    }

    /// <summary>
    /// 组件化界面层：加载、开局演出、终局（胜利/失败/和棋）、提示条与侧栏交互控件全部由
    /// KCanvas / KImage / KLabel / KButton / KProgressBar 组件构成。
    /// </summary>
    internal sealed class GameUiLayer : IDisposable
    {
        public const float IntroSeconds = 1.45f;
        public const float IntroBlockSeconds = 0.85f;
        public const int IntroEngineDelayMs = 1100;

        private enum ButtonKind { Secondary, Primary, Select, Toggle }

        private readonly MatchModel _model;
        private readonly GraphicsDevice _gd;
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
        private readonly IFont _resultTitleFont;
        private readonly IFont _resultSealFont;
        private readonly IFont _resultSubFont;
        private readonly IFont _resultInfoFont;
        private readonly IFont _resultHintFont;

        private readonly PixelCanvas _canvas;
        private readonly KTransform _pageRoot;
        private readonly KTransform _hudRoot;
        private readonly KTransform _toastRoot;
        private readonly KTransform _loadingRoot;
        private readonly KTransform _introRoot;
        private readonly KTransform _resultRoot;

        private readonly Texture2D _ringTex;
        private readonly Texture2D _rayTex;
        private readonly Texture2D _fadeTex;

        private const int IntroRayCount = 8;
        private const int IntroRingCount = 3;
        private const int IntroBackDustCount = 18;
        private const int IntroFrontDustCount = 14;
        private const int ResultRayCount = 10;
        private const int ResultRingCount = 3;
        private const int ResultBackBitCount = 26;
        private const int ResultFrontBitCount = 14;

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

        // ---- 终局演出特效：胜利 / 失败 / 和棋共用节点池，按结局染色驱动 ----
        private KImage _resultDim = null!;
        private KImage _resultGlow = null!;
        private readonly KImage[] _resultRays = new KImage[ResultRayCount];
        private readonly KImage[] _resultRings = new KImage[ResultRingCount];
        private readonly KImage[] _resultBackBits = new KImage[ResultBackBitCount];
        private KImage _resultFlash = null!;
        private readonly KImage[] _resultFrontBits = new KImage[ResultFrontBitCount];
        private readonly KImage _resultCard;
        private readonly KImage _resultSealImg;
        private readonly KLabel _resultSealLabel;
        private readonly KLabel _resultTitle;
        private readonly KLabel _resultSub;
        private readonly KLabel _resultInfo;
        private readonly KLabel _resultHint;
        private readonly KButton _btnRestart;
        private readonly KButton _btnReview;
        private ResultOutcome _resultOutcome;
        private bool _resultActive;
        private float _resultStart = -10f;
        private Color _resultTitleColor = UiTheme.Text;

        private float _now;
        private int _viewW;
        private int _viewH;

        public Action? NewGameRequested;
        public Action<Side>? SideSelected;
        public Action? DismissResultRequested;

        public bool ResultVisible => _resultActive;
        public bool IntroVisible => _introActive;
        public bool IntroBlockingInput => _introActive && (_now - _introStart) < IntroBlockSeconds;
        public bool LoadingVisible => _loadingRoot.activeSelf;

        /// <summary>页面主体（背景 / 顶栏 / 棋盘 / 侧栏 / 页脚）的组件根：位于 HUD、弹层之下。</summary>
        public KTransform PageRoot => _pageRoot;
        public KCanvas Canvas => _canvas;

        public GameUiLayer(GraphicsDevice gd, MatchModel match, Texture2D white, Texture2D disc, Texture2D glow,
            IFont body, IFont small, IFont tiny, IFont heading)
        {
            _gd = gd;
            _model = match;
            _white = white;
            _disc = disc;
            _glow = glow;
            _body = body;
            _small = small;
            _tiny = tiny;
            _heading = heading;

            _introTitleFont = new SpriteFont(46f, UiTheme.DisplayFont, bold: true);
            _introSubFont = new SpriteFont(16f, UiTheme.DisplayFont);
            _introHintFont = new SpriteFont(12f, UiTheme.BodyFont);
            _loadingSealFont = new SpriteFont(27f, UiTheme.DisplayFont, bold: true);
            _resultTitleFont = new SpriteFont(42f, UiTheme.DisplayFont, bold: true);
            _resultSealFont = new SpriteFont(38f, UiTheme.DisplayFont, bold: true);
            _resultSubFont = new SpriteFont(15f, UiTheme.BodyFont);
            _resultInfoFont = new SpriteFont(12f, UiTheme.BodyFont);
            _resultHintFont = new SpriteFont(11.5f, UiTheme.BodyFont);

            _canvas = new PixelCanvas { Parent = KSceneMgr.DontDestroyOnLoadRoot };
            _pageRoot = AddGroup(true);
            _hudRoot = AddGroup(true);
            _toastRoot = AddGroup(false);
            _loadingRoot = AddGroup(false);
            _introRoot = AddGroup(false);
            _resultRoot = AddGroup(false);

            _ringTex = UiTheme.RingTexture(gd);
            _rayTex = UiTheme.RayTexture(gd);
            _fadeTex = UiTheme.FadeLineTexture(gd);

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

            _toastBg = new KImage { Parent = _toastRoot, Sprite = new KSprite(_white) };
            _toastLabel = new KLabel(string.Empty, UiTheme.Text, _body)
            {
                Parent = _toastRoot,
                Alignment = TextAnchor.MiddleCenter,
            };

            _loadingDim = new KImage { Parent = _loadingRoot, Sprite = new KSprite(_white), Color = new Color(244, 234, 216, 184) };
            _loadingCard = new KImage { Parent = _loadingRoot };
            _loadingSealImg = new KImage { Parent = _loadingRoot };
            _loadingSealLabel = new KLabel("象", new Color(251, 235, 209), _loadingSealFont)
            {
                Parent = _loadingRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _loadingTitle = new KLabel("正在加载 Pikafish", UiTheme.Text, _heading)
            {
                Parent = _loadingRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _loadingSubtitle = new KLabel(string.Empty, UiTheme.Muted, _small)
            {
                Parent = _loadingRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _loadingDetail = new KLabel(string.Empty, UiTheme.Muted, _tiny)
            {
                Parent = _loadingRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _loadingHint = new KLabel("首次加载约 48 MB，之后会从缓存读取。", UiTheme.Muted, _tiny)
            {
                Parent = _loadingRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _loadingBar = new KProgressBar
            {
                Parent = _loadingRoot,
                Size = new Vector2(300, 6),
                BackgroundColor = new Color(120, 90, 58, 36),
                Color = new Color(120, 90, 58, 36),
                FillColor = UiTheme.Gold,
            };
            _loadingBar.SetTextVisible(false);

            BuildIntroBack();
            _introTitle = new KLabel("楚河汉界", new Color(255, 244, 222), _introTitleFont)
            {
                Parent = _introRoot,
                Alignment = TextAnchor.MiddleCenter,
                Pivot = new Vector2(0.5f, 0.5f),
            };
            _introSub = new KLabel("新局开始 · 红方先行", new Color(232, 198, 132), _introSubFont)
            {
                Parent = _introRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _introHint = new KLabel("请点击红方棋子开始对局", new Color(206, 188, 158), _introHintFont)
            {
                Parent = _introRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            BuildIntroFront();

            BuildResultBack();
            _resultCard = new KImage { Parent = _resultRoot };
            _resultSealImg = new KImage { Parent = _resultRoot };
            _resultSealLabel = new KLabel("胜", new Color(255, 244, 224), _resultSealFont)
            {
                Parent = _resultRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _resultTitle = new KLabel("胜利", UiTheme.Text, _resultTitleFont)
            {
                Parent = _resultRoot,
                Alignment = TextAnchor.MiddleCenter,
                Pivot = new Vector2(0.5f, 0.5f),
            };
            _resultSub = new KLabel(string.Empty, UiTheme.Text, _resultSubFont)
            {
                Parent = _resultRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _resultInfo = new KLabel(string.Empty, UiTheme.Muted, _resultInfoFont)
            {
                Parent = _resultRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _resultHint = new KLabel("Enter / N 再来一局 · Esc 关闭", UiTheme.Muted, _resultHintFont)
            {
                Parent = _resultRoot,
                Alignment = TextAnchor.MiddleCenter,
            };
            _btnRestart = MakeResultButton("再来一局", new Color(255, 244, 222), _body, () => NewGameRequested?.Invoke());
            _btnReview = MakeResultButton("查看棋盘", UiTheme.Text, _body, () => DismissResultRequested?.Invoke());
            BuildResultFront();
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

        private void BuildIntroBack()
        {
            _introDim = NewFx(_introRoot, _white, Vector2.Zero);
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
            _introFlash = NewFx(_introRoot, _white, Vector2.Zero);
            for (int i = 0; i < IntroFrontDustCount; i++)
                _introFrontDust[i] = NewFx(_introRoot, _glow, Half);
        }

        private void BuildResultBack()
        {
            _resultDim = NewFx(_resultRoot, _white, Vector2.Zero);
            _resultGlow = NewFx(_resultRoot, _glow, Half);
            for (int i = 0; i < ResultRayCount; i++)
                _resultRays[i] = NewFx(_resultRoot, _rayTex, new Vector2(0f, 0.5f));
            for (int i = 0; i < ResultRingCount; i++)
                _resultRings[i] = NewFx(_resultRoot, _ringTex, Half);
            for (int i = 0; i < ResultBackBitCount; i++)
                _resultBackBits[i] = NewFx(_resultRoot, _glow, Half);
        }

        private void BuildResultFront()
        {
            _resultFlash = NewFx(_resultRoot, _white, Vector2.Zero);
            for (int i = 0; i < ResultFrontBitCount; i++)
                _resultFrontBits[i] = NewFx(_resultRoot, _glow, Half);
        }

        private KTransform AddGroup(bool active)
        {
            return new KTransform { Parent = _canvas, activeSelf = active };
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

        private KButton MakeResultButton(string text, Color textColor, IFont font, Action onClick)
        {
            KButton b = new KButton
            {
                Parent = _resultRoot,
                Size = new Vector2(154, 42),
                Label = new KLabel(text, textColor, font) { Alignment = TextAnchor.MiddleCenter },
            };
            b.PointerClickEvent += (_, _) => onClick();
            return b;
        }

        private void ApplyGeometry(KButton b, Rectangle r, ButtonKind kind, int radius)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            Texture2D tex = kind switch
            {
                ButtonKind.Primary => UiTheme.PrimaryButtonTexture(_gd, r.Width, r.Height, radius),
                ButtonKind.Toggle => UiTheme.WhiteRoundTexture(_gd, r.Width, r.Height, radius),
                _ => UiTheme.RoundTexture(_gd, r.Width, r.Height, radius, UiTheme.PanelSolid, UiTheme.Line),
            };
            b.Sprite = new KSprite(tex);
            b.Size = new Vector2(r.Width, r.Height);
            b.WorldPosition = new Vector2(r.X, r.Y);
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
        {
            ResultOutcome outcome;
            if (status.Result == GameResult.Draw)
            {
                outcome = ResultOutcome.Draw;
            }
            else
            {
                Side winner = status.Result == GameResult.Red ? Side.Red : Side.Black;
                outcome = winner == player ? ResultOutcome.Victory : ResultOutcome.Defeat;
            }

            _resultOutcome = outcome;
            _resultActive = true;
            _resultStart = now;
            switch (outcome)
            {
                case ResultOutcome.Victory:
                    _resultTitle.Text = "胜利";
                    _resultSealLabel.Text = "胜";
                    _resultTitleColor = new Color(154, 98, 34);
                    break;
                case ResultOutcome.Defeat:
                    _resultTitle.Text = "失败";
                    _resultSealLabel.Text = "负";
                    _resultTitleColor = new Color(159, 40, 31);
                    break;
                default:
                    _resultTitle.Text = "和棋";
                    _resultSealLabel.Text = "和";
                    _resultTitleColor = new Color(47, 104, 80);
                    break;
            }
            _resultSub.Text = MatchModel.ResultSentence(status);
            _resultInfo.Text = $"共 {Math.Max(1, rounds)} 回合 · {difficultyLabel}";
            _resultRoot.activeSelf = true;
        }

        public void HideResult()
        {
            _resultActive = false;
            _resultRoot.activeSelf = false;
            _btnRestart.Interactable = false;
            _btnReview.Interactable = false;
        }

        public void Dispose()
        {
            EventManager.Unsubscribe<ToastEvent>(OnToast);
            foreach (KButton b in _hudButtons) b.Unregister();
            _btnRestart.Unregister();
            _btnReview.Unregister();
            if (_canvas != null)
            {
                _canvas.Parent = null;
                _canvas.Dispose();
            }
            DisposeFont(_introTitleFont);
            DisposeFont(_introSubFont);
            DisposeFont(_introHintFont);
            DisposeFont(_loadingSealFont);
            DisposeFont(_resultTitleFont);
            DisposeFont(_resultSealFont);
            DisposeFont(_resultSubFont);
            DisposeFont(_resultInfoFont);
            DisposeFont(_resultHintFont);
        }

        private static void DisposeFont(IFont? font)
        {
            (font as IDisposable)?.Dispose();
        }

        public void Tick(float now, int viewW, int viewH)
        {
            _now = now;
            _viewW = viewW;
            _viewH = viewH;
            TickLoading(viewW, viewH);
            TickToast(now, viewW, viewH);
            TickIntro(now, viewW, viewH);
            TickResult(now, viewW, viewH);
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
            int cardX = viewW / 2 - cardW / 2;
            int cardY = viewH / 2 - cardH / 2;

            _loadingDim.Size = new Vector2(viewW, viewH);
            _loadingDim.WorldPosition = Vector2.Zero;

            Texture2D panel = UiTheme.PanelTexture(_gd, cardW, cardH, 20);
            _loadingCard.Sprite = new KSprite(panel);
            _loadingCard.Size = new Vector2(panel.Width, panel.Height);
            _loadingCard.WorldPosition = new Vector2(cardX - UiTheme.ShadowPadX, cardY - UiTheme.ShadowPadTop);

            Texture2D seal = UiTheme.SealTexture(_gd, 58, 58, 15);
            _loadingSealImg.Sprite = new KSprite(seal);
            _loadingSealImg.Size = new Vector2(seal.Width, seal.Height);
            _loadingSealImg.WorldPosition = new Vector2(cardX + 151 - 12, cardY + 24 - 6);
            _loadingSealLabel.Size = new Vector2(58, 58);
            _loadingSealLabel.WorldPosition = new Vector2(cardX + 151, cardY + 24);

            _loadingTitle.Size = new Vector2(cardW, 24);
            _loadingTitle.WorldPosition = new Vector2(cardX, cardY + 98);
            _loadingSubtitle.Text = _model.LoadingText;
            _loadingSubtitle.Size = new Vector2(cardW, 22);
            _loadingSubtitle.WorldPosition = new Vector2(cardX, cardY + 126);
            _loadingBar.Size = new Vector2(300, 6);
            _loadingBar.WorldPosition = new Vector2(cardX + 30, cardY + 158);
            _loadingDetail.Text = _model.LoadingDetail;
            _loadingDetail.Size = new Vector2(cardW, 18);
            _loadingDetail.WorldPosition = new Vector2(cardX, cardY + 174);
            _loadingHint.Size = new Vector2(cardW, 18);
            _loadingHint.WorldPosition = new Vector2(cardX, cardY + 200);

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
            int x = viewW / 2 - w / 2;
            int y = viewH - 70;

            float tt = (now - _toastShownAt) / 0.18f;
            if (tt < 0f) tt = 0f;
            if (tt > 1f) tt = 1f;
            int slide = (int)MathF.Round((1f - tt) * 14f);

            float alpha = 1f;
            if (remainMs < 300) alpha = remainMs / 300f;
            if (alpha < 0f) alpha = 0f;
            alpha *= tt;

            Texture2D bgTex = UiTheme.RoundTexture(_gd, w, h, 10, UiTheme.PanelSolid, UiTheme.Line);
            _toastBg.Sprite = new KSprite(bgTex);
            _toastBg.Size = new Vector2(w, h);
            _toastBg.WorldPosition = new Vector2(x, y + slide);
            _toastBg.Color = new Color(255, 255, 255, (int)MathF.Round(alpha * 255f));

            _toastLabel.Text = message;
            _toastLabel.Size = new Vector2(w, h);
            _toastLabel.WorldPosition = new Vector2(x, y + slide);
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

            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;

            float titleScale = 0.88f + 0.12f * inT;
            _introTitle.Size = new Vector2(viewW, 72);
            _introTitle.LocalScale = new Vector2(titleScale, titleScale);
            _introTitle.WorldPosition = new Vector2(cx, cy - 18f + (1f - inT) * 24f);
            _introTitle.Color = new Color(255, 244, 222, (int)MathF.Round(vis * 255f));

            float subRaw = (age - 0.12f) / 0.32f;
            if (subRaw < 0f) subRaw = 0f;
            if (subRaw > 1f) subRaw = 1f;
            _introSub.Size = new Vector2(viewW, 26);
            _introSub.WorldPosition = new Vector2(0f, cy + 34f + (1f - subRaw) * 10f);
            _introSub.Color = new Color(232, 198, 132, (int)MathF.Round(vis * subRaw * 255f));

            float hintRaw = (age - 0.24f) / 0.32f;
            if (hintRaw < 0f) hintRaw = 0f;
            if (hintRaw > 1f) hintRaw = 1f;
            _introHint.Size = new Vector2(viewW, 20);
            _introHint.WorldPosition = new Vector2(0f, cy + 68f);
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
            img.WorldPosition = center;
            img.LocalRotation = rotation;
            img.Color = color;
            img.activeSelf = true;
        }

        private void TickIntroFx(float now, float age, float inT, float outT, float vis, int viewW, int viewH)
        {
            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            float minDim = MathF.Min(viewW, viewH);

            _introDim.Size = new Vector2(viewW, viewH);
            _introDim.WorldPosition = Vector2.Zero;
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
                line.WorldPosition = new Vector2(cx + dirSign * (gap + lineW * 0.5f), cy + 24f);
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
                ring.WorldPosition = new Vector2(cx, cy - 12f);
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
            _introFlash.Size = new Vector2(viewW, viewH);
            _introFlash.WorldPosition = Vector2.Zero;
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

        private void TickResultFx(float now, float age, int viewW, int viewH,
            float cardX, float cardY, int cw, int ch, float ease, float fade)
        {
            float cx = cardX + cw * 0.5f;
            float cy = cardY + ch * 0.5f;
            float minDim = MathF.Min(viewW, viewH);
            bool victory = _resultOutcome == ResultOutcome.Victory;
            bool defeat = _resultOutcome == ResultOutcome.Defeat;

            Color dimCol, glowCol, rayCol, ringCol, flashCol;
            float dimAlpha, glowAlpha, rayAlpha, ringAlpha;
            if (victory)
            {
                dimCol = new Color(28, 17, 9); dimAlpha = 0.58f;
                glowCol = new Color(255, 190, 92); glowAlpha = 0.34f;
                rayCol = new Color(255, 205, 120); rayAlpha = 0.14f;
                ringCol = new Color(255, 205, 120); ringAlpha = 0.42f;
                flashCol = new Color(255, 240, 200);
            }
            else if (defeat)
            {
                dimCol = new Color(14, 10, 10); dimAlpha = 0.70f;
                glowCol = new Color(150, 32, 25); glowAlpha = 0.30f;
                rayCol = new Color(170, 40, 30); rayAlpha = 0.055f;
                ringCol = new Color(200, 54, 42); ringAlpha = 0.30f;
                flashCol = new Color(255, 86, 64);
            }
            else
            {
                dimCol = new Color(14, 20, 17); dimAlpha = 0.56f;
                glowCol = new Color(96, 156, 128); glowAlpha = 0.26f;
                rayCol = new Color(120, 190, 160); rayAlpha = 0.06f;
                ringCol = new Color(110, 180, 150); ringAlpha = 0.26f;
                flashCol = new Color(190, 236, 214);
            }

            _resultDim.Size = new Vector2(viewW, viewH);
            _resultDim.WorldPosition = Vector2.Zero;
            _resultDim.Color = WithAlpha(dimCol, dimAlpha * fade);

            float pulse = 0.84f + 0.16f * MathF.Sin(now * (victory ? 2.2f : defeat ? 1.4f : 1.7f));
            float glowSize = minDim * 1.45f * (0.9f + 0.1f * ease);
            PlaceCenter(_resultGlow, _glow, new Vector2(cx, cy - 10f), glowSize, glowSize, 0f,
                WithAlpha(glowCol, glowAlpha * fade * pulse));

            for (int i = 0; i < ResultRayCount; i++)
            {
                float dirSign = (i % 2 == 0) ? 1f : -1f;
                float rot = i * (MathF.PI * 2f / ResultRayCount) + now * (defeat ? 0.05f : 0.10f) * dirSign;
                float len = minDim * (1.12f + 0.08f * (i % 3)) * (0.86f + 0.14f * ease);
                float width = 84f + 26f * (i % 4);
                float a = rayAlpha * fade * (0.72f + 0.28f * MathF.Sin(now * 1.3f + i * 0.9f));
                PlaceCenter(_resultRays[i], _rayTex, new Vector2(cx, cy - 6f), len, width, rot,
                    WithAlpha(rayCol, a));
            }

            for (int i = 0; i < ResultRingCount; i++)
            {
                KImage ring = _resultRings[i];
                float t = age - i * 0.16f;
                if (t <= 0f) { ring.activeSelf = false; continue; }
                float dur = (victory ? 1.7f : defeat ? 2.2f : 2.6f) + i * 0.5f;
                float k = (t % dur) / dur;
                float radius = cw * (0.34f + i * 0.05f) + k * minDim * (victory ? 0.62f : 0.50f);
                float half = radius / 0.93f;
                float a = ringAlpha * fade * MathF.Pow(1f - k, 1.5f) * Math.Clamp(k * 12f, 0f, 1f);
                ring.activeSelf = true;
                ring.Size = new Vector2(half * 2f, half * 2f);
                ring.WorldPosition = new Vector2(cx, cy);
                ring.LocalRotation = now * (defeat ? -0.35f : 0.45f) + i * 0.9f;
                ring.Color = WithAlpha(ringCol, a);
            }

            for (int i = 0; i < ResultBackBitCount; i++)
            {
                KImage bit = _resultBackBits[i];
                float seedX = Frac(i * 0.618f + 0.27f);
                float seedY = Frac(i * 0.377f + 0.61f);
                float seedS = Frac(i * 0.283f + 0.53f);
                if (victory)
                {
                    float sp = 65f + seedS * 95f;
                    float cycle = viewH + 140f;
                    float y = ((age * sp + seedY * cycle) % cycle) - 60f;
                    float x = seedX * viewW + MathF.Sin(now * (0.9f + seedX) + i) * 34f;
                    float spin = now * (1.6f + seedS * 2.6f) * (i % 2 == 0 ? 1f : -1f) + i;
                    bool streak = i % 3 == 1;
                    Color c = i % 5 == 0 ? new Color(255, 236, 198)
                        : i % 5 == 1 ? new Color(214, 164, 93)
                        : i % 5 == 2 ? new Color(255, 214, 130)
                        : i % 5 == 3 ? new Color(206, 72, 52) : new Color(240, 214, 170);
                    float tw = 0.72f + 0.28f * MathF.Sin(now * 3.1f + i * 1.3f);
                    float sz = 9f + (i % 4) * 4f;
                    bit.Sprite = new KSprite(streak ? _fadeTex : _glow);
                    bit.Size = streak ? new Vector2(22f + (i % 4) * 6f, 5f) : new Vector2(sz, sz);
                    bit.LocalRotation = streak ? spin : 0f;
                    bit.WorldPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.85f * fade * tw);
                    bit.activeSelf = true;
                }
                else if (defeat)
                {
                    float sp = 24f + seedS * 46f;
                    float cycle = viewH + 120f;
                    float y = viewH + 40f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(now * (0.5f + seedS * 0.6f) + i * 1.7f) * 44f - age * 7f * (0.4f + seedS);
                    float sz = 8f + (i % 4) * 5f;
                    Color c = i % 4 == 0 ? new Color(210, 86, 58)
                        : i % 4 == 1 ? new Color(150, 118, 96)
                        : i % 4 == 2 ? new Color(108, 92, 84) : new Color(176, 52, 38);
                    float ember = 0.25f + 0.75f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (1.3f + seedS) + i * 2.1f), 2f);
                    bit.Sprite = new KSprite(_glow);
                    bit.Size = new Vector2(sz, sz);
                    bit.LocalRotation = 0f;
                    bit.WorldPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.70f * fade * ember);
                    bit.activeSelf = true;
                }
                else
                {
                    float sp = 22f + seedS * 34f;
                    float cycle = viewH + 140f;
                    float y = viewH + 50f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(now * (0.55f + seedS * 0.5f) + i * 2.3f) * 50f;
                    float sz = 10f + (i % 4) * 5f;
                    Color c = i % 4 == 0 ? new Color(190, 224, 204)
                        : i % 4 == 1 ? new Color(120, 176, 148)
                        : i % 4 == 2 ? new Color(224, 206, 160) : new Color(150, 196, 168);
                    float tw = 0.35f + 0.65f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (1.2f + seedS * 1.4f) + i * 1.5f), 2f);
                    bit.Sprite = new KSprite(_glow);
                    bit.Size = new Vector2(sz, sz);
                    bit.LocalRotation = 0f;
                    bit.WorldPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.62f * fade * tw);
                    bit.activeSelf = true;
                }
            }

            float fa = age < 0.30f ? MathF.Pow(1f - age / 0.30f, 2f) : 0f;
            _resultFlash.Size = new Vector2(viewW, viewH);
            _resultFlash.WorldPosition = Vector2.Zero;
            _resultFlash.Color = WithAlpha(flashCol, fa * (victory ? 0.34f : defeat ? 0.28f : 0.24f));

            for (int i = 0; i < ResultFrontBitCount; i++)
            {
                KImage bit = _resultFrontBits[i];
                float seedX = Frac(i * 0.463f + 0.07f);
                float seedY = Frac(i * 0.271f + 0.13f);
                float seedS = Frac(i * 0.719f + 0.33f);
                if (victory)
                {
                    float sp = 34f + seedS * 44f;
                    float cycle = viewH + 100f;
                    float y = ((age * sp + seedY * cycle) % cycle) - 40f;
                    float x = seedX * viewW + MathF.Sin(now * (1.1f + seedS) + i * 1.3f) * 38f;
                    float tw = MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (2.6f + seedS * 2.0f) + i * 1.9f), 2f);
                    bool streak = i % 3 == 0;
                    Color c = i % 3 == 0 ? new Color(255, 244, 214)
                        : i % 3 == 1 ? new Color(255, 216, 140) : new Color(255, 232, 196);
                    float sz = 9f + (i % 3) * 4f;
                    bit.Sprite = new KSprite(streak ? _fadeTex : _glow);
                    bit.Size = streak ? new Vector2(18f + (i % 4) * 5f, 4f) : new Vector2(sz, sz);
                    bit.LocalRotation = streak ? now * (2.4f + seedS * 2.8f) * (i % 2 == 0 ? 1f : -1f) + i : 0f;
                    bit.WorldPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, (0.40f + 0.60f * tw) * 0.9f * fade);
                    bit.activeSelf = true;
                }
                else if (defeat)
                {
                    float sp = 18f + seedS * 30f;
                    float cycle = viewH + 100f;
                    float y = viewH + 30f - ((age * sp + seedY * cycle) % cycle) + (seedY - 0.5f) * 60f;
                    float x = seedX * viewW + MathF.Sin(now * (0.7f + seedS) + i * 2.1f) * 40f;
                    float tw = 0.3f + 0.7f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (1.8f + seedS) + i), 2f);
                    Color c = i % 2 == 0 ? new Color(220, 96, 64) : new Color(160, 124, 102);
                    float sz = 7f + (i % 3) * 4f;
                    bit.Sprite = new KSprite(_glow);
                    bit.Size = new Vector2(sz, sz);
                    bit.LocalRotation = 0f;
                    bit.WorldPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.60f * fade * tw);
                    bit.activeSelf = true;
                }
                else
                {
                    float sp = 16f + seedS * 24f;
                    float cycle = viewH + 100f;
                    float y = viewH + 30f - ((age * sp + seedY * cycle) % cycle);
                    float x = seedX * viewW + MathF.Sin(now * (0.8f + seedS * 0.6f) + i * 1.7f) * 44f;
                    float tw = 0.3f + 0.7f * MathF.Pow(0.5f + 0.5f * MathF.Sin(now * (1.6f + seedS * 1.4f) + i * 1.1f), 2f);
                    Color c = i % 3 == 0 ? new Color(214, 236, 222)
                        : i % 3 == 1 ? new Color(140, 190, 164) : new Color(230, 212, 168);
                    float sz = 8f + (i % 3) * 4f;
                    bit.Sprite = new KSprite(_glow);
                    bit.Size = new Vector2(sz, sz);
                    bit.LocalRotation = 0f;
                    bit.WorldPosition = new Vector2(x, y);
                    bit.Color = WithAlpha(c, 0.60f * fade * tw);
                    bit.activeSelf = true;
                }
            }
        }

        private void TickResult(float now, int viewW, int viewH)
        {
            if (!_resultActive)
            {
                _btnRestart.Interactable = false;
                _btnReview.Interactable = false;
                return;
            }
            _resultRoot.activeSelf = true;
            float age = now - _resultStart;

            float ease = age / 0.42f;
            if (ease < 0f) ease = 0f;
            if (ease > 1f) ease = 1f;
            float inv = 1f - ease;
            ease = 1f - inv * inv * inv;
            float slide = (1f - ease) * 26f;

            float fade = age / 0.30f;
            if (fade < 0f) fade = 0f;
            if (fade > 1f) fade = 1f;

            int cw = Math.Min(430, Math.Max(260, viewW - 28));
            int ch = 342;
            float cx = viewW * 0.5f;
            float cy = viewH * 0.5f;
            float cardX = cx - cw * 0.5f;
            float cardY = cy - ch * 0.5f + slide;

            TickResultFx(now, age, viewW, viewH, cardX, cardY, cw, ch, ease, fade);

            Texture2D panel = UiTheme.PanelTexture(_gd, cw, ch, 20);
            _resultCard.Sprite = new KSprite(panel);
            _resultCard.Size = new Vector2(panel.Width, panel.Height);
            _resultCard.WorldPosition = new Vector2(cardX - UiTheme.ShadowPadX, cardY - UiTheme.ShadowPadTop);
            _resultCard.Color = new Color(255, 255, 255, (int)MathF.Round(fade * 255f));

            Texture2D seal = UiTheme.SealTexture(_gd, 78, 78, 18);
            _resultSealImg.Sprite = new KSprite(seal);
            _resultSealImg.Size = new Vector2(seal.Width, seal.Height);
            _resultSealImg.WorldPosition = new Vector2(cx - 39f - 12f, cardY + 26f - 6f);
            _resultSealImg.Color = new Color(255, 255, 255, (int)MathF.Round(fade * 255f));

            _resultSealLabel.Size = new Vector2(78, 78);
            _resultSealLabel.WorldPosition = new Vector2(cx - 39f, cardY + 26f);
            _resultSealLabel.Color = new Color(255, 244, 224, (int)MathF.Round(fade * 255f));

            float titleScale = 0.86f + 0.14f * ease;
            _resultTitle.Size = new Vector2(cw, 64);
            _resultTitle.LocalScale = new Vector2(titleScale, titleScale);
            _resultTitle.WorldPosition = new Vector2(cx, cardY + 144f);
            _resultTitle.Color = new Color((int)_resultTitleColor.R, (int)_resultTitleColor.G,
                (int)_resultTitleColor.B, (int)MathF.Round(fade * 255f));

            Color subColor = new Color((int)UiTheme.Text.R, (int)UiTheme.Text.G, (int)UiTheme.Text.B,
                (int)MathF.Round(fade * 255f));
            Color mutedColor = new Color((int)UiTheme.Muted.R, (int)UiTheme.Muted.G, (int)UiTheme.Muted.B,
                (int)MathF.Round(fade * 220f));
            _resultSub.Size = new Vector2(cw, 24);
            _resultSub.WorldPosition = new Vector2(cardX, cardY + 180f);
            _resultSub.Color = subColor;
            _resultInfo.Size = new Vector2(cw, 18);
            _resultInfo.WorldPosition = new Vector2(cardX, cardY + 206f);
            _resultInfo.Color = mutedColor;
            _resultHint.Size = new Vector2(cw, 18);
            _resultHint.WorldPosition = new Vector2(cardX, cardY + 302f);
            _resultHint.Color = mutedColor;

            int bw = (int)MathF.Min(154f, (cw - 28f) / 2f);
            int gap = 14;
            int total = bw * 2 + gap;
            int bx = (int)MathF.Round(cx - total * 0.5f);
            int by = (int)MathF.Round(cardY + 238f);
            Rectangle rectRestart = new Rectangle(bx, by, bw, 42);
            Rectangle rectReview = new Rectangle(bx + bw + gap, by, bw, 42);
            ApplyGeometry(_btnRestart, rectRestart, ButtonKind.Primary, 11);
            ApplyGeometry(_btnReview, rectReview, ButtonKind.Select, 10);
            SetStates(_btnRestart, new Color(244, 236, 226), Color.White,
                new Color(196, 174, 156), new Color(210, 198, 184, 140));
            SetStates(_btnReview, new Color(240, 232, 218), Color.White,
                new Color(206, 190, 172), new Color(228, 220, 208, 120));
            bool buttonsOn = age > 0.18f;
            _btnRestart.Interactable = buttonsOn;
            _btnReview.Interactable = buttonsOn;
        }

        private void TickHud()
        {
            GameStatus status = _model.Game.Status();
            bool loading = _model.Loading;
            bool hudOn = !loading && !_introActive && !_resultActive;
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
