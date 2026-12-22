using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 象棋主场景：按 pikafish-js demo 的结构与视觉复刻（顶栏 / 棋盘 / 侧栏四面板 / 页脚 / 加载层 / 提示条），
    /// 上层逻辑来自移植的 C# 规则与引擎会话，渲染底层使用 KFramework.MonoGameExtend。
    /// </summary>
    public sealed class MainScene : KSceneBase
    {
        private const float BoardOrigin = 60f;
        private const float BoardCell = 97.5f;
        private const float BoardWidth = 900f;
        private const float BoardHeight = 1000f;
        private const int SidebarWidth = 336;
        private const int Gap = 14;

        private static readonly Color PieceRed = new Color(165, 42, 30);
        private static readonly Color PieceBlack = new Color(37, 33, 29);
        private static readonly Color Transparent = new Color(255, 255, 255, 0);

        private readonly MatchController _match = new MatchController();
        private readonly List<(Rectangle Rect, Action Action, Func<bool> Enabled)> _clickables =
            new List<(Rectangle, Action, Func<bool>)>();

        private Texture2D _white = null!;
        private Texture2D _disc = null!;
        private Texture2D _glow = null!;
        private IFont _body = null!;
        private IFont _small = null!;
        private IFont _tiny = null!;
        private IFont _heading = null!;
        private IFont _display = null!;
        private IFont _eval = null!;
        private IFont _seal = null!;
        private IFont _pieceFont = null!;
        private IFont _river = null!;
        private float _fontScale = -1f;

        private Rectangle _boardPanel;
        private Rectangle _boardFrame;
        private Rectangle _boardRect;
        private Rectangle _sidebar;
        private float _scale;
        private int _mainY;
        private int _contentHeight;
        private float _scrollY;
        private bool _narrow;
        private bool _veryNarrow;

        public override async Task LoadContentAsync()
        {
            await Task.CompletedTask;
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            _white = gd.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            _disc = UiTheme.DiscTexture(gd);
            _glow = UiTheme.GlowTexture(gd);

            _body = new SpriteFont(12f, UiTheme.BodyFont);
            _small = new SpriteFont(11.5f, UiTheme.BodyFont);
            _tiny = new SpriteFont(10.5f, UiTheme.BodyFont);
            _heading = new SpriteFont(15f, UiTheme.DisplayFont, bold: true);
            _display = new SpriteFont(22f, UiTheme.DisplayFont, bold: true);
            _eval = new SpriteFont(27f, UiTheme.DisplayFont);
            _seal = new SpriteFont(27f, UiTheme.DisplayFont, bold: true);

            EngineOptions options = new EngineOptions
            {
                WorkerUrl = "./engine/engine.worker.js",
                Builds = new Dictionary<BuildName, BuildAssets>
                {
                    { BuildName.ThreadsSimd, new BuildAssets { Js = "./engine/pikafish.js", Wasm = "./engine/pikafish.wasm" } },
                    { BuildName.SingleSimd, new BuildAssets { Js = "./engine/pikafish.js", Wasm = "./engine/pikafish.wasm" } },
                    { BuildName.SingleNoSimd, new BuildAssets { Js = "./engine/pikafish.js", Wasm = "./engine/pikafish.wasm" } },
                },
                NetUrl = "./engine/pikafish.nnue",
                // 与 lite-threads-simd WASM 严格配套的 L1=512 蒸馏网（架构哈希 0x0d51ad1a），
                // 与 pikafish-js/engine.json 钉死值一致；官方 master-net 已多次换架构，不能混用。
                NetSha256 = "ac223f6d20e8db0ec0ecf64b8955a834086e3eb329d52908c0730fdfba5dc97f",
            };
            // 不能 await：引擎就绪依赖 Worker 消息，而消息要在 Update 里通过 Pump 拉取，
            // 若在此等待，场景加载就不会结束，Update/Draw 永远没有机会启动。
            _ = _match.InitializeAsync(options);
        }

        private void EnsureScaledFonts()
        {
            float snapped = MathF.Round(_scale * 100f) / 100f;
            if (MathF.Abs(snapped - _fontScale) < 0.005f && _pieceFont != null) return;
            _fontScale = snapped;
            float size = MathF.Max(14f, 40f * _scale);
            _pieceFont = new SpriteFont(size, UiTheme.PieceFont, bold: true);
            _river = new SpriteFont(size, UiTheme.DisplayFont, FontStyle.Regular,
                letterSpacing: MathF.Round(11f * _scale));
        }

        public override void Update()
        {
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            float minScroll = MathF.Min(0f, gd.Viewport.Height - _contentHeight - 16f);
            if (KInputMgr.ScrollDelta != 0)
                _scrollY = Math.Clamp(_scrollY - KInputMgr.ScrollDelta * 48f, minScroll, 0f);
            _match.Pump();
            HandleInput();
            base.Update();
        }

        public override void Draw()
        {
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            int vw = gd.Viewport.Width;
            int vh = gd.Viewport.Height;
            ComputeLayout(vw, vh);
            EnsureScaledFonts();

            SpriteBatch batch = KSceneMgr.SpriteBatch;
            batch.Begin();
            UiTheme.DrawBackground(gd, batch, vw, vh);

            DrawTopbar(gd, batch, vw);
            DrawBoardPanel(gd, batch);
            DrawSidebar(gd, batch);
            DrawFooter(batch, vw, vh);
            DrawToast(gd, batch, vw, vh);
            if (_match.Loading) DrawLoading(gd, batch, vw, vh);
            batch.End();

            base.Draw();
        }

        private void ComputeLayout(int vw, int vh)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            _narrow = vw < 900;
            _veryNarrow = vw < 620;
            _mainY = (int)(102 + _scrollY);
            _clickables.Clear();

            int frameW = _narrow
                ? Math.Min(pageW - 20, _veryNarrow ? 520 : 620)
                : Math.Min(pageW - SidebarWidth - 18 - 32, 660);
            int frameH = (int)(frameW * 10f / 9f) + 20;
            int boardH = 16 + 34 + frameH + 14 + 32 + 16;

            if (_narrow)
            {
                _boardPanel = new Rectangle(pageX, _mainY, pageW, boardH);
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
                _boardPanel = new Rectangle(pageX, _mainY, pageW - SidebarWidth - 18, boardH);
                _sidebar = new Rectangle(pageX + pageW - SidebarWidth, _mainY, SidebarWidth, 993);
            }

            int frameX = _boardPanel.X + (_boardPanel.Width - frameW) / 2;
            int frameY = _boardPanel.Y + 46;
            _boardFrame = new Rectangle(frameX, frameY, frameW, frameH);
            _boardRect = new Rectangle(frameX + 10, frameY + 10, frameW - 20, frameH - 20);
            _scale = _boardRect.Width / BoardWidth;
            _contentHeight = Math.Max(_boardPanel.Bottom, _sidebar.Bottom) - (int)_scrollY + 56;
        }

        private void DrawTopbar(GraphicsDevice gd, SpriteBatch batch, int vw)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            int oy = (int)_scrollY;
            Rectangle seal = new Rectangle(pageX, 30 + oy, 48, 48);
            UiTheme.DrawSeal(gd, batch, seal, 12);
            UiTheme.DrawTextCenter(batch, _seal, "象", seal.X + seal.Width / 2f, seal.Y + 8,
                new Color(251, 235, 209));

            UiTheme.DrawText(batch, _display, "Pikafish 象棋", pageX + 61, 32 + oy);
            UiTheme.DrawText(batch, _small, "浏览器内的中国象棋引擎", pageX + 62, 62 + oy, UiTheme.Muted);

            Rectangle gpl = new Rectangle(pageX + pageW - 34, 40 + oy, 34, 34);
            UiTheme.DrawRound(gd, batch, gpl, 17, UiTheme.Panel, UiTheme.Line);
            UiTheme.DrawTextCenter(batch, _tiny, "GPL", gpl.X + 17, gpl.Y + 11, UiTheme.Muted);

            string pillText = _match.EngineReady ? "引擎就绪" : _match.Loading ? "引擎加载中" : "引擎不可用";
            Color dot = _match.EngineReady ? UiTheme.Green : _match.Loading ? UiTheme.Gold : UiTheme.Red;
            Vector2 pillSize = _small.MeasureString(pillText);
            Rectangle pill = new Rectangle(gpl.X - 10 - (int)pillSize.X - 34, 40 + oy, (int)pillSize.X + 34, 34);
            UiTheme.DrawRound(gd, batch, pill, 17, UiTheme.Panel, UiTheme.Line);
            UiTheme.Disc(batch, _disc, new Vector2(pill.X + 16, pill.Y + 17), 7.5f, new Color(dot.R, dot.G, dot.B, (byte)34));
            UiTheme.Disc(batch, _disc, new Vector2(pill.X + 16, pill.Y + 17), 3.5f, dot);
            UiTheme.DrawText(batch, _small, pillText, pill.X + 28, pill.Y + 10, UiTheme.Muted);
        }

        private void DrawBoardPanel(GraphicsDevice gd, SpriteBatch batch)
        {
            UiTheme.DrawPanel(gd, batch, _boardPanel, 18);

            // 顶栏：黑方 / 行棋标签 / 红方
            int topY = _boardPanel.Y + 16;
            bool blackActive = !_match.Game.Status().Over && _match.Game.Turn == Side.Black;
            bool redActive = !_match.Game.Status().Over && _match.Game.Turn == Side.Red;
            DrawPlayerChip(batch, _boardPanel.X + 20, topY, "黑方", new Color(37, 32, 27), blackActive, true);

            string turnText = _match.Game.Status().Over ? "对局结束"
                : _match.Thinking ? "引擎思考中"
                : (_match.Game.Turn == Side.Red ? "红方行棋" : "黑方行棋");
            Vector2 turnSize = _small.MeasureString(turnText);
            Rectangle turnPill = new Rectangle(
                (int)(_boardPanel.X + _boardPanel.Width / 2f - (turnSize.X + 28) / 2f), topY + 2,
                (int)(turnSize.X + 28), 28);
            UiTheme.DrawRound(gd, batch, turnPill, 14, UiTheme.Panel, UiTheme.Line);
            UiTheme.DrawTextCenter(batch, _small, turnText, turnPill.X + turnPill.Width / 2f,
                turnPill.Y + 7, UiTheme.Muted);

            DrawPlayerChip(batch, _boardPanel.Right - 20, topY, "红方", UiTheme.Red, redActive, false);

            UiTheme.DrawBoardFrame(gd, batch, _boardFrame, 10);
            DrawBoardLines(batch);
            DrawPieces(gd, batch);
            DrawMoveMarks(batch);

            // 底栏：状态点 + 状态文字 + 工具按钮
            int fy = _boardFrame.Bottom + 14;
            GameStatus status = _match.Game.Status();
            Color dot = _match.Thinking ? UiTheme.Gold
                : status.Over ? (status.Result == GameResult.Draw ? UiTheme.Muted : UiTheme.Red)
                : status.InCheck ? UiTheme.Red : UiTheme.Green;
            Vector2 dotCenter = new Vector2(_boardPanel.X + 20, fy + 16);
            UiTheme.Disc(batch, _disc, dotCenter, 7.5f, new Color(dot.R, dot.G, dot.B, (byte)34));
            UiTheme.Disc(batch, _disc, dotCenter, 3.5f, dot);
            UiTheme.DrawText(batch, _small, StatusText(), _boardPanel.X + 32, fy + 9, UiTheme.Muted);

            int bx = _boardPanel.Right - 16 - 3 * 66;
            AddToolButton(gd, batch, "悔棋", new Rectangle(bx, fy, 62, 32), () => _match.Undo(),
                () => !_match.Thinking && _match.Game.History.Count > 0);
            AddToolButton(gd, batch, "提示", new Rectangle(bx + 68, fy, 62, 32), () => _match.ShowHint(),
                () => _match.EngineReady && !_match.Thinking && !status.Over);
            AddToolButton(gd, batch, "翻转", new Rectangle(bx + 136, fy, 62, 32), () => _match.ToggleFlip());
        }

        private void DrawPlayerChip(SpriteBatch batch, float edgeX, int y, string text, Color dotColor,
            bool active, bool dotFirst)
        {
            Vector2 size = _small.MeasureString(text);
            float textX = dotFirst ? edgeX + 15 : edgeX - size.X - 15;
            float dotX = dotFirst ? edgeX + 4 : edgeX - 4;
            Color textColor = active ? UiTheme.Text : UiTheme.Muted;
            byte alpha = active ? (byte)255 : (byte)102;
            UiTheme.Disc(batch, _disc, new Vector2(dotX, y + 15), 4f, new Color(dotColor.R, dotColor.G, dotColor.B, alpha));
            UiTheme.DrawText(batch, _small, text, textX, y + 8, textColor);
        }

        private string StatusText()
        {
            GameStatus status = _match.Game.Status();
            if (_match.Thinking)
            {
                string depth = _match.LatestInfo?.Depth != null ? $" · 深度 {_match.LatestInfo.Depth}" : string.Empty;
                return "引擎思考中" + depth;
            }
            if (status.Over) return MatchController.ResultSentence(status);
            if (status.InCheck) return (_match.Game.Turn == Side.Red ? "红方" : "黑方") + "被将军";
            return _match.Game.LastMove != null
                ? "上一步 " + _match.Game.LastMove.Notation
                : "红方先行，点击棋子开始";
        }

        private void DrawBoardLines(SpriteBatch batch)
        {
            Vector2 P(float displayFile, float displayRank)
            {
                return new Vector2(
                    _boardRect.X + (BoardOrigin + displayFile * BoardCell) * _scale,
                    _boardRect.Y + (BoardOrigin + displayRank * BoardCell) * _scale);
            }

            float thickness = 2.1f * _scale;
            for (int r = 0; r < 10; r++)
                UiTheme.DrawLine(batch, _white, P(0, r), P(8, r), UiTheme.BoardLine, thickness);
            for (int c = 0; c < 9; c++)
            {
                if (c == 0 || c == 8)
                    UiTheme.DrawLine(batch, _white, P(c, 0), P(c, 9), UiTheme.BoardLine, thickness);
                else
                {
                    UiTheme.DrawLine(batch, _white, P(c, 0), P(c, 4), UiTheme.BoardLine, thickness);
                    UiTheme.DrawLine(batch, _white, P(c, 5), P(c, 9), UiTheme.BoardLine, thickness);
                }
            }

            UiTheme.DrawLine(batch, _white, P(3, 0), P(5, 2), UiTheme.BoardLine, thickness);
            UiTheme.DrawLine(batch, _white, P(5, 0), P(3, 2), UiTheme.BoardLine, thickness);
            UiTheme.DrawLine(batch, _white, P(3, 7), P(5, 9), UiTheme.BoardLine, thickness);
            UiTheme.DrawLine(batch, _white, P(5, 7), P(3, 9), UiTheme.BoardLine, thickness);

            Vector2 riverL = P(1.5f, 4.5f);
            Vector2 riverR = P(6.5f, 4.5f);
            Color riverColor = new Color(96, 58, 25, 158);
            UiTheme.DrawTextCenter(batch, _river, "楚 河", riverL.X, riverL.Y - _river.LineSpacing / 2f, riverColor);
            UiTheme.DrawTextCenter(batch, _river, "汉 界", riverR.X, riverR.Y - _river.LineSpacing / 2f, riverColor);

            int[] files = { 1, 7, 1, 7 };
            int[] ranks = { 2, 2, 7, 7 };
            Color mark = new Color(96, 58, 25, 140);
            for (int i = 0; i < files.Length; i++)
            {
                Vector2 c = P(files[i], 9 - ranks[i]);
                float a = 12f * _scale;
                float b = 4f * _scale;
                UiTheme.DrawLine(batch, _white, c + new Vector2(-a, -b), c + new Vector2(-a, -a), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(-a, -a), c + new Vector2(-b, -a), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(a, -b), c + new Vector2(a, -a), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(a, -a), c + new Vector2(b, -a), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(-a, b), c + new Vector2(-a, a), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(-a, a), c + new Vector2(-b, a), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(a, b), c + new Vector2(a, a), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(a, a), c + new Vector2(b, a), mark, 2f * _scale);
            }
        }

        private void DrawPieces(GraphicsDevice gd, SpriteBatch batch)
        {
            Piece?[,] board = _match.Game.Position.Board;
            float diameter = BoardCell * 0.82f * _scale;
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = board[rank, file];
                    if (!piece.HasValue) continue;
                    Vector2 center = SquarePoint(new Square(file, rank));
                    UiTheme.DrawPiece(gd, batch, center, diameter);
                    UiTheme.DrawPieceGlyph(batch, _pieceFont, RulesTypes.PieceName(piece.Value), center,
                        piece.Value.Side == Side.Red ? PieceRed : PieceBlack);
                }
            }
        }

        private void DrawMoveMarks(SpriteBatch batch)
        {
            MoveRecord? last = _match.Game.LastMove;
            if (last != null)
            {
                DashedCircle(batch, SquarePoint(last.Move.From), 38f * _scale, new Color(96, 58, 25, 64));
                DashedCircle(batch, SquarePoint(last.Move.To), 38f * _scale, new Color(169, 46, 36, 76));
            }

            if (_match.Selected.HasValue)
            {
                Vector2 c = SquarePoint(_match.Selected.Value);
                UiTheme.Glow(batch, _glow, c, BoardCell * 0.62f * _scale, new Color(169, 46, 36, 44));
                UiTheme.Circle(batch, _white, c, BoardCell * 0.49f * _scale, new Color(169, 46, 36, 190), 2.5f * _scale);
            }
            foreach (Move move in _match.LegalTargets)
            {
                Vector2 c = SquarePoint(move.To);
                bool occupied = _match.Game.Position.Board[move.To.Rank, move.To.File].HasValue;
                if (occupied)
                {
                    UiTheme.Circle(batch, _white, c, BoardCell * 0.46f * _scale, new Color(57, 116, 90, 170), 3f * _scale);
                }
                else
                {
                    UiTheme.Disc(batch, _disc, c, 13f * _scale, new Color(57, 116, 90, 32));
                    UiTheme.Disc(batch, _disc, c, 8f * _scale, new Color(57, 116, 90, 180));
                }
            }
            if (_match.HintMove.HasValue)
            {
                Vector2 a = SquarePoint(_match.HintMove.Value.From);
                Vector2 b = SquarePoint(_match.HintMove.Value.To);
                DashedLine(batch, a, b, new Color(169, 46, 36, 190), 6f * _scale, 12f * _scale, 9f * _scale);
                UiTheme.Disc(batch, _disc, b, 12f * _scale, new Color(169, 46, 36, 46));
                UiTheme.Circle(batch, _white, b, 12f * _scale, new Color(169, 46, 36, 190), 4f * _scale);
            }
            if (_match.BoardFocused)
            {
                UiTheme.Circle(batch, _white, SquarePoint(_match.FocusSquare), BoardCell * 0.52f * _scale,
                    new Color(169, 46, 36, 130), 2f * _scale);
            }

            GameStatus status = _match.Game.Status();
            if (!status.Over && status.InCheck)
            {
                Square? king = BoardTools.FindKing(_match.Game.Position.Board, _match.Game.Turn);
                if (king.HasValue)
                {
                    Vector2 c = SquarePoint(king.Value);
                    UiTheme.Glow(batch, _glow, c, BoardCell * 0.72f * _scale, new Color(169, 46, 36, 140));
                    UiTheme.Circle(batch, _white, c, BoardCell * 0.50f * _scale, new Color(169, 46, 36, 200), 3f * _scale);
                }
            }
        }

        private void DashedCircle(SpriteBatch batch, Vector2 center, float radius, Color color)
        {
            const int segments = 48;
            float dash = 8f * _scale;
            float gap = 8f * _scale;
            float circumference = 2f * MathF.PI * radius;
            int count = Math.Max(8, (int)(circumference / (dash + gap)));
            for (int i = 0; i < count; i++)
            {
                float a0 = i * MathF.PI * 2f / count;
                float a1 = a0 + (dash / radius);
                UiTheme.DrawLine(batch, _white,
                    new Vector2(center.X + MathF.Cos(a0) * radius, center.Y + MathF.Sin(a0) * radius),
                    new Vector2(center.X + MathF.Cos(a1) * radius, center.Y + MathF.Sin(a1) * radius),
                    color, 3f * _scale);
            }
        }

        private void DashedLine(SpriteBatch batch, Vector2 from, Vector2 to, Color color,
            float thickness, float dash, float gap)
        {
            Vector2 d = to - from;
            float len = d.Length();
            if (len < 1f) return;
            Vector2 dir = d / len;
            for (float s = 0; s < len; s += dash + gap)
            {
                float e = MathF.Min(s + dash, len);
                UiTheme.DrawLine(batch, _white, from + dir * s, from + dir * e, color, thickness);
            }
        }

        private void DrawSidebar(GraphicsDevice gd, SpriteBatch batch)
        {
            const int h1 = 265, h2 = 350, h3 = 168, h4 = 168;
            if (_veryNarrow)
            {
                DrawGamePanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y, _sidebar.Width, h1));
                DrawEnginePanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y + h1 + Gap, _sidebar.Width, h2));
                DrawAnalysisPanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y + h1 + h2 + Gap * 2, _sidebar.Width, h3));
                DrawMovesPanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y + h1 + h2 + h3 + Gap * 3, _sidebar.Width, h4));
                return;
            }
            if (_narrow)
            {
                int colW = (_sidebar.Width - Gap) / 2;
                int leftX = _sidebar.X, rightX = _sidebar.X + colW + Gap;
                DrawGamePanel(gd, batch, new Rectangle(leftX, _sidebar.Y, colW, h1));
                DrawAnalysisPanel(gd, batch, new Rectangle(leftX, _sidebar.Y + h1 + Gap, colW, h3));
                DrawEnginePanel(gd, batch, new Rectangle(rightX, _sidebar.Y, colW, h2));
                DrawMovesPanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y + h1 + h3 + Gap * 2,
                    _sidebar.Width, h4));
                return;
            }
            DrawGamePanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y, _sidebar.Width, h1));
            DrawEnginePanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y + h1 + Gap, _sidebar.Width, h2));
            DrawAnalysisPanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y + h1 + h2 + Gap * 2, _sidebar.Width, h3));
            DrawMovesPanel(gd, batch, new Rectangle(_sidebar.X, _sidebar.Y + h1 + h2 + h3 + Gap * 3, _sidebar.Width, h4));
        }

        private void PanelBase(GraphicsDevice gd, SpriteBatch batch, Rectangle rect, string title, string? badge,
            bool resultBadge = false)
        {
            UiTheme.DrawPanel(gd, batch, rect, 18);
            UiTheme.DrawText(batch, _heading, title, rect.X + 16, rect.Y + 15);
            if (!string.IsNullOrEmpty(badge))
            {
                Vector2 size = _small.MeasureString(badge);
                Rectangle b = new Rectangle(rect.Right - 16 - (int)size.X - 18, rect.Y + 12,
                    (int)size.X + 18, 23);
                UiTheme.DrawRound(gd, batch, b, 11, new Color(255, 250, 240, 0),
                    resultBadge ? new Color(169, 46, 36, 70) : UiTheme.Line);
                UiTheme.DrawTextCenter(batch, _tiny, badge, b.X + b.Width / 2f, b.Y + 5,
                    resultBadge ? UiTheme.Red : UiTheme.Muted);
            }
        }

        private void DrawSelect(GraphicsDevice gd, SpriteBatch batch, Rectangle rect, string value, Action? action)
        {
            UiTheme.DrawRound(gd, batch, rect, 10, UiTheme.PanelSolid, UiTheme.Line);
            UiTheme.DrawText(batch, _body, value, rect.X + 12, rect.Y + 10);
            UiTheme.DrawTextRight(batch, _small, "▾", rect.Right - 11, rect.Y + 10, UiTheme.Muted);
            if (action != null) AddButton(batch, rect, action);
        }

        private void DrawGamePanel(GraphicsDevice gd, SpriteBatch batch, Rectangle rect)
        {
            PanelBase(gd, batch, rect, "对局", Math.Max(0, _match.Game.History.Count / 2) + " 回合");
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 50;

            UiTheme.DrawText(batch, _small, "难度", x, y, UiTheme.Muted);
            y += 19;
            string level = MatchController.Levels[_match.Difficulty - 1].Name;
            DrawSelect(gd, batch, new Rectangle(x, y, w, 38), level, () =>
            {
                _match.Difficulty = _match.Difficulty >= MatchController.Levels.Length ? 1 : _match.Difficulty + 1;
            });
            y += 52;

            UiTheme.DrawText(batch, _small, "执子", x, y, UiTheme.Muted);
            y += 19;
            Rectangle seg = new Rectangle(x, y, w, 38);
            UiTheme.DrawRound(gd, batch, seg, 10, new Color(120, 90, 58, 16), UiTheme.Line);
            Rectangle redRect = new Rectangle(seg.X + 3, seg.Y + 3, (seg.Width - 6) / 2, 32);
            Rectangle blackRect = new Rectangle(redRect.Right, seg.Y + 3, seg.Width - 6 - redRect.Width, 32);
            bool isRed = _match.PlayerColor == Side.Red;
            UiTheme.DrawRound(gd, batch, isRed ? redRect : blackRect, 7, UiTheme.PanelSolid, Transparent, true);
            AddButton(batch, redRect, () => _match.SetPlayerColor(Side.Red));
            AddButton(batch, blackRect, () => _match.SetPlayerColor(Side.Black));
            UiTheme.DrawTextCenter(batch, _small, "红方", redRect.X + redRect.Width / 2f, redRect.Y + 9,
                isRed ? UiTheme.Text : UiTheme.Muted);
            UiTheme.DrawTextCenter(batch, _small, "黑方", blackRect.X + blackRect.Width / 2f, blackRect.Y + 9,
                !isRed ? UiTheme.Text : UiTheme.Muted);
            y += 52;

            Rectangle primary = new Rectangle(x, y, w, 42);
            UiTheme.DrawPrimaryButton(gd, batch, primary);
            UiTheme.DrawTextCenter(batch, _body, "新开一局", primary.X + primary.Width / 2f, primary.Y + 12,
                new Color(255, 242, 220));
            AddButton(batch, primary, () => _match.StartNewGame());
        }

        private void DrawEnginePanel(GraphicsDevice gd, SpriteBatch batch, Rectangle rect)
        {
            string badge = _match.EngineReady ? Caps.BuildLabel(_match.Engine!.Build) : "加载中";
            PanelBase(gd, batch, rect, "引擎", badge);
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 50;

            DrawFieldSelect(gd, batch, x, ref y, w, "网络", _match.VariantChoice, () => _match.CycleVariant());
            DrawFieldSelect(gd, batch, x, ref y, w, "构建", _match.BuildChoice, () => _match.CycleBuild());
            y = DrawWrapped(batch, "切换网络或构建会重新初始化引擎；网络与构建是一套的，不能混用。",
                x, y, w, _tiny, UiTheme.Muted, 3) + 8;

            ReadyInfo? info = _match.Engine?.InfoReady;
            string[,] stats =
            {
                { "构建", info != null ? Caps.BuildLabel(info.Build) : "—" },
                { "线程", info != null ? info.Threads + " 线程" : "—" },
                { "置换表", info != null ? info.HashMB + " MB" : "—" },
                { "NNUE", info != null ? MatchController.FormatBytes(info.NetBytes) : "—" },
            };
            for (int i = 0; i < 4; i++)
            {
                UiTheme.DrawText(batch, _tiny, stats[i, 0], x, y, UiTheme.Muted);
                UiTheme.DrawTextRight(batch, _small, stats[i, 1], x + w, y - 1);
                UiTheme.DrawLine(batch, _white, new Vector2(x, y + 15), new Vector2(x + w, y + 15), UiTheme.Line);
                y += 21;
            }
            DrawWrapped(batch, "首次加载需要下载 NNUE 权重，之后会优先从缓存读取。",
                x, y + 4, w, _tiny, UiTheme.Muted, 2);
        }

        private void DrawFieldSelect(GraphicsDevice gd, SpriteBatch batch, int x, ref int y, int w,
            string label, string value, Action action)
        {
            UiTheme.DrawText(batch, _small, label, x, y, UiTheme.Muted);
            y += 19;
            DrawSelect(gd, batch, new Rectangle(x, y, w, 38), value, action);
            y += 52;
        }

        private int DrawWrapped(SpriteBatch batch, string text, int x, int y, int maxWidth,
            IFont font, Color color, int maxLines)
        {
            int line = 0;
            int start = 0;
            while (start < text.Length && line < maxLines)
            {
                int end = start + 1;
                while (end < text.Length && font.MeasureString(text.Substring(start, end - start)).X <= maxWidth)
                    end++;
                if (end > start + 1) end--;
                UiTheme.DrawText(batch, font, text.Substring(start, end - start), x, y + line * 16, color);
                start = end;
                line++;
            }
            return y + line * 16;
        }

        private static string Ellipsize(IFont font, string text, float maxWidth)
        {
            if (font.MeasureString(text).X <= maxWidth) return text;
            string dots = "…";
            int len = text.Length;
            while (len > 0 && font.MeasureString(text.Substring(0, len) + dots).X > maxWidth) len--;
            return text.Substring(0, len) + dots;
        }

        private void DrawAnalysisPanel(GraphicsDevice gd, SpriteBatch batch, Rectangle rect)
        {
            PanelBase(gd, batch, rect, "分析", null);
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 48;

            Rectangle track = new Rectangle(rect.Right - 54, rect.Y + 15, 38, 22);
            UiTheme.DrawRound(gd, batch, track, 11,
                _match.AnalysisOn ? UiTheme.Green : new Color(120, 90, 58, 51), Transparent);
            int thumbX = _match.AnalysisOn ? track.Right - 19 : track.X + 3;
            UiTheme.DrawRound(gd, batch, new Rectangle(thumbX, track.Y + 3, 16, 16), 8,
                UiTheme.PanelSolid, Transparent, true);
            AddButton(batch, track, () => _match.ToggleAnalysis(), () => _match.EngineReady);

            AnalysisInfo? primary = _match.LatestInfo;
            if (_match.AnalysisRows.Count > 0)
            {
                int key = 0;
                foreach (KeyValuePair<int, AnalysisInfo> kv in _match.AnalysisRows)
                    if (key == 0 || kv.Key < key) key = kv.Key;
                primary = _match.AnalysisRows[key];
            }
            UiTheme.DrawText(batch, _eval, primary != null ? MatchController.FormatScore(primary) : "--", x, y);
            string meta = primary == null
                ? (_match.EngineReady ? "等待分析" : "引擎加载中")
                : (primary.Depth.HasValue ? "深度 " + primary.Depth : "分析中")
                  + (primary.Nps.HasValue ? " · " + MatchController.FormatNps(primary.Nps.Value) : "");
            UiTheme.DrawText(batch, _tiny, meta, x + 98, y + 15, UiTheme.Muted);
            y += 42;

            if (primary == null)
            {
                UiTheme.DrawText(batch, _small, "开启分析后显示引擎主变。", x, y, UiTheme.Muted);
                return;
            }
            int row = 0;
            foreach (KeyValuePair<int, AnalysisInfo> kv in _match.AnalysisRows)
            {
                if (row >= 2 || y > rect.Bottom - 20) break;
                UiTheme.DrawLine(batch, _white, new Vector2(x, y - 3), new Vector2(x + w, y - 3), UiTheme.Line);
                string pv = _match.PvToChinese(kv.Value.Pv);
                UiTheme.DrawText(batch, _tiny, kv.Key.ToString(), x, y, UiTheme.Gold);
                UiTheme.DrawText(batch, _tiny, MatchController.FormatScore(kv.Value), x + 16, y, UiTheme.Red);
                UiTheme.DrawText(batch, _tiny, Ellipsize(_tiny, string.IsNullOrEmpty(pv) ? "计算中…" : pv, w - 72),
                    x + 72, y, UiTheme.Muted);
                y += 20;
                row++;
            }
        }

        private void DrawMovesPanel(GraphicsDevice gd, SpriteBatch batch, Rectangle rect)
        {
            GameStatus status = _match.Game.Status();
            PanelBase(gd, batch, rect, "棋谱", status.Over ? MatchController.ResultSentence(status) : null,
                resultBadge: status.Over);
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 50;
            IReadOnlyList<MoveRecord> history = _match.Game.History;
            if (history.Count == 0)
            {
                UiTheme.DrawText(batch, _small, "尚未行棋", x, y, UiTheme.Muted);
                return;
            }
            int maxRows = Math.Max(1, (rect.Bottom - 12 - y) / 24);
            int start = Math.Max(0, (history.Count + 1) / 2 - maxRows);
            float col2 = w * 0.45f + 20f;
            for (int i = start * 2; i < history.Count; i += 2)
            {
                UiTheme.DrawText(batch, _tiny, (i / 2 + 1).ToString(), x, y + 2, UiTheme.Muted);
                if (i < history.Count)
                {
                    UiTheme.DrawText(batch, _small, history[i].Notation, x + 28, y);
                    UiTheme.DrawText(batch, _tiny, history[i].Ucci, x + 94, y + 2, UiTheme.Muted);
                }
                if (i + 1 < history.Count)
                {
                    UiTheme.DrawText(batch, _small, history[i + 1].Notation, x + col2, y);
                    UiTheme.DrawText(batch, _tiny, history[i + 1].Ucci, x + col2 + 66, y + 2, UiTheme.Muted);
                }
                UiTheme.DrawLine(batch, _white, new Vector2(x, y + 19), new Vector2(x + w, y + 19), UiTheme.Line);
                y += 24;
            }
        }

        private void DrawFooter(SpriteBatch batch, int vw, int vh)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            int y = Math.Max(_boardPanel.Bottom, _sidebar.Bottom) + 22;
            UiTheme.DrawText(batch, _tiny, "Pikafish WebAssembly · 浏览器内推理，不发送棋局数据", pageX, y, UiTheme.Muted);
            UiTheme.DrawTextRight(batch, _tiny,
                "项目源码 · 上游引擎 · AGPL-3.0 · 基准测试 · 项目文档", pageX + pageW, y, UiTheme.Muted);
        }

        private void DrawToast(GraphicsDevice gd, SpriteBatch batch, int vw, int vh)
        {
            if (string.IsNullOrEmpty(_match.ToastMessage) || Environment.TickCount64 >= _match.ToastExpireMs) return;
            Vector2 size = _body.MeasureString(_match.ToastMessage);
            Rectangle rect = new Rectangle((int)(vw / 2f - (size.X + 32) / 2f), vh - 70,
                (int)(size.X + 32), 40);
            UiTheme.DrawRound(gd, batch, rect, 10, UiTheme.PanelSolid, UiTheme.Line, true);
            UiTheme.DrawTextCenter(batch, _body, _match.ToastMessage, vw / 2f, rect.Y + 11);
        }

        private void DrawLoading(GraphicsDevice gd, SpriteBatch batch, int vw, int vh)
        {
            UiTheme.Rect(batch, _white, new Rectangle(0, 0, vw, vh), new Color(244, 234, 216, 184));
            Rectangle card = new Rectangle(vw / 2 - 180, vh / 2 - 130, 360, 260);
            UiTheme.DrawPanel(gd, batch, card, 20);
            Rectangle seal = new Rectangle(card.X + 151, card.Y + 24, 58, 58);
            UiTheme.DrawSeal(gd, batch, seal, 15);
            UiTheme.DrawTextCenter(batch, _seal, "象", seal.X + 29, seal.Y + 12, new Color(251, 235, 209));
            UiTheme.DrawTextCenter(batch, _heading, "正在加载 Pikafish", vw / 2f, card.Y + 98);
            UiTheme.DrawTextCenter(batch, _small, _match.LoadingText, vw / 2f, card.Y + 128, UiTheme.Muted);

            Rectangle track = new Rectangle(card.X + 30, card.Y + 158, 300, 5);
            UiTheme.DrawRound(gd, batch, track, 2, new Color(120, 90, 58, 36), Transparent);
            UiTheme.DrawProgress(gd, batch, track, _match.LoadProgress);
            UiTheme.DrawTextCenter(batch, _tiny, _match.LoadingDetail, vw / 2f, card.Y + 178, UiTheme.Muted);
            UiTheme.DrawTextCenter(batch, _tiny, "首次加载约 48 MB，之后会从缓存读取。", vw / 2f, card.Y + 202, UiTheme.Muted);
        }

        private void AddToolButton(GraphicsDevice gd, SpriteBatch batch, string text, Rectangle rect, Action action,
            Func<bool>? enabled = null)
        {
            bool ok = enabled == null || enabled();
            UiTheme.DrawRound(gd, batch, rect, 9, ok ? UiTheme.Panel : new Color(255, 250, 240, 130),
                UiTheme.Line);
            UiTheme.DrawTextCenter(batch, _small, text, rect.X + rect.Width / 2f,
                rect.Y + (rect.Height - _small.LineSpacing) / 2f, ok ? UiTheme.Muted : new Color(124, 106, 87, 100));
            if (ok) _clickables.Add((rect, action, enabled ?? (() => true)));
        }

        private void AddButton(SpriteBatch batch, Rectangle rect, Action action,
            Func<bool>? enabled = null, bool active = false)
        {
            if (active) UiTheme.Rect(batch, _white, rect, new Color(255, 250, 240));
            if (enabled == null || enabled()) _clickables.Add((rect, action, enabled ?? (() => true)));
        }

        private void HandleInput()
        {
            Vector2 mp = KInputMgr.MousePosition;
            if (KInputMgr.GetMouseButtonDown(MouseButton.Left))
            {
                for (int i = _clickables.Count - 1; i >= 0; i--)
                {
                    if (_clickables[i].Rect.Contains(mp) && _clickables[i].Enabled())
                    {
                        _clickables[i].Action();
                        return;
                    }
                }
                Vector2 boardPoint = new Vector2(mp.X, mp.Y - _scrollY);
                if (_boardRect.Contains(boardPoint))
                {
                    float fx = (boardPoint.X - _boardRect.X) / _scale - BoardOrigin;
                    float fy = (boardPoint.Y - _boardRect.Y) / _scale - BoardOrigin;
                    int displayFile = (int)MathF.Floor(fx / BoardCell + 0.5f);
                    int displayRank = (int)MathF.Floor(fy / BoardCell + 0.5f);
                    int file = _match.Flipped ? 8 - displayFile : displayFile;
                    int rank = _match.Flipped ? displayRank : 9 - displayRank;
                    Square sq = new Square(file, rank);
                    if (RulesTypes.InBounds(sq))
                    {
                        _match.FocusSquare = sq;
                        _match.OnSquare(sq);
                    }
                }
            }

            if (KInputMgr.GetKeyDown(Keys.ArrowLeft)) _match.MoveFocus(-1, 0);
            if (KInputMgr.GetKeyDown(Keys.ArrowRight)) _match.MoveFocus(1, 0);
            if (KInputMgr.GetKeyDown(Keys.ArrowUp)) _match.MoveFocus(0, _match.Flipped ? 1 : -1);
            if (KInputMgr.GetKeyDown(Keys.ArrowDown)) _match.MoveFocus(0, _match.Flipped ? -1 : 1);
            if (KInputMgr.GetKeyDown(Keys.Enter) || KInputMgr.GetKeyDown(Keys.Space)) _match.ConfirmFocus();
            if (KInputMgr.GetKeyDown(Keys.Escape)) _match.CancelSelection();
            if (KInputMgr.GetKeyDown(Keys.KeyU)) _match.Undo();
            if (KInputMgr.GetKeyDown(Keys.KeyN)) _match.StartNewGame();
            if (KInputMgr.GetKeyDown(Keys.KeyH)) _match.ShowHint();
            if (KInputMgr.GetKeyDown(Keys.KeyF)) _match.ToggleFlip();
            if (KInputMgr.GetKeyDown(Keys.KeyA)) _match.ToggleAnalysis();
            for (int d = 1; d <= MatchController.Levels.Length; d++)
            {
                if (KInputMgr.GetKeyDown((Keys)((int)Keys.Digit1 + (d - 1)))) _match.Difficulty = d;
            }
        }

        private Vector2 SquarePoint(Square square)
        {
            int df = _match.Flipped ? 8 - square.File : square.File;
            int dr = _match.Flipped ? square.Rank : 9 - square.Rank;
            return new Vector2(
                _boardRect.X + (BoardOrigin + df * BoardCell) * _scale,
                _boardRect.Y + (BoardOrigin + dr * BoardCell) * _scale);
        }
    }
}
