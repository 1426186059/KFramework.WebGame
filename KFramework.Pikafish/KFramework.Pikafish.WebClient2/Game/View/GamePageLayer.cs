using KFramework.Pikafish.WebClient2.Game.Model;
using KFramework.Pikafish.WebClient2.Game.Model.Events;
using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2.Game.View
{
    /// <summary>
    /// 页面主体组件层：背景、顶栏、棋盘（底图/棋子/标记/走子吃子/光环/将军绝杀特效）、
    /// 侧栏四块面板、页脚全部用 KCanvas 下的 KImage / KLabel 组件节点构成，由 KCanvas 自动合批绘制。
    /// </summary>
    internal sealed class GamePageLayer : IDisposable
    {
        private readonly KTransform _root;
        private readonly MatchModel _model;
        private readonly GameUiLayer _ui;
        private readonly GameAssets _assets;
        private readonly GraphicsDevice _gd;
        private readonly Texture2D _white;
        private readonly Texture2D _disc;
        private readonly Texture2D _glow;
        private readonly Texture2D _ringTex;
        private readonly Texture2D _haloTex;

        private readonly IFont _body;
        private readonly IFont _small;
        private readonly IFont _tiny;
        private readonly IFont _heading;
        private readonly IFont _display;
        private readonly IFont _eval;
        private readonly IFont _seal;

        private const float BoardLogicalWidth = 500f;
        private const float BoardLogicalHeight = 550f;
        private const float GridOrigin = 33f;
        private const float GridStep = 54f;
        private const float PieceSize = 50f;
        private const int SidebarWidth = 336;
        private const int Gap = 14;
        private const int PathMarkPool = 48;
        private const int HintDashPool = 32;
        private const int MoveRowCount = 4;

        private const float MoveAnimSeconds = 0.2f;
        private const float LandBounceSeconds = 0.22f;
        private const float LandStrongSeconds = 0.32f;
        private const float VictimFlySeconds = 0.56f;
        private const float CheckFlinchSeconds = 0.32f;
        private const float CheckPulseSeconds = 0.55f;
        private const float MateFlashSeconds = 0.75f;
        private const float HaloSpinSeconds = 4.5f;
        private const float HaloScale = 1.2f;
        private const float SelectLiftScale = 0.1f;
        private const float SelectRise = 3.5f;
        private const float SelectPressSeconds = 0.24f;

        private static readonly Vector2 Half = new Vector2(0.5f, 0.5f);

        // ---- 页面节点 ----
        private KImage _bg = null!;

        private KImage _sealImg = null!;
        private KLabel _sealLabel = null!;
        private KLabel _titleLabel = null!;
        private KLabel _subLabel = null!;
        private KImage _gplBg = null!;
        private KLabel _gplLabel = null!;
        private KImage _pillBg = null!;
        private KImage _pillGlow = null!;
        private KImage _pillDot = null!;
        private KLabel _pillLabel = null!;

        private KImage _boardPanelBg = null!;
        private KImage _blackChipDot = null!;
        private KLabel _blackChipLabel = null!;
        private KLabel _redChipLabel = null!;
        private KImage _redChipDot = null!;
        private KImage _turnPillBg = null!;
        private KLabel _turnPillLabel = null!;
        private KImage _boardShadow = null!;
        private KImage _boardImg = null!;
        private KImage _fromMarker = null!;
        private KImage _toMarker = null!;
        private KImage _selectShadow = null!;
        private KImage[,] _pieces = new KImage[10, 9];
        private KImage _victimShadow = null!;
        private KImage _victimImg = null!;
        private KImage _moveShadow = null!;
        private KImage _moveImg = null!;
        private KImage _halo = null!;
        private KImage _selMarker = null!;
        private KImage[] _pathMarks = new KImage[PathMarkPool];
        private KImage[] _hintDashes = new KImage[HintDashPool];
        private KImage _hintSel = null!;
        private KImage _hintGo = null!;
        private KImage _focusRing = null!;
        private KImage _checkGlow = null!;
        private KImage _checkRing = null!;
        private KImage _checkPulseGlow = null!;
        private KImage _checkPulseRing = null!;
        private KImage _mateGlow = null!;
        private KImage _mateRing1 = null!;
        private KImage _mateRing2 = null!;
        private KImage _statusGlow = null!;
        private KImage _statusDot = null!;
        private KLabel _statusLabel = null!;

        private KImage _gpBg = null!;
        private KLabel _gpTitle = null!;
        private KImage _gpBadgeBg = null!;
        private KLabel _gpBadgeLabel = null!;
        private KLabel _gpDiffLabel = null!;
        private KLabel _gpSideLabel = null!;
        private KImage _gpSegBg = null!;

        private KImage _epBg = null!;
        private KLabel _epTitle = null!;
        private KImage _epBadgeBg = null!;
        private KLabel _epBadgeLabel = null!;
        private KLabel _epVariantLabel = null!;
        private KLabel _epBuildLabel = null!;
        private KLabel _epNote1 = null!;
        private KLabel[] _epStatNames = new KLabel[4];
        private KLabel[] _epStatValues = new KLabel[4];
        private KImage[] _epStatLines = new KImage[4];
        private KLabel _epNote2 = null!;

        private KImage _apBg = null!;
        private KLabel _apTitle = null!;
        private KLabel _apScore = null!;
        private KLabel _apMeta = null!;
        private KLabel _apEmpty = null!;
        private KImage[] _apRowLines = new KImage[2];
        private KLabel[] _apRowRank = new KLabel[2];
        private KLabel[] _apRowScore = new KLabel[2];
        private KLabel[] _apRowPv = new KLabel[2];

        private KImage _mpBg = null!;
        private KLabel _mpTitle = null!;
        private KImage _mpBadgeBg = null!;
        private KLabel _mpBadgeLabel = null!;
        private KLabel _mpEmpty = null!;
        private KImage[] _mpLines = new KImage[MoveRowCount];
        private KLabel[] _mpIndex = new KLabel[MoveRowCount];
        private KLabel[] _mpLeftNot = new KLabel[MoveRowCount];
        private KLabel[] _mpLeftUci = new KLabel[MoveRowCount];
        private KLabel[] _mpRightNot = new KLabel[MoveRowCount];
        private KLabel[] _mpRightUci = new KLabel[MoveRowCount];

        private KLabel _footLeft = null!;
        private KLabel _footRight = null!;

        // ---- layout ----
        private bool _narrow;
        private bool _veryNarrow;
        private Rectangle _boardPanel;
        private Rectangle _boardRect;
        private Rectangle _sidebar;
        private float _scale = 1f;
        private int _mainY;
        private int _contentHeight;
        private float _scrollY;

        // ---- frame / fx state ----
        private sealed class AnalysisSlot
        {
            public int Multipv;
            public AnalysisInfo Info = null!;
            public string PvText = string.Empty;
        }

        private float _now;
        private bool _introActive;
        private float _introStart = -10f;
        private MoveRecord? _moveAnimRecord;
        private GameStatus? _moveStatus;
        private readonly List<AnalysisSlot> _analysisSlots = new List<AnalysisSlot>();
        private float _moveAnimStart = -10f;
        private MoveRecord? _landRecord;
        private float _landStart = -10f;
        private float _landStrength;
        private bool _victimActive;
        private Piece _victimPiece;
        private Square _victimFrom;
        private Square _victimTo;
        private float _victimStart = -10f;
        private Square? _checkKing;
        private float _checkStart = -10f;
        private bool _checkMateFx;
        private float _mateStart = -10f;
        private float _selectLift;
        private float _selectPressStart = -10f;
        private float _shakeStart = -10f;
        private float _shakeDuration;
        private float _shakeStrength;
        private Vector2 _boardShake;

        public float ScrollY => _scrollY;
        public Rectangle BoardRect => _boardRect;
        public float Scale => _scale;

        private KImage NewImage(Texture2D tex, bool active = true)
            => new KImage { Parent = _root, Sprite = new KSprite(tex), Pivot = Half, activeSelf = active };

        private KLabel NewLabel(string text, Color color, IFont font, TextAnchor align)
            => new KLabel(text, color, font) { Parent = _root, Alignment = align };

        private static void Put(KImage img, Texture2D tex, float cx, float cy, float w, float h, Color color)
        {
            img.Sprite = new KSprite(tex);
            img.Size = new Vector2(w, h);
            img.WorldPosition = new Vector2(cx, cy);
            img.Color = color;
            img.activeSelf = true;
        }

        private static void PutRect(KImage img, Texture2D tex, float x, float y, float w, float h, Color color)
            => Put(img, tex, x + w * 0.5f, y + h * 0.5f, w, h, color);

        private static void PutLabel(KLabel label, string text, float x, float y, float w, float h, Color color)
        {
            label.Text = text;
            label.Size = new Vector2(w, h);
            label.WorldPosition = new Vector2(x, y);
            label.Color = color;
        }

        private void BuildTopbar()
        {
            _sealImg = NewImage(_white);
            _sealLabel = NewLabel("象", new Color(251, 235, 209), _seal, TextAnchor.MiddleCenter);
            _titleLabel = NewLabel("Pikafish 象棋", UiTheme.Text, _display, TextAnchor.UpperLeft);
            _subLabel = NewLabel("浏览器内的中国象棋引擎", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _gplBg = NewImage(_white);
            _gplLabel = NewLabel("GPL", UiTheme.Muted, _tiny, TextAnchor.MiddleCenter);
            _pillBg = NewImage(_white);
            _pillGlow = NewImage(_disc);
            _pillDot = NewImage(_disc);
            _pillLabel = NewLabel("引擎加载中", UiTheme.Muted, _small, TextAnchor.MiddleLeft);
        }

        private void BuildBoard()
        {
            _boardPanelBg = NewImage(_white);
            _blackChipDot = NewImage(_disc);
            _blackChipLabel = NewLabel("黑方", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _redChipLabel = NewLabel("红方", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _redChipDot = NewImage(_disc);
            _turnPillBg = NewImage(_white);
            _turnPillLabel = NewLabel(string.Empty, UiTheme.Muted, _small, TextAnchor.MiddleCenter);
            _boardShadow = NewImage(_white);
            _boardImg = NewImage(_assets.Board);
            _fromMarker = NewImage(_assets.From, false);
            _toMarker = NewImage(_assets.To, false);
            _selectShadow = NewImage(_glow, false);
            for (int rank = 0; rank < 10; rank++)
                for (int file = 0; file < 9; file++)
                    _pieces[rank, file] = NewImage(_white, false);
            _victimShadow = NewImage(_glow, false);
            _victimImg = NewImage(_white, false);
            _moveShadow = NewImage(_glow, false);
            _moveImg = NewImage(_white, false);
            _halo = NewImage(_haloTex, false);
            _selMarker = NewImage(_assets.Selection, false);
            for (int i = 0; i < PathMarkPool; i++) _pathMarks[i] = NewImage(_assets.PathGo, false);
            for (int i = 0; i < HintDashPool; i++) _hintDashes[i] = NewImage(_white, false);
            _hintSel = NewImage(_assets.Selection, false);
            _hintGo = NewImage(_assets.PathGo, false);
            _focusRing = NewImage(_ringTex, false);
            _checkGlow = NewImage(_glow, false);
            _checkRing = NewImage(_ringTex, false);
            _checkPulseGlow = NewImage(_glow, false);
            _checkPulseRing = NewImage(_ringTex, false);
            _mateGlow = NewImage(_glow, false);
            _mateRing1 = NewImage(_ringTex, false);
            _mateRing2 = NewImage(_ringTex, false);
            _statusGlow = NewImage(_disc);
            _statusDot = NewImage(_disc);
            _statusLabel = NewLabel(string.Empty, UiTheme.Muted, _small, TextAnchor.UpperLeft);
        }

        private void BuildSidebar()
        {
            // 对局面板
            _gpBg = NewImage(_white);
            _gpTitle = NewLabel("对局", UiTheme.Text, _heading, TextAnchor.UpperLeft);
            _gpBadgeBg = NewImage(_white);
            _gpBadgeLabel = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.MiddleCenter);
            _gpDiffLabel = NewLabel("难度", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _gpSideLabel = NewLabel("执子", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _gpSegBg = NewImage(_white);

            // 引擎面板
            _epBg = NewImage(_white);
            _epTitle = NewLabel("引擎", UiTheme.Text, _heading, TextAnchor.UpperLeft);
            _epBadgeBg = NewImage(_white);
            _epBadgeLabel = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.MiddleCenter);
            _epVariantLabel = NewLabel("网络", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _epBuildLabel = NewLabel("构建", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            _epNote1 = NewLabel("切换网络或构建会重新初始化引擎；网络与构建是一套的，不能混用。",
                UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            _epNote1.HorizontalWrap = HorizontalWrapMode.Wrap;
            _epNote1.VerticalWrap = VerticalWrapMode.Truncate;
            for (int i = 0; i < 4; i++)
            {
                _epStatNames[i] = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
                _epStatValues[i] = NewLabel(string.Empty, UiTheme.Text, _small, TextAnchor.UpperRight);
                _epStatLines[i] = NewImage(_white);
            }
            _epNote2 = NewLabel("首次加载需要下载 NNUE 权重，之后会优先从缓存读取。",
                UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            _epNote2.HorizontalWrap = HorizontalWrapMode.Wrap;
            _epNote2.VerticalWrap = VerticalWrapMode.Truncate;

            // 分析面板
            _apBg = NewImage(_white);
            _apTitle = NewLabel("分析", UiTheme.Text, _heading, TextAnchor.UpperLeft);
            _apScore = NewLabel("--", UiTheme.Text, _eval, TextAnchor.UpperLeft);
            _apMeta = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            _apEmpty = NewLabel("开启分析后显示引擎主变。", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            for (int i = 0; i < 2; i++)
            {
                _apRowLines[i] = NewImage(_white);
                _apRowRank[i] = NewLabel(string.Empty, UiTheme.Gold, _tiny, TextAnchor.UpperLeft);
                _apRowScore[i] = NewLabel(string.Empty, UiTheme.Red, _tiny, TextAnchor.UpperLeft);
                _apRowPv[i] = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            }

            // 棋谱面板
            _mpBg = NewImage(_white);
            _mpTitle = NewLabel("棋谱", UiTheme.Text, _heading, TextAnchor.UpperLeft);
            _mpBadgeBg = NewImage(_white);
            _mpBadgeLabel = NewLabel(string.Empty, UiTheme.Red, _tiny, TextAnchor.MiddleCenter);
            _mpEmpty = NewLabel("尚未行棋", UiTheme.Muted, _small, TextAnchor.UpperLeft);
            for (int i = 0; i < MoveRowCount; i++)
            {
                _mpLines[i] = NewImage(_white);
                _mpIndex[i] = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
                _mpLeftNot[i] = NewLabel(string.Empty, UiTheme.Text, _small, TextAnchor.UpperLeft);
                _mpLeftUci[i] = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
                _mpRightNot[i] = NewLabel(string.Empty, UiTheme.Text, _small, TextAnchor.UpperLeft);
                _mpRightUci[i] = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            }
        }

        public void Tick(float now, int viewW, int viewH, bool introActive, float introStart)
        {
            _now = now;
            _introActive = introActive;
            _introStart = introStart;

            float minScroll = MathF.Min(0f, viewH - _contentHeight - 16f);
            if (KInputMgr.ScrollDelta != 0)
                _scrollY = Math.Clamp(_scrollY - KInputMgr.ScrollDelta * 48f, minScroll, 0f);

            ComputeLayout(viewW, viewH);
            UpdateEffects();
            TickBackground(viewW, viewH);
            TickTopbar(viewW);
            TickBoardPanel();
            TickStatusBar();
            TickBoard();
            TickSidebar(viewW, viewH);
            TickFooter(viewW, viewH);
        }

        // ---------- 数据层领域事件（驱动走子/吃子/将军/分析缓存，不做历史差分轮询） ----------

        private void OnSelectionChanged(in SelectionChangedEvent evt)
        {
            if (evt.Selected.HasValue) _selectPressStart = KTime.unscaledTime;
        }

        private void OnGameReset(in GameResetEvent evt)
        {
            ResetEffects();
        }

        private void OnMoveMade(in MoveMadeEvent evt)
        {
            MoveRecord record = evt.Record;
            _moveAnimRecord = record;
            _moveAnimStart = KTime.unscaledTime;
            _moveStatus = evt.Status;
            _landRecord = null;
            _landStart = -10f;
            _landStrength = 0f;
            _checkKing = null;
            _checkStart = -10f;
            _checkMateFx = false;
            _mateStart = -10f;
        }

        private void OnAnalysisUpdated(in AnalysisUpdatedEvent evt)
        {
            int index = -1;
            for (int i = 0; i < _analysisSlots.Count; i++)
            {
                if (_analysisSlots[i].Multipv == evt.Multipv) { index = i; break; }
            }
            if (index < 0)
            {
                AnalysisSlot added = new AnalysisSlot { Multipv = evt.Multipv };
                int insert = _analysisSlots.Count;
                while (insert > 0 && _analysisSlots[insert - 1].Multipv > evt.Multipv) insert--;
                _analysisSlots.Insert(insert, added);
                index = insert;
            }
            AnalysisSlot slot = _analysisSlots[index];
            slot.Info = evt.Info;
            slot.PvText = evt.PvText;
        }

        private void OnAnalysisCleared(in AnalysisClearedEvent evt)
        {
            _analysisSlots.Clear();
        }

        private void ComputeLayout(int vw, int vh)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            _narrow = vw < 900;
            _veryNarrow = vw < 620;
            _mainY = (int)(102 + _scrollY);

            int frameW = _narrow
                ? Math.Min(pageW - 20, _veryNarrow ? 520 : 620)
                : Math.Min(pageW - SidebarWidth - 18 - 32, 660);
            int boardW = frameW - 20;
            int boardH = (int)MathF.Round(boardW * (BoardLogicalHeight / BoardLogicalWidth));
            int frameH = boardH + 20;
            int panelH = 16 + 34 + frameH + 14 + 32 + 16;

            if (_narrow)
            {
                _boardPanel = new Rectangle(pageX, _mainY, pageW, panelH);
                int sideY = _boardPanel.Bottom + 14;
                if (_veryNarrow)
                {
                    _sidebar = new Rectangle(pageX, sideY, pageW, 265 + 350 + 168 + 168 + Gap * 3);
                }
                else
                {
                    int colW = (pageW - Gap) / 2;
                    int topRow = Math.Max(265 + 168 + Gap, 350);
                    _sidebar = new Rectangle(pageX, sideY, pageW, topRow + Gap + 168);
                }
            }
            else
            {
                _boardPanel = new Rectangle(pageX, _mainY, pageW - SidebarWidth - 18, panelH);
                _sidebar = new Rectangle(pageX + pageW - SidebarWidth, _mainY, SidebarWidth, 993);
            }

            int frameX = _boardPanel.X + (_boardPanel.Width - frameW) / 2;
            int frameY = _boardPanel.Y + 46;
            _boardRect = new Rectangle(frameX + 10, frameY + 10, boardW, boardH);
            _scale = _boardRect.Width / BoardLogicalWidth;
            _contentHeight = Math.Max(_boardPanel.Bottom, _sidebar.Bottom) - (int)_scrollY + 56;
        }

        private void TickBackground(int vw, int vh)
        {
            Texture2D tex = UiTheme.BackgroundTexture(_gd, vw, vh);
            Put(_bg, tex, vw * 0.5f, vh * 0.5f, vw, vh, Color.White);
        }

        private void TickTopbar(int vw)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            int oy = (int)_scrollY;

            Texture2D seal = UiTheme.SealTexture(_gd, 48, 48, 12);
            Put(_sealImg, seal, pageX + 24f, 30 + oy + 34f, seal.Width, seal.Height, Color.White);
            PutLabel(_sealLabel, "象", pageX, 30 + oy, 48, 48, new Color(251, 235, 209));
            PutLabel(_titleLabel, "Pikafish 象棋", pageX + 61, 32 + oy, 360, _display.LineSpacing, UiTheme.Text);
            PutLabel(_subLabel, "浏览器内的中国象棋引擎", pageX + 62, 62 + oy, 360, _small.LineSpacing, UiTheme.Muted);

            float gplX = pageX + pageW - 34;
            float gplY = 40 + oy;
            PutRect(_gplBg, UiTheme.RoundTexture(_gd, 34, 34, 17, UiTheme.Panel, UiTheme.Line),
                gplX, gplY, 34, 34, Color.White);
            PutLabel(_gplLabel, "GPL", gplX, gplY, 34, 34, UiTheme.Muted);

            string pillText = _model.EngineReady ? "引擎就绪" : _model.Loading ? "引擎加载中" : "引擎不可用";
            Color dot = _model.EngineReady ? UiTheme.Green : _model.Loading ? UiTheme.Gold : UiTheme.Red;
            Vector2 pillSize = _small.MeasureString(pillText);
            float pw = (int)pillSize.X + 34;
            float px = gplX - 10 - pw;
            float py = 40 + oy;
            PutRect(_pillBg, UiTheme.RoundTexture(_gd, (int)pw, 34, 17, UiTheme.Panel, UiTheme.Line),
                px, py, pw, 34, Color.White);
            Put(_pillGlow, _disc, px + 16, py + 17, 15, 15, new Color(dot.R, dot.G, dot.B, (byte)34));
            Put(_pillDot, _disc, px + 16, py + 17, 7, 7, dot);
            PutLabel(_pillLabel, pillText, px + 28, py, pw - 28, 34, UiTheme.Muted);
        }

        private void TickBoardPanel()
        {
            int bw = _boardPanel.Width, bh = _boardPanel.Height;
            Texture2D panel = UiTheme.PanelTexture(_gd, bw, bh, 18);
            Put(_boardPanelBg, panel,
                _boardPanel.X - UiTheme.ShadowPadX + panel.Width * 0.5f,
                _boardPanel.Y - UiTheme.ShadowPadTop + panel.Height * 0.5f,
                panel.Width, panel.Height, Color.White);

            GameStatus status = _model.Game.Status();
            int topY = _boardPanel.Y + 16;
            bool blackActive = !status.Over && _model.Game.Turn == Side.Black;
            bool redActive = !status.Over && _model.Game.Turn == Side.Red;

            Vector2 bs = _small.MeasureString("黑方");
            float edgeX = _boardPanel.X + 20;
            PutLabel(_blackChipLabel, "黑方", edgeX + 15, topY + 8, bs.X + 4, _small.LineSpacing,
                blackActive ? UiTheme.Text : UiTheme.Muted);
            Put(_blackChipDot, _disc, edgeX + 4, topY + 15, 8, 8,
                new Color(37, 32, 27, blackActive ? 255 : 102));

            Vector2 rs = _small.MeasureString("红方");
            edgeX = _boardPanel.Right - 20;
            PutLabel(_redChipLabel, "红方", edgeX - rs.X - 15, topY + 8, rs.X + 4, _small.LineSpacing,
                redActive ? UiTheme.Text : UiTheme.Muted);
            Put(_redChipDot, _disc, edgeX - 4, topY + 15, 8, 8,
                new Color(UiTheme.Red.R, UiTheme.Red.G, UiTheme.Red.B, redActive ? (byte)255 : (byte)102));

            string turnText = status.Over ? "对局结束"
                : _model.Thinking ? "引擎思考中"
                : (_model.Game.Turn == Side.Red ? "红方行棋" : "黑方行棋");
            Vector2 turnSize = _small.MeasureString(turnText);
            float tw = (int)(turnSize.X + 28);
            float tx = _boardPanel.X + _boardPanel.Width / 2f - tw / 2f;
            float ty = topY + 2;
            PutRect(_turnPillBg, UiTheme.RoundTexture(_gd, (int)tw, 28, 14, UiTheme.Panel, UiTheme.Line),
                tx, ty, tw, 28, Color.White);
            PutLabel(_turnPillLabel, turnText, tx, ty, tw, 28, UiTheme.Muted);
        }

        private Vector2 SquarePoint(Square square)
        {
            int df = _model.Flipped ? 8 - square.File : square.File;
            int dr = _model.Flipped ? square.Rank : 9 - square.Rank;
            return new Vector2(
                _boardRect.X + (GridOrigin + df * GridStep) * _scale + _boardShake.X,
                _boardRect.Y + (GridOrigin + dr * GridStep) * _scale + _boardShake.Y);
        }

        private void TickBoard()
        {
            float bx = _boardRect.X + _boardShake.X;
            float by = _boardRect.Y + _boardShake.Y;
            int bw = _boardRect.Width, bh = _boardRect.Height;

            Texture2D shadow = UiTheme.ShadowTexture(_gd, bw, bh, 6);
            Put(_boardShadow, shadow, bx - 20f + shadow.Width * 0.5f, by - 8f + shadow.Height * 0.5f,
                shadow.Width, shadow.Height, Color.White);
            Put(_boardImg, _assets.Board, bx + bw * 0.5f, by + bh * 0.5f, bw, bh, Color.White);

            MoveRecord? last = _model.Game.LastMove;
            if (last != null)
            {
                Vector2 from = SquarePoint(last.Move.From);
                Vector2 to = SquarePoint(last.Move.To);
                float msize = PieceSize * _scale;
                Put(_fromMarker, _assets.From, from.X, from.Y, msize, msize, Color.White);
                Put(_toMarker, _assets.To, to.X, to.Y, msize, msize, Color.White);
            }
            else
            {
                _fromMarker.activeSelf = false;
                _toMarker.activeSelf = false;
            }

            TickPieces();
            TickVictim();
            TickMovePiece();
            TickHalo(last);
            TickMoveMarks();
            TickCheckFx();
        }

        private void TickSelectShadow()
        {
            Square? selected = _model.Selected;
            float lift = _selectLift;
            if (!selected.HasValue || lift <= 0.001f)
            {
                _selectShadow.activeSelf = false;
                return;
            }
            Vector2 sc = SquarePoint(selected.Value) + new Vector2(1.5f, 5.5f) * _scale;
            float r = PieceSize * 0.68f * _scale;
            Put(_selectShadow, _glow, sc.X, sc.Y, r * 2f, r * 2f, new Color(0, 0, 0, (int)MathF.Round(70f * lift)));
        }

        private void TickPieces()
        {
            for (int rank = 0; rank < 10; rank++)
                for (int file = 0; file < 9; file++)
                    TickOnePiece(rank, file);
            TickSelectShadow();
        }

        private void TickOnePiece(int rank, int file)
        {
            KImage img = _pieces[rank, file];
            Piece? piece = _model.Game.Position.Board[rank, file];
            if (!piece.HasValue) { img.activeSelf = false; return; }
            Square sq = new Square(file, rank);
            if (_moveAnimRecord != null && _moveAnimRecord.Move.To == sq) { img.activeSelf = false; return; }
            if (!PiecePose(sq, file, rank, out Vector2 center, out float scaleMul, out float rotation, out float alpha))
            { img.activeSelf = false; return; }
            float d = PieceSize * _scale * scaleMul;
            Color tint = new Color(255, 255, 255, (int)MathF.Round(Math.Clamp(alpha, 0f, 1f) * 255f));
            Put(img, _assets.Piece(piece.Value.Side, piece.Value.Type), center.X, center.Y, d, d, tint);
            img.LocalRotation = rotation;
        }

        private bool PiecePose(Square sq, int file, int rank, out Vector2 center, out float scaleMul,
            out float rotation, out float alpha)
        {
            center = SquarePoint(sq);
            scaleMul = 1f;
            rotation = 0f;
            alpha = 1f;
            if (_introActive && !IntroPose(file, rank, ref center, ref scaleMul, ref rotation, ref alpha)) return false;
            Square? sel = _model.Selected;
            if (sel.HasValue && sel.Value == sq) SelectPose(ref center, ref scaleMul);
            LandingPose(sq, ref scaleMul);
            FlinchPose(sq, ref center, ref rotation, ref scaleMul);
            return true;
        }

        private bool IntroPose(int file, int rank, ref Vector2 center, ref float scaleMul, ref float rotation, ref float alpha)
        {
            float age = _now - _introStart;
            float delay = 0.30f * (MathF.Abs(file - 4) / 4f * 0.55f + MathF.Abs(rank - 4.5f) / 4.5f * 0.45f);
            float tt = Math.Clamp((age - delay) / 0.50f, 0f, 1f);
            if (tt <= 0f) return false;
            const float back = 1.70158f;
            float u = tt - 1f;
            float ease = 1f + (back + 1f) * u * u * u + back * u * u;
            center.Y -= (1f - ease) * GridStep * 2.0f * _scale;
            center.X += (1f - ease) * (file - 4) * 6f * _scale;
            scaleMul *= 0.58f + 0.42f * ease;
            rotation = (1f - ease) * (((file + rank) % 2 == 0) ? 1f : -1f) * 0.55f;
            alpha = Math.Clamp(tt * 3f, 0f, 1f);
            return true;
        }

        private void SelectPose(ref Vector2 center, ref float scaleMul)
        {
            float pressAge = _now - _selectPressStart;
            float press = pressAge >= 0f && pressAge < SelectPressSeconds
                ? MathF.Sin(pressAge / SelectPressSeconds * MathF.PI) : 0f;
            float lift = _selectLift;
            scaleMul *= 1f + SelectLiftScale * lift + 0.05f * press;
            center.Y -= (SelectRise * lift + 2f * press) * _scale;
        }

        private void LandingPose(Square sq, ref float scaleMul)
        {
            if (_landRecord == null || _landRecord.Move.To != sq) return;
            bool strong = _landRecord.Captured.HasValue || _checkMateFx;
            float dur = strong ? LandStrongSeconds : LandBounceSeconds;
            float t = (_now - _landStart) / dur;
            if (t < 0f || t >= 1f) return;
            float wave = -(1f - t) * MathF.Cos(t * MathF.PI * 3f);
            scaleMul *= 1f + _landStrength * wave;
        }

        private void FlinchPose(Square sq, ref Vector2 center, ref float rotation, ref float scaleMul)
        {
            if (!_checkKing.HasValue || _checkKing.Value != sq) return;
            float age = _now - _checkStart;
            if (age < 0f || age >= CheckFlinchSeconds) return;
            float k = 1f - age / CheckFlinchSeconds;
            float wobble = MathF.Sin(age * 46f);
            center.X += wobble * 3.2f * _scale * k;
            rotation = wobble * 0.05f * k;
            scaleMul *= 1f - 0.035f * k;
        }

        private void TickVictim()
        {
            if (!_victimActive)
            {
                _victimShadow.activeSelf = false;
                _victimImg.activeSelf = false;
                return;
            }
            float s = Math.Clamp((_now - _victimStart) / VictimFlySeconds, 0f, 1f);
            Vector2 start = SquarePoint(_victimTo);
            Vector2 dir = start - SquarePoint(_victimFrom);
            float len = dir.Length();
            Vector2 unit = len > 0.01f ? dir / len : new Vector2(1f, 0f);
            Vector2 perp = new Vector2(-unit.Y, unit.X);
            float travel = 1.9f * GridStep * _scale * (1f - MathF.Pow(1f - s, 1.6f));
            float across = 0.35f * GridStep * _scale * s * s;
            float rise = 1.1f * GridStep * _scale * MathF.Sin(s * MathF.PI);
            Vector2 pos = start + unit * travel + perp * across + new Vector2(0f, -rise);
            float sr = PieceSize * 0.6f * _scale;
            Put(_victimShadow, _glow, pos.X + 1.5f * _scale, pos.Y + 6f * _scale, sr * 2f, sr * 2f,
                new Color(0, 0, 0, (int)MathF.Round(46f * (1f - s))));
            float spin = s * MathF.PI * 2.2f;
            float d = PieceSize * _scale * (1f - 0.15f * s);
            float alpha = Math.Clamp((1f - s) / 0.35f, 0f, 1f);
            Put(_victimImg, _assets.Piece(_victimPiece.Side, _victimPiece.Type), pos.X, pos.Y, d, d,
                new Color(255, 255, 255, (int)MathF.Round(alpha * 255f)));
            _victimImg.LocalRotation = spin;
        }

        private void TickMovePiece()
        {
            if (_moveAnimRecord == null)
            {
                _moveShadow.activeSelf = false;
                _moveImg.activeSelf = false;
                return;
            }
            MoveRecord record = _moveAnimRecord;
            float t = Math.Clamp((_now - _moveAnimStart) / MoveAnimSeconds, 0f, 1f);
            float e = 1f - (1f - t) * (1f - t);
            Vector2 from = SquarePoint(record.Move.From);
            Vector2 to = SquarePoint(record.Move.To);
            Vector2 pos = from + (to - from) * e;
            float arc = MathF.Sin(t * MathF.PI);
            pos.Y -= 3.5f * _scale * arc;
            float sr = PieceSize * 0.64f * _scale;
            Put(_moveShadow, _glow, pos.X + 1.5f * _scale, pos.Y + 6f * _scale, sr * 2f, sr * 2f,
                new Color(0, 0, 0, (int)MathF.Round(52f + 36f * arc)));
            float d = PieceSize * _scale * (1f + 0.08f * arc);
            Put(_moveImg, _assets.Piece(record.Piece.Side, record.Piece.Type), pos.X, pos.Y, d, d, Color.White);
            _moveImg.LocalRotation = 0f;
        }

        private void TickHalo(MoveRecord? last)
        {
            if (_moveAnimRecord != null || last == null)
            {
                _halo.activeSelf = false;
                return;
            }
            Vector2 c = SquarePoint(last.Move.To);
            float u = PieceSize * HaloScale * _scale / 100f;
            float spin = (_now % HaloSpinSeconds) / HaloSpinSeconds * MathF.PI * 2f;
            Put(_halo, _haloTex, c.X, c.Y, 100f * u, 100f * u, Color.White);
            _halo.LocalRotation = spin;
        }

        private void TickMoveMarks()
        {
            Square? sel = _model.Selected;
            if (sel.HasValue)
            {
                Vector2 c = SquarePoint(sel.Value);
                float size = PieceSize * _scale;
                Put(_selMarker, _assets.Selection, c.X, c.Y, size, size, Color.White);
            }
            else _selMarker.activeSelf = false;

            IReadOnlyList<Move> targets = _model.LegalTargets;
            float ts = GridStep * _scale;
            int count = Math.Min(targets.Count, PathMarkPool);
            for (int i = 0; i < PathMarkPool; i++)
            {
                if (i >= count) { _pathMarks[i].activeSelf = false; continue; }
                Vector2 c = SquarePoint(targets[i].To);
                Put(_pathMarks[i], _assets.PathGo, c.X, c.Y, ts, ts, Color.White);
            }
            TickHint();
            TickFocusRing();
        }

        private void TickHint()
        {
            Move? hint = _model.HintMove;
            if (!hint.HasValue)
            {
                for (int i = 0; i < HintDashPool; i++) _hintDashes[i].activeSelf = false;
                _hintSel.activeSelf = false;
                _hintGo.activeSelf = false;
                return;
            }
            Vector2 a = SquarePoint(hint.Value.From);
            Vector2 b = SquarePoint(hint.Value.To);
            Vector2 d = b - a;
            float len = d.Length();
            float dash = 11f * _scale, gap = 8f * _scale, thickness = 5f * _scale;
            Color col = new Color(129, 166, 49, 210);
            float rot = len > 0.01f ? MathF.Atan2(d.Y, d.X) : 0f;
            Vector2 dir = len > 0.01f ? d / len : Vector2.Zero;
            int used = 0;
            if (len >= 1f)
            {
                for (float s = 0f; s < len && used < HintDashPool; s += dash + gap)
                {
                    float e = MathF.Min(s + dash, len);
                    Vector2 mid = a + dir * ((s + e) * 0.5f);
                    Put(_hintDashes[used], _white, mid.X, mid.Y, e - s, thickness, col);
                    _hintDashes[used].LocalRotation = rot;
                    used++;
                }
            }
            for (int i = used; i < HintDashPool; i++) _hintDashes[i].activeSelf = false;
            float ps = PieceSize * _scale;
            float gs = GridStep * 1.25f * _scale;
            Put(_hintSel, _assets.Selection, a.X, a.Y, ps, ps, Color.White);
            Put(_hintGo, _assets.PathGo, b.X, b.Y, gs, gs, Color.White);
        }

        private void TickFocusRing()
        {
            if (!_model.BoardFocused)
            {
                _focusRing.activeSelf = false;
                return;
            }
            Vector2 c = SquarePoint(_model.FocusSquare);
            float half = GridStep * 0.52f * _scale / 0.93f;
            Put(_focusRing, _ringTex, c.X, c.Y, half * 2f, half * 2f, new Color(96, 58, 25, 120));
            _focusRing.LocalRotation = 0f;
        }

        private void HideCheckFx()
        {
            _checkGlow.activeSelf = false;
            _checkRing.activeSelf = false;
            _checkPulseGlow.activeSelf = false;
            _checkPulseRing.activeSelf = false;
            _mateGlow.activeSelf = false;
            _mateRing1.activeSelf = false;
            _mateRing2.activeSelf = false;
        }

        private void TickCheckFx()
        {
            GameStatus status = _model.Game.Status();
            bool mate = status.Over && status.Reason == GameReason.Checkmate;
            if (!status.InCheck && !mate) { HideCheckFx(); return; }
            Square? king = BoardTools.FindKing(_model.Game.Position.Board, _model.Game.Turn);
            if (!king.HasValue) { HideCheckFx(); return; }
            Vector2 c = SquarePoint(king.Value);

            float breathe = 0.5f + 0.5f * MathF.Sin(_now * 7.5f);
            float gr = GridStep * (0.68f + 0.05f * breathe) * _scale;
            Put(_checkGlow, _glow, c.X, c.Y, gr * 2f, gr * 2f,
                new Color(169, 46, 36, (int)MathF.Round(140f + 70f * breathe)));
            float rHalf = GridStep * 0.50f * _scale / 0.93f;
            Put(_checkRing, _ringTex, c.X, c.Y, rHalf * 2f, rHalf * 2f,
                new Color(169, 46, 36, (int)MathF.Round(180f + 50f * breathe)));
            _checkRing.LocalRotation = 0f;
            TickCheckPulse(c);
            TickMateFlash(c, mate);
        }

        private void TickCheckPulse(Vector2 c)
        {
            float age = _now - _checkStart;
            if (age < 0f || age >= CheckPulseSeconds)
            {
                _checkPulseGlow.activeSelf = false;
                _checkPulseRing.activeSelf = false;
                return;
            }
            float k = age / CheckPulseSeconds;
            float radius = GridStep * (0.45f + 0.85f * k) * _scale;
            float a = (1f - k) * (1f - k);
            Put(_checkPulseGlow, _glow, c.X, c.Y, radius * 2f, radius * 2f,
                new Color(200, 52, 40, (int)MathF.Round(a * 130f)));
            float half = radius / 0.93f;
            Put(_checkPulseRing, _ringTex, c.X, c.Y, half * 2f, half * 2f,
                new Color(190, 48, 38, (int)MathF.Round(a * 210f)));
            _checkPulseRing.LocalRotation = 0f;
        }

        private void TickMateFlash(Vector2 c, bool mate)
        {
            float mage = _now - _mateStart;
            if (!mate || !_checkMateFx || mage < 0f || mage >= MateFlashSeconds)
            {
                _mateGlow.activeSelf = false;
                _mateRing1.activeSelf = false;
                _mateRing2.activeSelf = false;
                return;
            }
            float k = mage / MateFlashSeconds;
            float flash = (1f - k) * (1f - k);
            float gr = GridStep * (0.9f + 1.1f * k) * _scale;
            Put(_mateGlow, _glow, c.X, c.Y, gr * 2f, gr * 2f,
                new Color(214, 164, 93, (int)MathF.Round(flash * 190f)));
            SetMateRing(_mateRing1, c, Math.Clamp(k * 1.25f, 0f, 1f));
            SetMateRing(_mateRing2, c, Math.Clamp(k * 1.25f - 0.18f, 0f, 1f));
        }

        private void SetMateRing(KImage ring, Vector2 c, float kk)
        {
            if (kk <= 0f) { ring.activeSelf = false; return; }
            float radius = GridStep * (0.55f + 1.55f * kk) * _scale;
            float half = radius / 0.93f;
            float a = (1f - kk) * (1f - kk);
            Put(ring, _ringTex, c.X, c.Y, half * 2f, half * 2f, new Color(214, 164, 93, (int)MathF.Round(a * 220f)));
            ring.LocalRotation = 0f;
        }

        private void TickStatusBar()
        {
            int fy = _boardRect.Bottom + 14;
            GameStatus status = _model.Game.Status();
            Color dot = _model.Thinking ? UiTheme.Gold
                : status.Over ? (status.Result == GameResult.Draw ? UiTheme.Muted : UiTheme.Red)
                : status.InCheck ? UiTheme.Red : UiTheme.Green;
            float dcx = _boardPanel.X + 20;
            float dcy = fy + 16;
            Put(_statusGlow, _disc, dcx, dcy, 15, 15, new Color(dot.R, dot.G, dot.B, (byte)34));
            Put(_statusDot, _disc, dcx, dcy, 7, 7, dot);
            PutLabel(_statusLabel, StatusText(), _boardPanel.X + 32, fy + 9,
                MathF.Max(80f, _boardPanel.Width - 240f), _small.LineSpacing, UiTheme.Muted);

            int bx = _boardPanel.Right - 16 - 3 * 66;
            _ui.PlaceUndo(new Rectangle(bx, fy, 62, 32));
            _ui.PlaceHint(new Rectangle(bx + 68, fy, 62, 32));
            _ui.PlaceFlip(new Rectangle(bx + 136, fy, 62, 32));
        }

        private string StatusText()
        {
            GameStatus status = _model.Game.Status();
            if (_model.Thinking)
            {
                string depth = _model.LatestInfo?.Depth != null ? $" · 深度 {_model.LatestInfo.Depth}" : string.Empty;
                return "引擎思考中" + depth;
            }
            if (status.Over) return MatchModel.ResultSentence(status);
            if (status.InCheck) return (_model.Game.Turn == Side.Red ? "红方" : "黑方") + "被将军";
            return _model.Game.LastMove != null
                ? "上一步 " + _model.Game.LastMove.Notation
                : "红方先行，点击棋子开始";
        }

        private void TickSidebar(int vw, int vh)
        {
            const int h1 = 265, h2 = 350, h3 = 168, h4 = 168;
            if (_veryNarrow)
            {
                TickGamePanel(new Rectangle(_sidebar.X, _sidebar.Y, _sidebar.Width, h1));
                TickEnginePanel(new Rectangle(_sidebar.X, _sidebar.Y + h1 + Gap, _sidebar.Width, h2));
                TickAnalysisPanel(new Rectangle(_sidebar.X, _sidebar.Y + h1 + h2 + Gap * 2, _sidebar.Width, h3));
                TickMovesPanel(new Rectangle(_sidebar.X, _sidebar.Y + h1 + h2 + h3 + Gap * 3, _sidebar.Width, h4));
                return;
            }
            if (_narrow)
            {
                int colW = (_sidebar.Width - Gap) / 2;
                int leftX = _sidebar.X, rightX = _sidebar.X + colW + Gap;
                TickGamePanel(new Rectangle(leftX, _sidebar.Y, colW, h1));
                TickAnalysisPanel(new Rectangle(leftX, _sidebar.Y + h1 + Gap, colW, h3));
                TickEnginePanel(new Rectangle(rightX, _sidebar.Y, colW, h2));
                TickMovesPanel(new Rectangle(_sidebar.X, _sidebar.Y + h1 + h3 + Gap * 2, _sidebar.Width, h4));
                return;
            }
            TickGamePanel(new Rectangle(_sidebar.X, _sidebar.Y, _sidebar.Width, h1));
            TickEnginePanel(new Rectangle(_sidebar.X, _sidebar.Y + h1 + Gap, _sidebar.Width, h2));
            TickAnalysisPanel(new Rectangle(_sidebar.X, _sidebar.Y + h1 + h2 + Gap * 2, _sidebar.Width, h3));
            TickMovesPanel(new Rectangle(_sidebar.X, _sidebar.Y + h1 + h2 + h3 + Gap * 3, _sidebar.Width, h4));
        }

        private void TickPanelBase(KImage bg, KLabel title, KImage? badgeBg, KLabel? badgeLabel,
            Rectangle rect, string titleText, string? badge, bool resultBadge = false)
        {
            Texture2D panel = UiTheme.PanelTexture(_gd, rect.Width, rect.Height, 18);
            Put(bg, panel, rect.X - UiTheme.ShadowPadX + panel.Width * 0.5f,
                rect.Y - UiTheme.ShadowPadTop + panel.Height * 0.5f, panel.Width, panel.Height, Color.White);
            PutLabel(title, titleText, rect.X + 16, rect.Y + 15, rect.Width - 80, _heading.LineSpacing, UiTheme.Text);
            if (string.IsNullOrEmpty(badge) || badgeBg == null || badgeLabel == null)
            {
                if (badgeBg != null) badgeBg.activeSelf = false;
                if (badgeLabel != null) badgeLabel.activeSelf = false;
                return;
            }
            Vector2 size = _small.MeasureString(badge);
            float bw = (int)size.X + 18;
            float bx = rect.Right - 16 - bw;
            float by = rect.Y + 12;
            Color border = resultBadge ? new Color(169, 46, 36, 70) : UiTheme.Line;
            PutRect(badgeBg, UiTheme.RoundTexture(_gd, (int)bw, 23, 11, new Color(255, 250, 240, 0), border),
                bx, by, bw, 23, Color.White);
            PutLabel(badgeLabel, badge, bx, by, bw, 23, resultBadge ? UiTheme.Red : UiTheme.Muted);
        }

        private void TickGamePanel(Rectangle rect)
        {
            int rounds = Math.Max(0, _model.Game.History.Count / 2);
            TickPanelBase(_gpBg, _gpTitle, _gpBadgeBg, _gpBadgeLabel, rect, "对局", rounds + " 回合");
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 50;
            PutLabel(_gpDiffLabel, "难度", x, y, w, _small.LineSpacing, UiTheme.Muted);
            y += 19;
            _ui.PlaceDifficulty(new Rectangle(x, y, w, 38));
            y += 52;
            PutLabel(_gpSideLabel, "执子", x, y, w, _small.LineSpacing, UiTheme.Muted);
            y += 19;
            PutRect(_gpSegBg, UiTheme.RoundTexture(_gd, w, 38, 10, new Color(120, 90, 58, 16), UiTheme.Line),
                x, y, w, 38, Color.White);
            int redW = (w - 6) / 2;
            Rectangle redRect = new Rectangle(x + 3, y + 3, redW, 32);
            Rectangle blackRect = new Rectangle(redRect.Right, y + 3, w - 6 - redW, 32);
            _ui.PlaceSideButtons(redRect, blackRect);
            y += 52;
            _ui.PlaceNewGame(new Rectangle(x, y, w, 42));
        }

        private void TickEnginePanel(Rectangle rect)
        {
            string badge = _model.EngineBuild.HasValue ? Caps.BuildLabel(_model.EngineBuild.Value) : "加载中";
            TickPanelBase(_epBg, _epTitle, _epBadgeBg, _epBadgeLabel, rect, "引擎", badge);
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 50;

            PutLabel(_epVariantLabel, "网络", x, y, w, _small.LineSpacing, UiTheme.Muted);
            y += 19;
            _ui.PlaceVariant(new Rectangle(x, y, w, 38));
            y += 52;
            PutLabel(_epBuildLabel, "构建", x, y, w, _small.LineSpacing, UiTheme.Muted);
            y += 19;
            _ui.PlaceBuild(new Rectangle(x, y, w, 38));
            y += 52;

            string note1 = "切换网络或构建会重新初始化引擎；网络与构建是一套的，不能混用。";
            int lines1 = WrappedLineCount(_tiny, note1, w, 3);
            PutWrapped(_epNote1, note1, x, y, w, lines1);
            y += lines1 * 16 + 8;

            ReadyInfo? info = _model.EngineInfo;
            string[] names = { "构建", "线程", "置换表", "NNUE" };
            string[] values =
            {
                info != null ? Caps.BuildLabel(info.Build) : "—",
                info != null ? info.Threads + " 线程" : "—",
                info != null ? info.HashMB + " MB" : "—",
                info != null ? MatchModel.FormatBytes(info.NetBytes) : "—",
            };
            for (int i = 0; i < 4; i++)
            {
                PutLabel(_epStatNames[i], names[i], x, y, w * 0.5f, _tiny.LineSpacing, UiTheme.Muted);
                PutLabel(_epStatValues[i], values[i], x, y - 1, w, _small.LineSpacing, UiTheme.Text);
                PutRect(_epStatLines[i], _white, x, y + 15, w, 1, UiTheme.Line);
                y += 21;
            }
            string note2 = "首次加载需要下载 NNUE 权重，之后会优先从缓存读取。";
            int lines2 = WrappedLineCount(_tiny, note2, w, 2);
            PutWrapped(_epNote2, note2, x, y + 4, w, lines2);
        }

        private static int WrappedLineCount(IFont font, string text, float maxWidth, int maxLines)
        {
            int line = 0;
            int start = 0;
            while (start < text.Length && line < maxLines)
            {
                int end = start + 1;
                while (end < text.Length && font.MeasureString(text.Substring(start, end - start)).X <= maxWidth)
                    end++;
                if (end > start + 1) end--;
                start = end;
                line++;
            }
            return Math.Max(1, line);
        }

        private static void PutWrapped(KLabel label, string text, float x, float y, float w, int lines)
        {
            label.Text = text;
            label.Size = new Vector2(w, lines * 16f);
            label.WorldPosition = new Vector2(x, y);
            label.Color = UiTheme.Muted;
        }

        private void TickAnalysisPanel(Rectangle rect)
        {
            TickPanelBase(_apBg, _apTitle, null, null, rect, "分析", null);
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 48;
            _ui.PlaceAnalysis(new Rectangle(rect.Right - 16 - 44, rect.Y + 14, 44, 24));

            AnalysisInfo? primary = _analysisSlots.Count > 0 ? _analysisSlots[0].Info : null;
            PutLabel(_apScore, primary != null ? MatchModel.FormatScore(primary) : "--",
                x, y, 120, _eval.LineSpacing, UiTheme.Text);
            string meta = primary == null
                ? (_model.EngineReady ? "等待分析" : "引擎加载中")
                : (primary.Depth.HasValue ? "深度 " + primary.Depth : "分析中")
                  + (primary.Nps.HasValue ? " · " + MatchModel.FormatNps(primary.Nps.Value) : "");
            PutLabel(_apMeta, meta, x + 98, y + 15, MathF.Max(40f, w - 98f), _tiny.LineSpacing, UiTheme.Muted);
            y += 42;

            if (primary == null)
            {
                PutLabel(_apEmpty, "开启分析后显示引擎主变。", x, y, w, _small.LineSpacing, UiTheme.Muted);
                _apEmpty.activeSelf = true;
                for (int i = 0; i < 2; i++) SetAnalysisRow(i, false);
                return;
            }
            _apEmpty.activeSelf = false;
            int row = 0;
            for (int i = 0; i < _analysisSlots.Count; i++)
            {
                if (row >= 2 || y > rect.Bottom - 20) break;
                AnalysisSlot slot = _analysisSlots[i];
                PutRect(_apRowLines[row], _white, x, y - 3, w, 1, UiTheme.Line);
                PutLabel(_apRowRank[row], slot.Multipv.ToString(), x, y, 16, _tiny.LineSpacing, UiTheme.Gold);
                PutLabel(_apRowScore[row], MatchModel.FormatScore(slot.Info), x + 16, y, 56, _tiny.LineSpacing, UiTheme.Red);
                string pvText = Ellipsize(_tiny, string.IsNullOrEmpty(slot.PvText) ? "计算中…" : slot.PvText, w - 72);
                PutLabel(_apRowPv[row], pvText, x + 72, y, MathF.Max(1f, w - 72), _tiny.LineSpacing, UiTheme.Muted);
                SetAnalysisRow(row, true);
                y += 20;
                row++;
            }
            for (int i = row; i < 2; i++) SetAnalysisRow(i, false);
        }

        private void SetAnalysisRow(int i, bool active)
        {
            _apRowLines[i].activeSelf = active;
            _apRowRank[i].activeSelf = active;
            _apRowScore[i].activeSelf = active;
            _apRowPv[i].activeSelf = active;
        }

        private static string Ellipsize(IFont font, string text, float maxWidth)
        {
            if (font.MeasureString(text).X <= maxWidth) return text;
            string dots = "…";
            int len = text.Length;
            while (len > 0 && font.MeasureString(text.Substring(0, len) + dots).X > maxWidth) len--;
            return text.Substring(0, len) + dots;
        }

        private void TickMovesPanel(Rectangle rect)
        {
            GameStatus status = _model.Game.Status();
            TickPanelBase(_mpBg, _mpTitle, _mpBadgeBg, _mpBadgeLabel, rect, "棋谱",
                status.Over ? MatchModel.ResultSentence(status) : null, resultBadge: status.Over);
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 50;
            IReadOnlyList<MoveRecord> history = _model.Game.History;
            if (history.Count == 0)
            {
                PutLabel(_mpEmpty, "尚未行棋", x, y, w, _small.LineSpacing, UiTheme.Muted);
                _mpEmpty.activeSelf = true;
                for (int i = 0; i < MoveRowCount; i++) SetMoveRow(i, false);
                return;
            }
            _mpEmpty.activeSelf = false;
            int maxRows = Math.Max(1, (rect.Bottom - 12 - y) / 24);
            int start = Math.Max(0, (history.Count + 1) / 2 - maxRows);
            float col2 = w * 0.45f + 20f;
            int row = 0;
            for (int i = start * 2; i < history.Count && row < MoveRowCount; i += 2)
            {
                PutLabel(_mpIndex[row], (i / 2 + 1).ToString(), x, y + 2, 28, _tiny.LineSpacing, UiTheme.Muted);
                PutLabel(_mpLeftNot[row], history[i].Notation, x + 28, y, 66, _small.LineSpacing, UiTheme.Text);
                PutLabel(_mpLeftUci[row], history[i].Ucci, x + 94, y + 2, col2 - 94, _tiny.LineSpacing, UiTheme.Muted);
                bool hasRight = i + 1 < history.Count;
                if (hasRight)
                {
                    PutLabel(_mpRightNot[row], history[i + 1].Notation, x + col2, y, 66, _small.LineSpacing, UiTheme.Text);
                    PutLabel(_mpRightUci[row], history[i + 1].Ucci, x + col2 + 66, y + 2,
                        w - col2 - 66, _tiny.LineSpacing, UiTheme.Muted);
                }
                PutRect(_mpLines[row], _white, x, y + 19, w, 1, UiTheme.Line);
                SetMoveRow(row, true);
                if (!hasRight)
                {
                    _mpRightNot[row].activeSelf = false;
                    _mpRightUci[row].activeSelf = false;
                }
                y += 24;
                row++;
            }
            for (int i = row; i < MoveRowCount; i++) SetMoveRow(i, false);
        }

        private void SetMoveRow(int i, bool active)
        {
            _mpLines[i].activeSelf = active;
            _mpIndex[i].activeSelf = active;
            _mpLeftNot[i].activeSelf = active;
            _mpLeftUci[i].activeSelf = active;
            _mpRightNot[i].activeSelf = active;
            _mpRightUci[i].activeSelf = active;
        }

        private void TickFooter(int vw, int vh)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            int y = Math.Max(_boardPanel.Bottom, _sidebar.Bottom) + 22;
            PutLabel(_footLeft, "Pikafish WebAssembly · 浏览器内推理，不发送棋局数据",
                pageX, y, pageW, _tiny.LineSpacing, UiTheme.Muted);
            PutLabel(_footRight, "项目源码 · 上游引擎 · AGPL-3.0 · 基准测试 · 项目文档",
                pageX, y, pageW, _tiny.LineSpacing, UiTheme.Muted);
        }

        public GamePageLayer(GameUiLayer ui, MatchModel match, GameAssets assets,
            Texture2D white, Texture2D disc, Texture2D glow)
        {
            _ui = ui;
            _root = ui.PageRoot;
            _model = match;
            _assets = assets;
            _gd = KSceneMgr.Game.GraphicsDevice;
            _white = white;
            _disc = disc;
            _glow = glow;
            _ringTex = UiTheme.RingTexture(_gd);
            _haloTex = UiTheme.HaloTexture(_gd);

            _body = new SpriteFont(12f, UiTheme.BodyFont);
            _small = new SpriteFont(11.5f, UiTheme.BodyFont);
            _tiny = new SpriteFont(10.5f, UiTheme.BodyFont);
            _heading = new SpriteFont(15f, UiTheme.DisplayFont, bold: true);
            _display = new SpriteFont(22f, UiTheme.DisplayFont, bold: true);
            _eval = new SpriteFont(27f, UiTheme.DisplayFont);
            _seal = new SpriteFont(27f, UiTheme.DisplayFont, bold: true);

            _bg = new KImage { Parent = _root, Sprite = new KSprite(_white), Pivot = Half };
            BuildTopbar();
            BuildBoard();
            BuildSidebar();
            _footLeft = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperLeft);
            _footRight = NewLabel(string.Empty, UiTheme.Muted, _tiny, TextAnchor.UpperRight);

            EventManager.Subscribe<SelectionChangedEvent>(OnSelectionChanged);
            EventManager.Subscribe<GameResetEvent>(OnGameReset);
            EventManager.Subscribe<MoveMadeEvent>(OnMoveMade);
            EventManager.Subscribe<AnalysisUpdatedEvent>(OnAnalysisUpdated);
            EventManager.Subscribe<AnalysisClearedEvent>(OnAnalysisCleared);
        }

        private void UpdateEffects()
        {
            float dt = MathF.Min(KTime.unscaledDeltaTime, 0.05f);
            float target = _model.Selected.HasValue ? 1f : 0f;
            _selectLift += (target - _selectLift) * MathF.Min(1f, dt * 16f);
            if (MathF.Abs(target - _selectLift) < 0.002f) _selectLift = target;

            if (_moveAnimRecord != null && _now - _moveAnimStart >= MoveAnimSeconds)
            {
                MoveRecord finished = _moveAnimRecord;
                _moveAnimRecord = null;
                BeginLandingFx(finished);
            }
            if (_victimActive && _now - _victimStart >= VictimFlySeconds) _victimActive = false;

            if (_shakeDuration > 0f && _now - _shakeStart < _shakeDuration)
            {
                float t = (_now - _shakeStart) / _shakeDuration;
                float amp = _shakeStrength * (1f - t) * (1f - t) * _scale;
                _boardShake = new Vector2(MathF.Sin(_now * 95f) * amp, MathF.Cos(_now * 71f) * amp * 0.65f);
            }
            else _boardShake = Vector2.Zero;
        }

        private void ResetEffects()
        {
            _moveStatus = null;
            _moveAnimRecord = null;
            _landRecord = null;
            _landStart = -10f;
            _landStrength = 0f;
            _victimActive = false;
            _checkKing = null;
            _checkStart = -10f;
            _checkMateFx = false;
            _mateStart = -10f;
            _shakeStart = -10f;
            _shakeStrength = 0f;
            _shakeDuration = 0f;
            _boardShake = Vector2.Zero;
        }

        private void BeginLandingFx(MoveRecord record)
        {
            _landRecord = record;
            _landStart = _now;
            _checkKing = null;
            _checkStart = -10f;
            _checkMateFx = false;
            _mateStart = -10f;

            bool mate = _moveStatus is { Over: true, Reason: GameReason.Checkmate };
            _landStrength = mate ? 0.16f : record.Captured.HasValue ? 0.12f : 0.07f;

            if (record.Captured.HasValue)
            {
                _victimActive = true;
                _victimPiece = record.Captured.Value;
                _victimFrom = record.Move.From;
                _victimTo = record.Move.To;
                _victimStart = _now;
            }
            if (record.Check)
            {
                _checkKing = BoardTools.FindKing(_model.Game.Position.Board, _model.Game.Turn);
                _checkStart = _now;
                if (mate)
                {
                    _checkMateFx = true;
                    _mateStart = _now;
                }
            }
            if (mate) StartShake(6f, 0.55f);
            else if (record.Captured.HasValue) StartShake(3.2f, 0.26f);
        }

        private void StartShake(float strength, float duration)
        {
            _shakeStart = _now;
            _shakeStrength = strength;
            _shakeDuration = duration;
        }

        public void Dispose()
        {
            EventManager.Unsubscribe<SelectionChangedEvent>(OnSelectionChanged);
            EventManager.Unsubscribe<GameResetEvent>(OnGameReset);
            EventManager.Unsubscribe<MoveMadeEvent>(OnMoveMade);
            EventManager.Unsubscribe<AnalysisUpdatedEvent>(OnAnalysisUpdated);
            EventManager.Unsubscribe<AnalysisClearedEvent>(OnAnalysisCleared);
            DisposeFont(_body);
            DisposeFont(_small);
            DisposeFont(_tiny);
            DisposeFont(_heading);
            DisposeFont(_display);
            DisposeFont(_eval);
            DisposeFont(_seal);
        }

        private static void DisposeFont(IFont? font) => (font as IDisposable)?.Dispose();

    }
}
