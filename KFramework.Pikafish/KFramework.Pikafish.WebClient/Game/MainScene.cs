using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 象棋主场景：完整复刻 pikafish-js demo 的页面布局（顶栏 / 棋盘 / 侧栏四面板 / 页脚 / 加载层 / 提示条），
    /// 上层逻辑来自移植的 C# 规则与引擎会话，渲染底层使用 KFramework.MonoGameExtend。
    /// </summary>
    public sealed class MainScene : KSceneBase
    {
        private const float BoardOrigin = 60f;
        private const float BoardCell = 97.5f;
        private const float BoardWidth = 900f;
        private const float BoardHeight = 1000f;
        private const int SidebarWidth = 336;
        private const int Gap = 18;

        private readonly MatchController _match = new MatchController();
        private readonly List<(Rectangle Rect, Action Action, Func<bool> Enabled)> _clickables =
            new List<(Rectangle, Action, Func<bool>)>();

        private Texture2D _white = null!;
        private Texture2D _round = null!;
        private Texture2D _piece = null!;
        private IFont _body = null!;
        private IFont _small = null!;
        private IFont _heading = null!;
        private IFont _display = null!;
        private IFont _eval = null!;
        private IFont _pieceFont = null!;

        private Rectangle _boardPanel;
        private Rectangle _boardFrame;
        private Rectangle _boardRect;
        private Rectangle _sidebar;
        private float _scale;
        private int _mainY;

        public override async Task LoadContentAsync()
        {
            await Task.CompletedTask;
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            _white = gd.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            _round = UiTheme.CreateRoundTexture(gd, 32, 8);
            _piece = UiTheme.CreatePieceTexture(gd, 64);
            _body = new SpriteFont(13f);
            _small = new SpriteFont(11f);
            _heading = new SpriteFont(15f);
            _display = new SpriteFont(22f);
            _eval = new SpriteFont(27f);
            _pieceFont = new SpriteFont(26f);

            MatchController engineOptionsOwner = _match;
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
                NetSha256 = "810ef8ecb0d0697755deac0a1d956296d762132f63b74fc4f8658f2ec5203f5b",
            };
            await engineOptionsOwner.InitializeAsync(options);
        }

        public override void Update()
        {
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

            SpriteBatch batch = KSceneMgr.SpriteBatch;
            batch.Begin();
            UiTheme.Rect(batch, _white, new Rectangle(0, 0, vw, vh), UiTheme.Bg);
            UiTheme.Rect(batch, _white, new Rectangle(0, vh - 120, vw, 120), UiTheme.BgDeep);

            DrawTopbar(batch, vw);
            int y = _mainY;
            DrawBoardPanel(batch, y);
            DrawSidebar(batch, y);
            DrawFooter(batch, vw, vh);
            DrawToast(batch, vw, vh);
            if (_match.Loading) DrawLoading(batch, vw, vh);
            batch.End();

            base.Draw();
        }

        private void ComputeLayout(int vw, int vh)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            _mainY = 98;

            _sidebar = new Rectangle(pageX + pageW - SidebarWidth, _mainY, SidebarWidth, Math.Max(200, vh - _mainY - 60));
            _boardPanel = new Rectangle(pageX, _mainY, pageW - SidebarWidth - Gap, Math.Max(200, vh - _mainY - 60));
            _clickables.Clear();

            int frameW = Math.Min(_boardPanel.Width - 32, 660);
            int availableH = _boardPanel.Height - 46 - 58;
            int frameH = (int)(frameW * 10f / 9f) + 20;
            if (frameH > availableH && availableH > 140)
            {
                frameH = availableH;
                frameW = (int)((frameH - 20) * 9f / 10f);
            }
            int frameX = _boardPanel.X + (_boardPanel.Width - frameW) / 2;
            int frameY = _boardPanel.Y + 46;
            _boardFrame = new Rectangle(frameX, frameY, frameW, frameH);
            _boardRect = new Rectangle(frameX + 10, frameY + 10, frameW - 20, frameH - 20);
            _scale = _boardRect.Width / BoardWidth;
        }

        private void DrawTopbar(SpriteBatch batch, int vw)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            UiTheme.RoundRect(batch, _round, new Rectangle(pageX, 30, 48, 48), new Color(183, 58, 44));
            UiTheme.DrawTextCenter(batch, _display, "象", pageX + 24, 36, new Color(251, 235, 209));
            UiTheme.DrawText(batch, _display, "Pikafish 象棋", pageX + 61, 32);
            UiTheme.DrawText(batch, _small, "浏览器内的中国象棋引擎", pageX + 62, 62, UiTheme.Muted);
            UiTheme.DrawText(batch, _small, "GPL", pageX + pageW - 20, 46, UiTheme.Muted);
        }

        private void DrawBoardPanel(SpriteBatch batch, int y)
        {
            UiTheme.RoundRect(batch, _round, _boardPanel, UiTheme.Panel);
            UiTheme.Border(batch, _white, _boardPanel, UiTheme.Line);

            // 顶栏：黑方 / 行棋 / 红方
            UiTheme.DrawText(batch, _small, "● 黑方", _boardPanel.X + 16, y + 14,
                _match.Game.Turn == Side.Black ? UiTheme.Text : UiTheme.Muted);
            string turnText = _match.Game.Status().Over ? "对局结束"
                : _match.Thinking ? "引擎思考中"
                : (_match.Game.Turn == Side.Red ? "红方行棋" : "黑方行棋");
            UiTheme.DrawTextCenter(batch, _small, turnText, _boardPanel.X + _boardPanel.Width / 2f, y + 14, UiTheme.Muted);
            UiTheme.DrawTextRight(batch, _small, "红方 ●", _boardPanel.X + _boardPanel.Width - 16, y + 14,
                _match.Game.Turn == Side.Red ? UiTheme.Text : UiTheme.Muted);

            // 棋盘外框与木质底
            UiTheme.RoundRect(batch, _round, _boardFrame, UiTheme.BoardFrame);
            UiTheme.Border(batch, _white, _boardFrame, new Color(94, 58, 28, 90));
            UiTheme.Rect(batch, _white, _boardRect, UiTheme.BoardWood);
            DrawBoardLines(batch);
            DrawPieces(batch);
            DrawMoveMarks(batch);

            // 底栏：状态 + 工具按钮
            int fy = _boardFrame.Bottom + 12;
            Color dot = _match.Thinking ? UiTheme.Gold
                : _match.Game.Status().Over ? UiTheme.Red
                : _match.Game.Status().InCheck ? UiTheme.Red : UiTheme.Green;
            UiTheme.Rect(batch, _white, new Rectangle(_boardPanel.X + 16, fy + 4, 8, 8), dot);
            UiTheme.DrawText(batch, _small, StatusText(), _boardPanel.X + 32, fy + 1, UiTheme.Muted);

            int bx = _boardPanel.Right - 16 - 3 * 76;
            AddButton(batch, "悔棋", new Rectangle(bx, fy - 4, 72, 30), () => _match.Undo(),
                () => !_match.Thinking && _match.Game.History.Count > 0);
            AddButton(batch, "提示", new Rectangle(bx + 78, fy - 4, 72, 30), () => _match.ShowHint(),
                () => _match.EngineReady && !_match.Thinking && !_match.Game.Status().Over);
            AddButton(batch, "翻转", new Rectangle(bx + 156, fy - 4, 72, 30), () => _match.ToggleFlip());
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

            for (int r = 0; r < 10; r++)
            {
                UiTheme.DrawLine(batch, _white, P(0, r), P(8, r), UiTheme.BoardLine, 2.1f * _scale);
            }
            for (int c = 0; c < 9; c++)
            {
                if (c == 0 || c == 8)
                {
                    UiTheme.DrawLine(batch, _white, P(c, 0), P(c, 9), UiTheme.BoardLine, 2.1f * _scale);
                }
                else
                {
                    UiTheme.DrawLine(batch, _white, P(c, 0), P(c, 4), UiTheme.BoardLine, 2.1f * _scale);
                    UiTheme.DrawLine(batch, _white, P(c, 5), P(c, 9), UiTheme.BoardLine, 2.1f * _scale);
                }
            }

            UiTheme.DrawLine(batch, _white, P(3, 0), P(5, 2), UiTheme.BoardLine, 2.1f * _scale);
            UiTheme.DrawLine(batch, _white, P(5, 0), P(3, 2), UiTheme.BoardLine, 2.1f * _scale);
            UiTheme.DrawLine(batch, _white, P(3, 7), P(5, 9), UiTheme.BoardLine, 2.1f * _scale);
            UiTheme.DrawLine(batch, _white, P(5, 7), P(3, 9), UiTheme.BoardLine, 2.1f * _scale);

            Vector2 riverL = P(1.5f, 4.5f);
            Vector2 riverR = P(6.5f, 4.5f);
            UiTheme.DrawTextCenter(batch, _heading, "楚 河", riverL.X, riverL.Y - _heading.LineSpacing / 2f,
                new Color(96, 58, 25, 165));
            UiTheme.DrawTextCenter(batch, _heading, "汉 界", riverR.X, riverR.Y - _heading.LineSpacing / 2f,
                new Color(96, 58, 25, 165));

            int[] files = { 1, 7, 1, 7 };
            int[] ranks = { 2, 2, 7, 7 };
            for (int i = 0; i < files.Length; i++)
            {
                Vector2 c = P(files[i], 9 - ranks[i]);
                float arm = 12 * _scale;
                Color mark = new Color(96, 58, 25, 120);
                UiTheme.DrawLine(batch, _white, c + new Vector2(-arm, -arm + 5 * _scale), c + new Vector2(-arm, -arm), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(-arm, -arm), c + new Vector2(-arm + 5 * _scale, -arm), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(arm, -arm + 5 * _scale), c + new Vector2(arm, -arm), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(arm, -arm), c + new Vector2(arm - 5 * _scale, -arm), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(-arm, arm - 5 * _scale), c + new Vector2(-arm, arm), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(-arm, arm), c + new Vector2(-arm + 5 * _scale, arm), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(arm, arm - 5 * _scale), c + new Vector2(arm, arm), mark, 2f * _scale);
                UiTheme.DrawLine(batch, _white, c + new Vector2(arm, arm), c + new Vector2(arm - 5 * _scale, arm), mark, 2f * _scale);
            }
        }

        private void DrawPieces(SpriteBatch batch)
        {
            Piece?[,] board = _match.Game.Position.Board;
            int size = (int)(BoardCell * 0.84f * _scale);
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = board[rank, file];
                    if (!piece.HasValue) continue;
                    Vector2 center = SquarePoint(new Square(file, rank));
                    batch.Draw(_piece, new Rectangle((int)(center.X - size / 2f), (int)(center.Y - size / 2f), size, size),
                        null, Color.White);
                    string glyph = RulesTypes.PieceName(piece.Value);
                    Vector2 tsize = _pieceFont.MeasureString(glyph);
                    batch.DrawString(_pieceFont, glyph,
                        new Vector2(center.X - tsize.X / 2f, center.Y - tsize.Y / 2f - 2f),
                        piece.Value.Side == Side.Red ? UiTheme.Red : UiTheme.Ink);
                }
            }
        }

        private void DrawMoveMarks(SpriteBatch batch)
        {
            MoveRecord? last = _match.Game.LastMove;
            if (last != null)
            {
                DashedCircle(batch, SquarePoint(last.Move.From), BoardCell * 0.39f * _scale,
                    new Color(96, 58, 25, 70));
                DashedCircle(batch, SquarePoint(last.Move.To), BoardCell * 0.39f * _scale,
                    new Color(169, 46, 36, 80));
            }

            if (_match.Selected.HasValue)
            {
                UiTheme.Circle(batch, _white, SquarePoint(_match.Selected.Value), BoardCell * 0.49f * _scale,
                    new Color(169, 46, 36, 190), 2.5f);
            }
            foreach (Move move in _match.LegalTargets)
            {
                Vector2 c = SquarePoint(move.To);
                bool occupied = _match.Game.Position.Board[move.To.Rank, move.To.File].HasValue;
                if (occupied)
                {
                    UiTheme.Circle(batch, _white, c, BoardCell * 0.47f * _scale,
                        new Color(57, 116, 90, 170), 3f);
                }
                else
                {
                    float r = BoardCell * 0.085f * _scale;
                    UiTheme.Rect(batch, _white, new Rectangle((int)(c.X - r), (int)(c.Y - r), (int)(r * 2), (int)(r * 2)),
                        new Color(57, 116, 90, 180));
                }
            }
            if (_match.HintMove.HasValue)
            {
                Vector2 a = SquarePoint(_match.HintMove.Value.From);
                Vector2 b = SquarePoint(_match.HintMove.Value.To);
                UiTheme.DrawLine(batch, _white, a, b, new Color(169, 46, 36, 190), 5f * _scale);
                UiTheme.Circle(batch, _white, b, 12 * _scale, new Color(169, 46, 36, 190), 3f);
            }
            if (_match.BoardFocused)
            {
                Vector2 f = SquarePoint(_match.FocusSquare);
                UiTheme.Circle(batch, _white, f, BoardCell * 0.52f * _scale,
                    new Color(169, 46, 36, 110), 2f);
            }

            GameStatus status = _match.Game.Status();
            if (!status.Over && status.InCheck)
            {
                Square? king = BoardTools.FindKing(_match.Game.Position.Board, _match.Game.Turn);
                if (king.HasValue)
                {
                    UiTheme.Circle(batch, _white, SquarePoint(king.Value), BoardCell * 0.52f * _scale,
                        new Color(169, 46, 36, 220), 3f);
                }
            }
        }

        private void DashedCircle(SpriteBatch batch, Vector2 center, float radius, Color color)
        {
            const int segments = 30;
            for (int i = 0; i < segments; i += 2)
            {
                float a0 = i * MathF.PI * 2f / segments;
                float a1 = (i + 1) * MathF.PI * 2f / segments;
                UiTheme.DrawLine(batch, _white,
                    new Vector2(center.X + MathF.Cos(a0) * radius, center.Y + MathF.Sin(a0) * radius),
                    new Vector2(center.X + MathF.Cos(a1) * radius, center.Y + MathF.Sin(a1) * radius),
                    color, 3f * _scale);
            }
        }

        private void DrawSidebar(SpriteBatch batch, int y)
        {
            int h1 = 252;
            int h2 = 300;
            int h3 = 150;
            int h4 = 168;
            int available = _sidebar.Height - Gap * 3;
            int total = h1 + h2 + h3 + h4;
            if (available < total && available > 300)
            {
                h1 = h1 * available / total;
                h2 = h2 * available / total;
                h3 = h3 * available / total;
                h4 = available - h1 - h2 - h3;
            }
            DrawGamePanel(batch, new Rectangle(_sidebar.X, y, _sidebar.Width, h1));
            DrawEnginePanel(batch, new Rectangle(_sidebar.X, y + h1 + Gap, _sidebar.Width, h2));
            DrawAnalysisPanel(batch, new Rectangle(_sidebar.X, y + h1 + h2 + Gap * 2, _sidebar.Width, h3));
            DrawMovesPanel(batch, new Rectangle(_sidebar.X, y + h1 + h2 + h3 + Gap * 3, _sidebar.Width, h4));
        }

        private void PanelBase(SpriteBatch batch, Rectangle rect, string title, string? badge)
        {
            UiTheme.RoundRect(batch, _round, rect, UiTheme.Panel);
            UiTheme.Border(batch, _white, rect, UiTheme.Line);
            UiTheme.DrawText(batch, _heading, title, rect.X + 16, rect.Y + 14);
            if (!string.IsNullOrEmpty(badge))
            {
                Vector2 size = _small.MeasureString(badge);
                UiTheme.RoundRect(batch, _round, new Rectangle(rect.Right - 16 - (int)size.X - 18, rect.Y + 11,
                    (int)size.X + 18, 23), new Color(120, 90, 58, 18));
                UiTheme.DrawText(batch, _small, badge, rect.Right - 16 - (int)size.X - 9, rect.Y + 15, UiTheme.Muted);
            }
        }

        private void DrawGamePanel(SpriteBatch batch, Rectangle rect)
        {
            PanelBase(batch, rect, "对局", Math.Max(1, (_match.Game.History.Count + 1) / 2) + " 回合");
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 48;

            UiTheme.DrawText(batch, _small, "难度", x, y, UiTheme.Muted);
            y += 17;
            string level = MatchController.Levels[_match.Difficulty - 1].Name;
            Rectangle sel = new Rectangle(x, y, w, 38);
            UiTheme.RoundRect(batch, _round, sel, UiTheme.PanelSolid);
            UiTheme.Border(batch, _white, sel, UiTheme.Line);
            UiTheme.DrawText(batch, _body, level, x + 12, y + 10);
            UiTheme.DrawText(batch, _small, "▾", sel.Right - 20, y + 12, UiTheme.Muted);
            AddButton(batch, sel, () =>
            {
                _match.Difficulty = _match.Difficulty >= MatchController.Levels.Length ? 1 : _match.Difficulty + 1;
            });
            y += 50;

            UiTheme.DrawText(batch, _small, "执子", x, y, UiTheme.Muted);
            y += 17;
            Rectangle redRect = new Rectangle(x, y, w / 2 - 3, 32);
            Rectangle blackRect = new Rectangle(x + w / 2 + 3, y, w / 2 - 3, 32);
            AddButton(batch, redRect, () => _match.SetPlayerColor(Side.Red), active: _match.PlayerColor == Side.Red);
            AddButton(batch, blackRect, () => _match.SetPlayerColor(Side.Black), active: _match.PlayerColor == Side.Black);
            UiTheme.DrawTextCenter(batch, _small, "红方", redRect.X + redRect.Width / 2f, y + 9,
                _match.PlayerColor == Side.Red ? UiTheme.Text : UiTheme.Muted);
            UiTheme.DrawTextCenter(batch, _small, "黑方", blackRect.X + blackRect.Width / 2f, y + 9,
                _match.PlayerColor == Side.Black ? UiTheme.Text : UiTheme.Muted);
            y += 44;

            Rectangle primary = new Rectangle(x, y, w, 40);
            UiTheme.RoundRect(batch, _round, primary, new Color(181, 58, 45));
            UiTheme.DrawTextCenter(batch, _body, "新开一局", primary.X + primary.Width / 2f, y + 11, new Color(255, 242, 220));
            AddButton(batch, primary, () => _match.StartNewGame());
        }

        private void DrawEnginePanel(SpriteBatch batch, Rectangle rect)
        {
            string badge = _match.EngineReady ? Caps.BuildLabel(_match.Engine!.Build) : "加载中";
            PanelBase(batch, rect, "引擎", badge);
            int x = rect.X + 16;
            int w = rect.Width - 32;
            int y = rect.Y + 48;

            DrawSelectRow(batch, x, ref y, w, "网络", _match.VariantChoice, () => _match.CycleVariant());
            DrawSelectRow(batch, x, ref y, w, "构建", _match.BuildChoice, () => _match.CycleBuild());
            UiTheme.DrawText(batch, _small, "切换网络或构建会重新初始化引擎；网络与构建是一套的。", x, y, UiTheme.Muted);
            y += 24;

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
                UiTheme.DrawText(batch, _small, stats[i, 0], x, y, UiTheme.Muted);
                UiTheme.DrawTextRight(batch, _small, stats[i, 1], x + w, y);
                UiTheme.DrawLine(batch, _white, new Vector2(x, y + 16), new Vector2(x + w, y + 16), UiTheme.Line);
                y += 22;
            }
            UiTheme.DrawText(batch, _small, "首次加载需要下载 NNUE 权重，之后会优先从缓存读取。", x, y + 2, UiTheme.Muted);
        }

        private void DrawSelectRow(SpriteBatch batch, int x, ref int y, int w, string label, string value, Action action)
        {
            UiTheme.DrawText(batch, _small, label, x, y, UiTheme.Muted);
            y += 17;
            Rectangle sel = new Rectangle(x, y, w, 36);
            UiTheme.RoundRect(batch, _round, sel, UiTheme.PanelSolid);
            UiTheme.Border(batch, _white, sel, UiTheme.Line);
            UiTheme.DrawText(batch, _body, value, x + 12, y + 9);
            UiTheme.DrawText(batch, _small, "▾", sel.Right - 20, y + 11, UiTheme.Muted);
            AddButton(batch, sel, action);
            y += 46;
        }

        private void DrawAnalysisPanel(SpriteBatch batch, Rectangle rect)
        {
            PanelBase(batch, rect, "分析", null);
            int x = rect.X + 16;
            int y = rect.Y + 46;

            Rectangle track = new Rectangle(rect.Right - 54, rect.Y + 15, 38, 22);
            UiTheme.RoundRect(batch, _round, track, _match.AnalysisOn ? UiTheme.Green : new Color(120, 90, 58, 55));
            int thumbX = _match.AnalysisOn ? track.Right - 19 : track.X + 3;
            UiTheme.RoundRect(batch, _round, new Rectangle(thumbX, track.Y + 3, 16, 16), UiTheme.PanelSolid);
            AddButton(batch, track, () => _match.ToggleAnalysis(), () => _match.EngineReady);

            AnalysisInfo? primary = _match.LatestInfo;
            if (_match.AnalysisRows.Count > 0)
            {
                int key = 0;
                foreach (KeyValuePair<int, AnalysisInfo> kv in _match.AnalysisRows)
                {
                    if (key == 0 || kv.Key < key) key = kv.Key;
                }
                primary = _match.AnalysisRows[key];
            }
            UiTheme.DrawText(batch, _eval, primary != null ? MatchController.FormatScore(primary) : "--", x, y);
            string meta = primary == null
                ? (_match.EngineReady ? "等待分析" : "引擎加载中")
                : (primary.Depth.HasValue ? "深度 " + primary.Depth : "分析中")
                  + (primary.Nps.HasValue ? " · " + MatchController.FormatNps(primary.Nps.Value) : "");
            UiTheme.DrawText(batch, _small, meta, x + 92, y + 14, UiTheme.Muted);
            y += 40;

            if (primary == null)
            {
                UiTheme.DrawText(batch, _small, "开启分析后显示引擎主变。", x, y, UiTheme.Muted);
                return;
            }
            int row = 0;
            foreach (KeyValuePair<int, AnalysisInfo> kv in _match.AnalysisRows)
            {
                if (row >= 2) break;
                string pv = _match.PvToChinese(kv.Value.Pv);
                UiTheme.DrawText(batch, _small, kv.Key.ToString(), x, y, UiTheme.Gold);
                UiTheme.DrawText(batch, _small, MatchController.FormatScore(kv.Value), x + 20, y, UiTheme.Red);
                UiTheme.DrawText(batch, _small, string.IsNullOrEmpty(pv) ? "计算中…" : pv, x + 70, y, UiTheme.Muted);
                UiTheme.DrawLine(batch, _white, new Vector2(x, y + 15), new Vector2(rect.Right - 16, y + 15), UiTheme.Line);
                y += 20;
                row++;
            }
        }

        private void DrawMovesPanel(SpriteBatch batch, Rectangle rect)
        {
            GameStatus status = _match.Game.Status();
            PanelBase(batch, rect, "棋谱", status.Over ? MatchController.ResultSentence(status) : null);
            int x = rect.X + 16;
            int y = rect.Y + 48;
            IReadOnlyList<MoveRecord> history = _match.Game.History;
            if (history.Count == 0)
            {
                UiTheme.DrawText(batch, _small, "尚未行棋", x, y, UiTheme.Muted);
                return;
            }
            int maxRows = Math.Max(1, (rect.Bottom - 16 - y) / 24);
            int start = Math.Max(0, (history.Count + 1) / 2 - maxRows);
            for (int i = start * 2; i < history.Count; i += 2)
            {
                UiTheme.DrawText(batch, _small, (i / 2 + 1).ToString(), x, y, UiTheme.Muted);
                if (i < history.Count)
                {
                    UiTheme.DrawText(batch, _body, history[i].Notation, x + 34, y - 1);
                    UiTheme.DrawText(batch, _small, history[i].Ucci, x + 110, y + 1, UiTheme.Muted);
                }
                if (i + 1 < history.Count)
                {
                    UiTheme.DrawText(batch, _body, history[i + 1].Notation, x + 164, y - 1);
                    UiTheme.DrawText(batch, _small, history[i + 1].Ucci, x + 240, y + 1, UiTheme.Muted);
                }
                UiTheme.DrawLine(batch, _white, new Vector2(x, y + 18), new Vector2(rect.Right - 16, y + 18), UiTheme.Line);
                y += 24;
            }
        }

        private void DrawFooter(SpriteBatch batch, int vw, int vh)
        {
            int pageW = Math.Min(1180, vw - 32);
            int pageX = Math.Max(16, (vw - pageW) / 2);
            UiTheme.DrawText(batch, _small, "Pikafish WebAssembly · 浏览器内推理，不发送棋局数据", pageX, vh - 32, UiTheme.Muted);
            UiTheme.DrawText(batch, _small, "项目源码 · 上游引擎 · AGPL-3.0 · 基准测试 · 项目文档", pageX, vh - 18, UiTheme.Muted);
        }

        private void DrawToast(SpriteBatch batch, int vw, int vh)
        {
            if (string.IsNullOrEmpty(_match.ToastMessage) || Environment.TickCount64 >= _match.ToastExpireMs) return;
            Vector2 size = _body.MeasureString(_match.ToastMessage);
            Rectangle rect = new Rectangle((int)(vw / 2f - (size.X + 32) / 2f), vh - 70,
                (int)(size.X + 32), 40);
            UiTheme.RoundRect(batch, _round, rect, UiTheme.PanelSolid);
            UiTheme.Border(batch, _white, rect, UiTheme.Line);
            UiTheme.DrawTextCenter(batch, _body, _match.ToastMessage, vw / 2f, rect.Y + 10);
        }

        private void DrawLoading(SpriteBatch batch, int vw, int vh)
        {
            UiTheme.Rect(batch, _white, new Rectangle(0, 0, vw, vh), new Color(244, 234, 216, 205));
            Rectangle card = new Rectangle(vw / 2 - 180, vh / 2 - 130, 360, 260);
            UiTheme.RoundRect(batch, _round, card, UiTheme.PanelSolid);
            UiTheme.Border(batch, _white, card, UiTheme.Line);
            UiTheme.RoundRect(batch, _round, new Rectangle(card.X + 151, card.Y + 22, 58, 58), new Color(183, 58, 44));
            UiTheme.DrawTextCenter(batch, _display, "象", card.X + 180, card.Y + 30, new Color(251, 235, 209));
            UiTheme.DrawTextCenter(batch, _heading, "正在加载 Pikafish", vw / 2f, card.Y + 94);
            UiTheme.DrawTextCenter(batch, _small, _match.LoadingText, vw / 2f, card.Y + 124, UiTheme.Muted);
            Rectangle track = new Rectangle(card.X + 30, card.Y + 154, 300, 10);
            UiTheme.RoundRect(batch, _round, track, new Color(120, 90, 58, 45));
            UiTheme.RoundRect(batch, _round,
                new Rectangle(track.X, track.Y, Math.Max(4, (int)(track.Width * _match.LoadProgress)), 10), UiTheme.Gold);
            UiTheme.DrawTextCenter(batch, _small, _match.LoadingDetail, vw / 2f, card.Y + 182, UiTheme.Muted);
            UiTheme.DrawTextCenter(batch, _small, "首次加载约 48 MB，之后会从缓存读取。", vw / 2f, card.Y + 206, UiTheme.Muted);
        }

        private void AddButton(SpriteBatch batch, Rectangle rect, Action action,
            Func<bool>? enabled = null, bool active = false)
        {
            if (active) UiTheme.RoundRect(batch, _round, rect, new Color(255, 250, 240));
            if (enabled == null || enabled()) _clickables.Add((rect, action, enabled ?? (() => true)));
        }

        private void AddButton(SpriteBatch batch, string text, Rectangle rect, Action action,
            Func<bool>? enabled = null)
        {
            bool ok = enabled == null || enabled();
            UiTheme.Button(batch, _round, _white, rect, text, _small, ok, false,
                ok ? UiTheme.PanelSolid : null);
            if (ok) _clickables.Add((rect, action, enabled ?? (() => true)));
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
                if (_boardRect.Contains(mp))
                {
                    float fx = (mp.X - _boardRect.X) / _scale - BoardOrigin;
                    float fy = (mp.Y - _boardRect.Y) / _scale - BoardOrigin;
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
