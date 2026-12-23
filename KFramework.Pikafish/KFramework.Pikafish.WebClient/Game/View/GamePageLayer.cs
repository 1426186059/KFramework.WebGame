using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 页面主体组件层：背景、顶栏、棋盘（底图/棋子/标记/走子吃子/光环/将军绝杀特效）、
    /// 侧栏四块面板、页脚全部用 KCanvas 下的 KImage / KLabel 组件节点构成，由 KCanvas 自动合批绘制。
    /// </summary>
    internal sealed class GamePageLayer : IDisposable
    {
        private readonly KWidget _root;
        private readonly MatchModel _model;
        private readonly GameUiLayer _ui;
        private readonly GameAssets _assets;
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
        private KLabel[] _mpRightNot = new KLabel[MoveRowCount];

        // ---- layout ----
        private bool _narrow;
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

        // ---- 动效状态（全部由 KTween / KTweenEx 驱动，Tick 中不再手写时间差与缓动）----
        private MoveRecord? _moveAnimRecord;
        private GameStatus? _moveStatus;
        private readonly List<AnalysisSlot> _analysisSlots = new List<AnalysisSlot>();
        private Square? _selectedSquare;
        private Square? _shadowSquare;
        private Square? _landedSquare;
        private Vector2 _boardShake;
        private KTween.Handle _shakeTween;
        // 三层棋子节点：_pieceSlots 负责布局定位；_pieceSelect 负责选中抬起/缩放；_pieces 负责棋子本体（入场/落子弹跳/将军颤动）。
        private readonly KWidget[,] _pieceSlots = new KWidget[10, 9];
        private readonly KWidget[,] _pieceSelect = new KWidget[10, 9];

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
            img.LocalPosition = new Vector2(cx, cy);
            img.Color = color;
            img.activeSelf = true;
        }

        private static void PutRect(KImage img, Texture2D tex, float x, float y, float w, float h, Color color)
            => Put(img, tex, x + w * 0.5f, y + h * 0.5f, w, h, color);

        private static void PutLabel(KLabel label, string text, float x, float y, float w, float h, Color color)
        {
            label.Text = text;
            label.Size = new Vector2(w, h);
            label.LocalPosition = new Vector2(x, y);
            label.Color = color;
        }

        private void BuildTopbar()
        {
            _sealImg = NewImage(_white);
            _sealLabel = NewLabel("象", new Color(251, 235, 209), _seal, TextAnchor.MiddleCenter);
            _titleLabel = NewLabel("Pikafish 象棋", UiTheme.Text, _display, TextAnchor.UpperLeft);
            _subLabel = NewLabel("人机对弈 · 浏览器内的中国象棋引擎", UiTheme.Muted, _small, TextAnchor.UpperLeft);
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
            _selectShadow.Color = new Color(0, 0, 0, 0);
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    KWidget slot = new KWidget
                    {
                        Parent = _root,
                        Pivot = Half,
                        activeSelf = false,
                    };
                    KWidget select = new KWidget
                    {
                        Parent = slot,
                        MinMaxAnchor = RectangleF.MinMax(0.5f, 0.5f, 0.5f, 0.5f),
                        Pivot = Half,
                        Size = Vector2.Zero,
                    };
                    KImage piece = new KImage
                    {
                        Parent = select,
                        Pivot = Half,
                        Sprite = new KSprite(_white),
                        activeSelf = true,
                    };
                    select.AnchorPosition = Vector2.Zero;
                    select.LocalPosition = Vector3.Zero;
                    piece.LocalPosition = Vector3.Zero;
                    _pieceSlots[rank, file] = slot;
                    _pieceSelect[rank, file] = select;
                    _pieces[rank, file] = piece;
                }
            }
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

        public void Tick(int viewW, int viewH)
        {
            float minScroll = MathF.Min(0f, viewH - _contentHeight - 16f);
            if (KInputMgr.ScrollDelta != 0)
                _scrollY = Math.Clamp(_scrollY - KInputMgr.ScrollDelta * 48f, minScroll, 0f);

            ComputeLayout(viewW, viewH);
            TickTopbar(viewW);
            TickBoardPanel();
            TickStatusBar();
            TickBoard();
            TickSidebar(viewW, viewH);
        }

        // ---------- 数据层领域事件（驱动走子/吃子/将军/分析缓存，不做历史差分轮询） ----------

        private void OnSelectionChanged(in SelectionChangedEvent evt)
        {
            Square? prev = _selectedSquare;
            _selectedSquare = evt.Selected;
            bool changed = prev.HasValue != evt.Selected.HasValue ||
                (prev.HasValue && evt.Selected.HasValue && prev.Value != evt.Selected.Value);
            if (prev.HasValue && changed)
                AnimateDeselect(prev.Value);
            if (evt.Selected.HasValue)
            {
                if (changed)
                    AnimateSelect(evt.Selected.Value);
                _shadowSquare = evt.Selected.Value;
                _selectShadow.activeSelf = true;
                KTween.Cancel(_selectShadow);
                KTweenEx.color(_selectShadow, new Color(0, 0, 0, 70), 0.16f);
            }
            else
            {
                KTween.Cancel(_selectShadow);
                KTweenEx.color(_selectShadow, new Color(0, 0, 0, 0), 0.14f)
                    .SetOnCompleteFunc(() =>
                    {
                        if (!_selectedSquare.HasValue)
                        {
                            _selectShadow.activeSelf = false;
                            _shadowSquare = null;
                        }
                    });
            }
        }

        private void AnimateSelect(Square sq)
        {
            if (sq.Rank < 0 || sq.Rank > 9 || sq.File < 0 || sq.File > 8) return;
            KWidget sel = _pieceSelect[sq.Rank, sq.File];
            KTween.Cancel(sel);
            KTweenEx.moveLocal(sel, new Vector2(0f, -SelectRise * _scale), 0.16f).SetEase(KTweenType.easeOutQuad);
            KTweenEx.scale(sel, Vector2.One * (1f + SelectLiftScale), 0.16f)
                .SetEase(KTweenType.easeOutBack);
        }

        private void AnimateDeselect(Square sq)
        {
            if (sq.Rank < 0 || sq.Rank > 9 || sq.File < 0 || sq.File > 8) return;
            KWidget sel = _pieceSelect[sq.Rank, sq.File];
            KTween.Cancel(sel);
            KTweenEx.moveLocal(sel, Vector2.Zero, 0.14f).SetEase(KTweenType.easeOutQuad);
            KTweenEx.scale(sel, Vector2.One, 0.14f).SetEase(KTweenType.easeOutQuad);
        }

        private void OnGameReset(in GameResetEvent evt)
        {
            ResetEffects();
        }

        private void OnMoveMade(in MoveMadeEvent evt)
        {
            MoveRecord record = evt.Record;
            _moveStatus = evt.Status;
            _moveAnimRecord = record;
            CancelLandingBounce();
            CancelPulseAndMate();
            StartMoveAnimation(record);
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
            const int SideW = SidebarWidth;
            const int SideTotalH = 196 + Gap + 280;
            const int RightMargin = 12;
            const int MinSidePanelW = 600;
            bool sideBySide = vw >= MinSidePanelW + 2 * (Gap + SideW + RightMargin);
            _narrow = !sideBySide;
            int oy = (int)_scrollY;

            int maxPanelH = Math.Max(320, vh - 86 - 24);
            int maxBoardH = Math.Max(200, maxPanelH - 132);
            int frameByH = (int)MathF.Floor(maxBoardH * (BoardLogicalWidth / BoardLogicalHeight)) + 20;
            int frameByW = sideBySide
                ? Math.Min(720, vw - 2 * (Gap + SideW + RightMargin) - 64)
                : Math.Min(720, Math.Max(140, vw - 24 - 64));
            int frameW = Math.Max(140, Math.Min(frameByW, frameByH));
            int boardW = frameW - 20;
            int boardH = (int)MathF.Round(boardW * (BoardLogicalHeight / BoardLogicalWidth));
            int panelW = frameW + 64;
            int panelH = 132 + boardH;

            // 棋盘面板水平居中；垂直方向让棋盘本体中心落在视口中心。
            int panelX = (vw - panelW) / 2;
            float yf = vh * 0.5f - (56f + boardH * 0.5f);
            if (yf < 84f) yf = 84f;
            if (yf + panelH > vh - 8f) yf = Math.Max(4f, vh - 8f - panelH);
            int baseY = (int)MathF.Round(yf);
            int panelY = baseY + oy;

            _boardPanel = new Rectangle(panelX, panelY, panelW, panelH);
            _mainY = panelY;
            int frameX = panelX + 32;
            int frameY = panelY + 46;
            _boardRect = new Rectangle(frameX + 10, frameY + 10, boardW, boardH);
            _scale = _boardRect.Width / BoardLogicalWidth;

            int sideX = sideBySide ? panelX + panelW + Gap : panelX;
            int sideW = sideBySide ? SideW : panelW;
            int sideY = baseY + (sideBySide ? 0 : panelH + Gap) + oy;
            _sidebar = new Rectangle(sideX, sideY, sideW, SideTotalH);
            _contentHeight = sideBySide
                ? Math.Max(baseY + panelH, baseY + SideTotalH) - 20
                : sideY + SideTotalH + 16;
        }

        private void TickTopbar(int vw)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            int oy = (int)_scrollY;

            UiTheme.PlaceSeal(_sealImg, pageX, 26 + oy, 46, 46, 12, Color.White);
            PutLabel(_sealLabel, "象", pageX, 26 + oy, 46, 46, new Color(251, 235, 209));
            PutLabel(_titleLabel, "Pikafish 象棋", pageX + 58, 28 + oy, 320, _display.LineSpacing, UiTheme.Text);
            string engineName = _model.EngineBuildLabel ?? _model.EngineKindLabel;
            PutLabel(_subLabel, "人机对弈 · 当前引擎：" + engineName, pageX + 59, 58 + oy, 520, _small.LineSpacing, UiTheme.Muted);
        }

        private void TickBoardPanel()
        {
            int bw = _boardPanel.Width, bh = _boardPanel.Height;
            UiTheme.PlacePanel(_boardPanelBg, _boardPanel.X, _boardPanel.Y, bw, bh, 18);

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
            PutRect(_turnPillBg, UiTheme.RoundTexture((int)tw, 28, 14, UiTheme.Panel, UiTheme.Line),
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

            UiTheme.PlaceShadow(_boardShadow, bx, by, bw, bh, 6, Color.White);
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
            TickHalo(last);
            TickMoveMarks();
            TickCheckFx();
        }

        private void TickSelectShadow()
        {
            if (!_shadowSquare.HasValue || !_selectShadow.activeSelf) return;
            Vector2 sc = SquarePoint(_shadowSquare.Value) + new Vector2(1.5f, 5.5f) * _scale;
            float r = PieceSize * 0.68f * _scale;
            if (!ReferenceEquals(_selectShadow.Sprite.Texture, _glow)) _selectShadow.Sprite = new KSprite(_glow);
            _selectShadow.Size = new Vector2(r * 2f, r * 2f);
            _selectShadow.LocalPosition = sc;
            // Color / activeSelf 由选中与取消选中的 KTweenEx.color 补间控制，这里不覆盖。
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
            KWidget slot = _pieceSlots[rank, file];
            Piece? piece = _model.Game.Position.Board[rank, file];
            if (!piece.HasValue) { slot.activeSelf = false; return; }
            Square sq = new Square(file, rank);
            if (_moveAnimRecord != null && _moveAnimRecord.Move.To == sq) { slot.activeSelf = false; return; }
            slot.activeSelf = true;
            slot.LocalPosition = SquarePoint(sq);
            float d = PieceSize * _scale;
            KImage img = _pieces[rank, file];
            Texture2D tex = _assets.Piece(piece.Value.Side, piece.Value.Type);
            if (!ReferenceEquals(img.Sprite.Texture, tex)) img.Sprite = new KSprite(tex);
            img.Size = new Vector2(d, d);
            // img 的 LocalPosition / LocalScale / LocalRotation / Color 归补间所有，布局不再覆盖。
        }

        /// <summary>开局棋子入场：按距中心距离错峰延迟，用 easeOutBack 从上方缩放/旋转落位（全部 KTweenEx 补间）。</summary>
        public void PlayIntro()
        {
            ResetAllPieceTransforms();
            float sc = _scale;
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    if (!_model.Game.Position.Board[rank, file].HasValue) continue;
                    KImage img = _pieces[rank, file];
                    float delay = 0.30f * (MathF.Abs(file - 4) / 4f * 0.55f + MathF.Abs(rank - 4.5f) / 4.5f * 0.45f);
                    Vector2 offset = new Vector2((file - 4) * 6f * sc, -GridStep * 2.0f * sc);
                    float dirSign = ((file + rank) % 2 == 0) ? 1f : -1f;
                    img.LocalPosition = offset;
                    img.LocalScale = Vector2.One * 0.58f;
                    img.LocalRotation = dirSign * 0.55f;
                    img.Color = new Color(255, 255, 255, 0);
                    KTweenEx.moveLocal(img, Vector2.Zero, 0.50f).SetDelay(delay).SetEase(KTweenType.easeOutBack);
                    KTweenEx.scale(img, Vector2.One, 0.50f).SetDelay(delay).SetEase(KTweenType.easeOutBack);
                    KTweenEx.rotateAroundLocal(img, -dirSign * 0.55f, 0.50f).SetDelay(delay).SetEase(KTweenType.easeOutBack);
                    KTweenEx.color(img, Color.White, 0.17f).SetDelay(delay);
                }
            }
        }

        /// <summary>取消入场补间并把全部棋子复位（选择/落子弹跳/将军颤动一并取消）。</summary>
        public void CancelIntro()
        {
            ResetAllPieceTransforms();
        }

        /// <summary>走子动画：棋子沿“缓出 + 抛物线弧”路径移动（KTweenEx.moveLocal 路径补间）。</summary>
        private void StartMoveAnimation(MoveRecord record)
        {
            KTween.Cancel(_moveImg);
            KTween.Cancel(_moveShadow);
            Vector2 from = SquarePoint(record.Move.From);
            Vector2 to = SquarePoint(record.Move.To);
            float sc = _scale;
            const int Samples = 12;
            Vector2[] path = new Vector2[Samples + 1];
            Vector2[] shadowPath = new Vector2[Samples + 1];
            for (int i = 0; i <= Samples; i++)
            {
                float t = i / (float)Samples;
                float e = 1f - (1f - t) * (1f - t);
                float arc = MathF.Sin(t * MathF.PI);
                Vector2 pos = from + (to - from) * e;
                pos.Y -= 3.5f * sc * arc;
                path[i] = pos;
                shadowPath[i] = pos + new Vector2(1.5f * sc, 6f * sc);
            }

            float d = PieceSize * sc;
            _moveImg.Sprite = new KSprite(_assets.Piece(record.Piece.Side, record.Piece.Type));
            _moveImg.Size = new Vector2(d, d);
            _moveImg.LocalPosition = path[0];
            _moveImg.LocalRotation = 0f;
            _moveImg.LocalScale = Vector2.One;
            _moveImg.Color = Color.White;
            _moveImg.activeSelf = true;

            float sr = PieceSize * 0.64f * sc;
            _moveShadow.Sprite = new KSprite(_glow);
            _moveShadow.Size = new Vector2(sr * 2f, sr * 2f);
            _moveShadow.LocalPosition = shadowPath[0];
            _moveShadow.LocalRotation = 0f;
            _moveShadow.LocalScale = Vector2.One;
            _moveShadow.Color = new Color(0, 0, 0, 52);
            _moveShadow.activeSelf = true;

            KTweenEx.moveLocal(_moveImg, path, MoveAnimSeconds).SetOnCompleteFunc(FinishMoveAnimation);
            KTweenEx.moveLocal(_moveShadow, shadowPath, MoveAnimSeconds);
            KTweenEx.color(_moveShadow, new Color(0, 0, 0, 88), MoveAnimSeconds);
        }

        private void FinishMoveAnimation()
        {
            if (_moveAnimRecord == null) return;
            MoveRecord finished = _moveAnimRecord;
            _moveAnimRecord = null;
            _moveImg.activeSelf = false;
            _moveShadow.activeSelf = false;
            BeginLandingFx(finished);
        }

        private void TickHalo(MoveRecord? last)
        {
            if (_moveAnimRecord != null || last == null)
            {
                _halo.activeSelf = false;
                return;
            }
            Vector2 c = SquarePoint(last.Move.To);
            float s = PieceSize * HaloScale * _scale;
            Put(_halo, _haloTex, c.X, c.Y, s, s, Color.White);
            // 旋转由 StartIdleAnimations 中的 KTweenEx.rotateAroundLocal 循环补间驱动。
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
            if (!_checkGlow.activeSelf && !_checkRing.activeSelf && !_checkPulseGlow.activeSelf
                && !_checkPulseRing.activeSelf && !_mateGlow.activeSelf && !_mateRing1.activeSelf && !_mateRing2.activeSelf)
                return;
            _checkGlow.activeSelf = false;
            _checkRing.activeSelf = false;
            _checkPulseGlow.activeSelf = false;
            _checkPulseRing.activeSelf = false;
            _mateGlow.activeSelf = false;
            _mateRing1.activeSelf = false;
            _mateRing2.activeSelf = false;
            KTween.Cancel(_checkPulseGlow);
            KTween.Cancel(_checkPulseRing);
            KTween.Cancel(_mateGlow);
            KTween.Cancel(_mateRing1);
            KTween.Cancel(_mateRing2);
        }

        private void TickCheckFx()
        {
            GameStatus status = _model.Game.Status();
            bool mate = status.Over && status.Reason == GameReason.Checkmate;
            if (!status.InCheck && !mate) { HideCheckFx(); return; }
            Square? king = BoardTools.FindKing(_model.Game.Position.Board, _model.Game.Turn);
            if (!king.HasValue) { HideCheckFx(); return; }
            Vector2 c = SquarePoint(king.Value);

            // 呼吸缩放由 StartIdleAnimations 中 KTweenEx.scale 的 ping-pong 循环补间驱动：
            // 基础尺寸取 breathe=0 对应值，LocalScale 在 1 → 1.0735 间往返即对应 0.68 → 0.73 的半径变化。
            float gr = GridStep * 0.68f * 2f * _scale;
            Put(_checkGlow, _glow, c.X, c.Y, gr, gr, new Color(169, 46, 36, 175));
            float rHalf = GridStep * 0.50f * _scale / 0.93f;
            Put(_checkRing, _ringTex, c.X, c.Y, rHalf * 2f, rHalf * 2f, new Color(169, 46, 36, 205));
            _checkRing.LocalRotation = 0f;
            // 单次扩散脉冲（_checkPulse*）与将杀闪光（_mate*）在 StartCheckFx / StartMateFlash 中用
            // KTweenEx.scale + KTweenEx.color 启动，按各自时长自动隐藏，不再逐帧计算。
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

            const int BtnW = 52;
            const int BtnGap = 6;
            const int BtnCount = 4;
            int totalBtnW = BtnCount * BtnW + (BtnCount - 1) * BtnGap;
            int bx = _boardPanel.Right - 14 - totalBtnW;
            float labelX = _boardPanel.X + 32;
            float labelW = MathF.Max(40f, bx - 6f - labelX);
            PutLabel(_statusLabel, StatusText(), labelX, fy + 9, labelW, _small.LineSpacing, UiTheme.Muted);

            _ui.PlaceUndo(new Rectangle(bx, fy, BtnW, 32));
            _ui.PlaceHint(new Rectangle(bx + BtnW + BtnGap, fy, BtnW, 32));
            _ui.PlaceFlip(new Rectangle(bx + (BtnW + BtnGap) * 2, fy, BtnW, 32));
            _ui.PlaceSettings(new Rectangle(bx + (BtnW + BtnGap) * 3, fy, BtnW, 32));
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
            string baseText = _model.Game.LastMove != null
                ? "上一步 " + _model.Game.LastMove.Notation
                : "红方先行，点击棋子开始";
            if (_model.AnalysisOn && _model.LatestInfo != null)
                baseText += " · 评估 " + MatchModel.FormatScore(_model.LatestInfo);
            return baseText;
        }

        private void BuildRightSidebar()
        {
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
                _mpRightNot[i] = NewLabel(string.Empty, UiTheme.Text, _small, TextAnchor.UpperLeft);
            }
        }

        private void TickSidebar(int vw, int vh)
        {
            const int ah = 196, mh = 280;
            TickAnalysisPanel(new Rectangle(_sidebar.X, _sidebar.Y, _sidebar.Width, ah));
            TickMovesPanel(new Rectangle(_sidebar.X, _sidebar.Y + ah + Gap, _sidebar.Width, mh));
        }

        private void TickPanelBase(KImage bg, KLabel title, KImage? badgeBg, KLabel? badgeLabel,
            Rectangle rect, string titleText, string? badge, bool resultBadge = false)
        {
            UiTheme.PlacePanel(bg, rect.X, rect.Y, rect.Width, rect.Height, 18);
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
            PutRect(badgeBg, UiTheme.RoundTexture((int)bw, 23, 11, new Color(255, 250, 240, 0), border),
                bx, by, bw, 23, Color.White);
            PutLabel(badgeLabel, badge, bx, by, bw, 23, resultBadge ? UiTheme.Red : UiTheme.Muted);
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
            label.LocalPosition = new Vector2(x, y);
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
                MoveRecord leftMove = history[i];
                Color leftColor = leftMove.Piece.Side == Side.Red ? UiTheme.Red : UiTheme.Ink;
                string leftText = (leftMove.Piece.Side == _model.PlayerColor ? "己方: " : "敌方: ") + leftMove.Notation;
                PutLabel(_mpLeftNot[row], leftText, x + 28, y, (int)col2 - 28, _small.LineSpacing, leftColor);
                bool hasRight = i + 1 < history.Count;
                if (hasRight)
                {
                    MoveRecord rightMove = history[i + 1];
                    Color rightColor = rightMove.Piece.Side == Side.Red ? UiTheme.Red : UiTheme.Ink;
                    string rightText = (rightMove.Piece.Side == _model.PlayerColor ? "己方: " : "敌方: ") + rightMove.Notation;
                    PutLabel(_mpRightNot[row], rightText, x + (int)col2, y, w - (int)col2, _small.LineSpacing, rightColor);
                }
                PutRect(_mpLines[row], _white, x, y + 19, w, 1, UiTheme.Line);
                SetMoveRow(row, true);
                if (!hasRight)
                {
                    _mpRightNot[row].activeSelf = false;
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
            _mpRightNot[i].activeSelf = active;
        }

        public GamePageLayer(GameUiLayer ui, MatchModel match, GameAssets assets)
        {
            _ui = ui;
            _root = ui.PageRoot;
            _model = match;
            _assets = assets;
            _white = UiTheme.WhiteTexture();
            _disc = UiTheme.DiscTexture();
            _glow = UiTheme.GlowTexture();
            _ringTex = UiTheme.RingTexture();
            _haloTex = UiTheme.HaloTexture();

            _body = UiTheme.Font(12f, UiTheme.BodyFont);
            _small = UiTheme.Font(11.5f, UiTheme.BodyFont);
            _tiny = UiTheme.Font(10.5f, UiTheme.BodyFont);
            _heading = UiTheme.Font(15f, UiTheme.DisplayFont, bold: true);
            _display = UiTheme.Font(22f, UiTheme.DisplayFont, bold: true);
            _eval = UiTheme.Font(27f, UiTheme.DisplayFont);
            _seal = UiTheme.Font(27f, UiTheme.DisplayFont, bold: true);

            _bg = new KImage
            {
                Parent = _root,
                Sprite = new KSprite(UiTheme.BackgroundTexture()),
                AnchorPosition = Vector2.Zero,
                MinMaxAnchor = RectangleF.MinMax(0f, 0f, 1f, 1f),
                Pivot = Vector2.Zero,
                AnchorOffset = AnchorRectOffset.Zero,
            };
            BuildTopbar();
            BuildBoard();
            BuildRightSidebar();

            EventManager.Subscribe<SelectionChangedEvent>(OnSelectionChanged);
            EventManager.Subscribe<GameResetEvent>(OnGameReset);
            EventManager.Subscribe<MoveMadeEvent>(OnMoveMade);
            EventManager.Subscribe<AnalysisUpdatedEvent>(OnAnalysisUpdated);
            EventManager.Subscribe<AnalysisClearedEvent>(OnAnalysisCleared);

            StartIdleAnimations();
        }

        /// <summary>启动常驻循环动效：光环自转、将军光晕呼吸缩放（KTweenEx 循环补间）。</summary>
        private void StartIdleAnimations()
        {
            KTweenEx.rotateAroundLocal(_halo, MathF.PI * 2f, HaloSpinSeconds).SetLoop(-1);
            KTweenEx.scale(_checkGlow, new Vector2(1.0735f, 1.0735f), 0.42f)
                .SetEase(KTweenType.easeInOutSine).SetLoopPingPong(-1);
        }

        private void ResetEffects()
        {
            _moveStatus = null;
            _moveAnimRecord = null;
            KTween.Cancel(_moveImg);
            KTween.Cancel(_moveShadow);
            _moveImg.activeSelf = false;
            _moveShadow.activeSelf = false;

            KTween.Cancel(_victimImg);
            KTween.Cancel(_victimShadow);
            _victimImg.activeSelf = false;
            _victimShadow.activeSelf = false;

            _checkGlow.activeSelf = false;
            _checkRing.activeSelf = false;
            CancelPulseAndMate();

            KTween.Cancel(_selectShadow);
            _selectShadow.activeSelf = false;
            _selectShadow.Color = new Color(0, 0, 0, 0);
            _shadowSquare = null;
            _selectedSquare = null;

            _shakeTween.Cancel();
            _shakeTween = default;
            _boardShake = Vector2.Zero;

            _halo.activeSelf = false;
            ResetAllPieceTransforms();
        }

        /// <summary>取消所有棋子上的补间并复位到基准姿态（位置居中、缩放 1、无旋转、不透明白）。</summary>
        private void ResetAllPieceTransforms()
        {
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    KImage img = _pieces[rank, file];
                    KWidget sel = _pieceSelect[rank, file];
                    KTween.Cancel(img);
                    KTween.Cancel(sel);
                    img.LocalPosition = Vector3.Zero;
                    img.LocalScale = Vector2.One;
                    img.LocalRotation = 0f;
                    img.Color = Color.White;
                    sel.LocalPosition = Vector3.Zero;
                    sel.LocalScale = Vector2.One;
                }
            }
            _landedSquare = null;
        }

        /// <summary>取消上一枚落子棋子的落地弹跳并恢复基础缩放。</summary>
        private void CancelLandingBounce()
        {
            if (!_landedSquare.HasValue) return;
            Square sq = _landedSquare.Value;
            _landedSquare = null;
            if (sq.Rank < 0 || sq.Rank > 9 || sq.File < 0 || sq.File > 8) return;
            KImage img = _pieces[sq.Rank, sq.File];
            KTween.Cancel(img);
            img.LocalPosition = Vector3.Zero;
            img.LocalRotation = 0f;
            img.LocalScale = Vector2.One;
        }

        /// <summary>取消并隐藏一次性的将军脉冲与将杀闪光特效。</summary>
        private void CancelPulseAndMate()
        {
            _checkPulseGlow.activeSelf = false;
            _checkPulseRing.activeSelf = false;
            _mateGlow.activeSelf = false;
            _mateRing1.activeSelf = false;
            _mateRing2.activeSelf = false;
            KTween.Cancel(_checkPulseGlow);
            KTween.Cancel(_checkPulseRing);
            KTween.Cancel(_mateGlow);
            KTween.Cancel(_mateRing1);
            KTween.Cancel(_mateRing2);
        }

        private void BeginLandingFx(MoveRecord record)
        {
            bool mate = _moveStatus is { Over: true, Reason: GameReason.Checkmate };
            float strength = mate ? 0.16f : record.Captured.HasValue ? 0.12f : 0.07f;
            float dur = (record.Captured.HasValue || mate) ? LandStrongSeconds : LandBounceSeconds;

            CancelLandingBounce();
            _landedSquare = record.Move.To;
            Square to = record.Move.To;
            KImage landed = _pieces[to.Rank, to.File];
            KTween.Cancel(landed);
            landed.LocalPosition = Vector3.Zero;
            landed.LocalRotation = 0f;
            landed.LocalScale = Vector2.One * (1f - strength);
            // 落子弹跳：从压扁的初始缩放以 easeOutElastic 回弹到 1（KTweenEx.scale）。
            KTweenEx.scale(landed, Vector2.One, dur).SetEase(KTweenType.easeOutElastic);

            if (record.Captured.HasValue) StartVictimFly(record);
            if (record.Check) StartCheckFx(record, mate);
            if (mate) StartShake(6f, 0.55f);
            else if (record.Captured.HasValue) StartShake(3.2f, 0.26f);
        }

        /// <summary>被吃棋子飞出：抛物线 + 翻转 + 缩小 + 末段淡出，路径与变换全部用 KTweenEx 补间。</summary>
        private void StartVictimFly(MoveRecord record)
        {
            if (!record.Captured.HasValue) return;
            KTween.Cancel(_victimImg);
            KTween.Cancel(_victimShadow);
            Piece piece = record.Captured.Value;
            Vector2 start = SquarePoint(record.Move.To);
            Vector2 dir = start - SquarePoint(record.Move.From);
            float len = dir.Length();
            Vector2 unit = len > 0.01f ? dir / len : new Vector2(1f, 0f);
            Vector2 perp = new Vector2(-unit.Y, unit.X);
            float sc = _scale;
            const int Samples = 20;
            Vector2[] path = new Vector2[Samples + 1];
            Vector2[] shadowPath = new Vector2[Samples + 1];
            for (int i = 0; i <= Samples; i++)
            {
                float s = i / (float)Samples;
                float travel = 1.9f * GridStep * sc * (1f - MathF.Pow(1f - s, 1.6f));
                float across = 0.35f * GridStep * sc * s * s;
                float rise = 1.1f * GridStep * sc * MathF.Sin(s * MathF.PI);
                Vector2 pos = start + unit * travel + perp * across + new Vector2(0f, -rise);
                path[i] = pos;
                shadowPath[i] = pos + new Vector2(1.5f * sc, 6f * sc);
            }

            float sr = PieceSize * 0.6f * sc;
            _victimShadow.Sprite = new KSprite(_glow);
            _victimShadow.Size = new Vector2(sr * 2f, sr * 2f);
            _victimShadow.LocalPosition = shadowPath[0];
            _victimShadow.LocalRotation = 0f;
            _victimShadow.LocalScale = Vector2.One;
            _victimShadow.Color = new Color(0, 0, 0, 46);
            _victimShadow.activeSelf = true;

            float d = PieceSize * sc;
            _victimImg.Sprite = new KSprite(_assets.Piece(piece.Side, piece.Type));
            _victimImg.Size = new Vector2(d, d);
            _victimImg.LocalPosition = path[0];
            _victimImg.LocalRotation = 0f;
            _victimImg.LocalScale = Vector2.One;
            _victimImg.Color = Color.White;
            _victimImg.activeSelf = true;

            KTweenEx.moveLocal(_victimImg, path, VictimFlySeconds)
                .SetOnCompleteFunc(() =>
                {
                    _victimImg.activeSelf = false;
                    _victimShadow.activeSelf = false;
                });
            KTweenEx.moveLocal(_victimShadow, shadowPath, VictimFlySeconds);
            KTweenEx.scale(_victimImg, new Vector2(0.85f, 0.85f), VictimFlySeconds);
            KTweenEx.rotateAroundLocal(_victimImg, MathF.PI * 2.2f, VictimFlySeconds);
            KTweenEx.color(_victimShadow, new Color(0, 0, 0, 0), VictimFlySeconds);
            KTween.delayedCall(_victimImg, VictimFlySeconds * 0.65f,
                () => KTweenEx.color(_victimImg, new Color(255, 255, 255, 0), VictimFlySeconds * 0.35f));
        }

        /// <summary>将军/将杀表现：被将棋子颤动 + 扩散脉冲环 + 将杀金色闪光，全部由 KTweenEx 补间启动。</summary>
        private void StartCheckFx(MoveRecord record, bool mate)
        {
            Square? king = BoardTools.FindKing(_model.Game.Position.Board, _model.Game.Turn);
            if (!king.HasValue) return;
            Vector2 c = SquarePoint(king.Value);
            float sc = _scale;

            int kr = king.Value.Rank, kf = king.Value.File;
            KImage kingImg = _pieces[kr, kf];
            KTween.Cancel(kingImg);
            kingImg.LocalPosition = Vector3.Zero;
            kingImg.LocalRotation = 0f;
            kingImg.LocalScale = Vector2.One * 0.965f;
            KTweenEx.moveLocal(kingImg, new Vector2(3.2f * sc, 0f), CheckFlinchSeconds)
                .SetEase(KTweenType.easeShake)
                .SetOnCompleteFunc(() => kingImg.LocalPosition = Vector3.Zero);
            KTweenEx.rotateAroundLocal(kingImg, 0.07f, CheckFlinchSeconds)
                .SetEase(KTweenType.easeShake)
                .SetOnCompleteFunc(() => kingImg.LocalRotation = 0f);
            KTweenEx.scale(kingImg, Vector2.One, CheckFlinchSeconds);

            KTween.Cancel(_checkPulseGlow);
            KTween.Cancel(_checkPulseRing);
            float finalR = GridStep * 1.30f * sc;
            float startRatio = 0.45f / 1.30f;
            _checkPulseGlow.Sprite = new KSprite(_glow);
            _checkPulseGlow.Size = new Vector2(finalR * 2f, finalR * 2f);
            _checkPulseGlow.LocalPosition = c;
            _checkPulseGlow.LocalRotation = 0f;
            _checkPulseGlow.LocalScale = new Vector2(startRatio, startRatio);
            _checkPulseGlow.Color = new Color(200, 52, 40, 130);
            _checkPulseGlow.activeSelf = true;
            KTweenEx.scale(_checkPulseGlow, Vector2.One, CheckPulseSeconds);
            KTweenEx.color(_checkPulseGlow, new Color(200, 52, 40, 0), CheckPulseSeconds)
                .SetEase(KTweenType.easeOutQuad)
                .SetOnCompleteFunc(() => _checkPulseGlow.activeSelf = false);

            float finalHalf = finalR / 0.93f;
            _checkPulseRing.Sprite = new KSprite(_ringTex);
            _checkPulseRing.Size = new Vector2(finalHalf * 2f, finalHalf * 2f);
            _checkPulseRing.LocalPosition = c;
            _checkPulseRing.LocalRotation = 0f;
            _checkPulseRing.LocalScale = new Vector2(startRatio, startRatio);
            _checkPulseRing.Color = new Color(190, 48, 38, 210);
            _checkPulseRing.activeSelf = true;
            KTweenEx.scale(_checkPulseRing, Vector2.One, CheckPulseSeconds);
            KTweenEx.color(_checkPulseRing, new Color(190, 48, 38, 0), CheckPulseSeconds)
                .SetEase(KTweenType.easeOutQuad)
                .SetOnCompleteFunc(() => _checkPulseRing.activeSelf = false);

            if (mate) StartMateFlash(c, sc);
        }

        private void StartMateFlash(Vector2 c, float sc)
        {
            KTween.Cancel(_mateGlow);
            KTween.Cancel(_mateRing1);
            KTween.Cancel(_mateRing2);

            float glowFinal = GridStep * 2.0f * sc;
            _mateGlow.Sprite = new KSprite(_glow);
            _mateGlow.Size = new Vector2(glowFinal * 2f, glowFinal * 2f);
            _mateGlow.LocalPosition = c;
            _mateGlow.LocalRotation = 0f;
            _mateGlow.LocalScale = new Vector2(0.9f / 2.0f, 0.9f / 2.0f);
            _mateGlow.Color = new Color(214, 164, 93, 190);
            _mateGlow.activeSelf = true;
            KTweenEx.scale(_mateGlow, Vector2.One, MateFlashSeconds);
            KTweenEx.color(_mateGlow, new Color(214, 164, 93, 0), MateFlashSeconds)
                .SetEase(KTweenType.easeOutQuad)
                .SetOnCompleteFunc(() => _mateGlow.activeSelf = false);

            StartMateRing(_mateRing1, c, sc, 0f);
            StartMateRing(_mateRing2, c, sc, 0.108f);
        }

        private void StartMateRing(KImage ring, Vector2 c, float sc, float delay)
        {
            const float kkTotal = 0.6f;
            float finalHalf = GridStep * 2.10f * sc / 0.93f;
            float startRatio = 0.55f / 2.10f;
            Action start = () =>
            {
                ring.Sprite = new KSprite(_ringTex);
                ring.Size = new Vector2(finalHalf * 2f, finalHalf * 2f);
                ring.LocalPosition = c;
                ring.LocalRotation = 0f;
                ring.LocalScale = new Vector2(startRatio, startRatio);
                ring.Color = new Color(214, 164, 93, 220);
                ring.activeSelf = true;
                KTweenEx.scale(ring, Vector2.One, kkTotal);
                KTweenEx.color(ring, new Color(214, 164, 93, 0), kkTotal)
                    .SetEase(KTweenType.easeOutQuad)
                    .SetOnCompleteFunc(() => ring.activeSelf = false);
            };
            ring.activeSelf = false;
            if (delay > 0f) KTween.delayedCall(ring, delay, start);
            else start();
        }

        /// <summary>落子/吃子/将杀时的棋盘震动：由 KTween 补间逐帧写入 _boardShake。</summary>
        private void StartShake(float strength, float duration)
        {
            _shakeTween.Cancel();
            _boardShake = Vector2.Zero;
            KTween.TweenItem item = KTween.AddTween(_root, duration, f =>
            {
                float amp = strength * (1f - f) * (1f - f) * _scale;
                _boardShake = new Vector2(MathF.Sin(f * duration * 95f) * amp, MathF.Cos(f * duration * 71f) * amp * 0.65f);
            });
            item.SetOnCompleteFunc(() => _boardShake = Vector2.Zero);
            _shakeTween = item.GetHandle();
        }

        public void Dispose()
        {
            EventManager.Unsubscribe<SelectionChangedEvent>(OnSelectionChanged);
            EventManager.Unsubscribe<GameResetEvent>(OnGameReset);
            EventManager.Unsubscribe<MoveMadeEvent>(OnMoveMade);
            EventManager.Unsubscribe<AnalysisUpdatedEvent>(OnAnalysisUpdated);
            EventManager.Unsubscribe<AnalysisClearedEvent>(OnAnalysisCleared);
            ResetEffects();
            KTween.Cancel(_halo);
            KTween.Cancel(_checkGlow);
            KTween.Cancel(_checkRing);
        }

    }
}
