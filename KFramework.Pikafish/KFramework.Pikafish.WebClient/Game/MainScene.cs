using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 象棋主场景：由 <see cref="KSceneMgr"/> 驱动 Update/Draw。
    /// 上层逻辑来自 pikafish-js（规则 / UCI / 对局编排），渲染底层使用 KFramework.MonoGameExtend。
    /// </summary>
    public sealed class MainScene : KSceneBase
    {
        private const int GridCols = 9;
        private const int GridRows = 10;
        private const int TextureSize = 64;

        private readonly MatchController _match = new MatchController();
        private readonly List<(Rectangle Rect, Action Action)> _buttons = new List<(Rectangle, Action)>();

        private Texture2D _white = null!;
        private Texture2D _redPiece = null!;
        private Texture2D _blackPiece = null!;
        private IFont _font = null!;
        private IFont _smallFont = null!;

        private int _cell;
        private int _originX;
        private int _originY;
        private int _panelX;

        public override async Task LoadContentAsync()
        {
            await Task.CompletedTask;
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            _white = gd.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            _redPiece = MakePieceTexture(gd, new Color(150, 32, 28), new Color(248, 232, 198));
            _blackPiece = MakePieceTexture(gd, new Color(38, 42, 52), new Color(248, 232, 198));
            _font = KDefaultRes.DefaultSpriteFont;
            _smallFont = new SpriteFont(15f);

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
                Build = "auto",
            };
            await _match.InitializeAsync(options);
        }

        public override void Update()
        {
            _match.Pump();
            HandleInput();
            base.Update();
        }

        public override void Draw()
        {
            SpriteBatch batch = KSceneMgr.SpriteBatch;
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            int vw = gd.Viewport.Width;
            int vh = gd.Viewport.Height;

            int panelW = vw >= 900 ? 300 : 0;
            int boardAreaW = vw - panelW;
            _cell = Math.Max(28, Math.Min((boardAreaW - 80) / (GridCols - 1), (vh - 120) / (GridRows - 1)));
            int boardW = _cell * (GridCols - 1);
            int boardH = _cell * (GridRows - 1);
            _originX = (boardAreaW - boardW) / 2;
            _originY = (vh - boardH) / 2;
            int pad = Math.Max(24, _cell / 2);
            _panelX = boardAreaW + 14;

            batch.Begin();
            batch.Draw(_white, new Rectangle(0, 0, vw, vh), null, new Color(12, 14, 24));
            DrawBoard(batch, pad, boardW, boardH);
            DrawPieces(batch);
            DrawHighlights(batch);
            if (panelW > 0) DrawPanel(batch, vh, panelW);
            DrawTopBar(batch);
            batch.End();

            base.Draw();
        }

        private void DrawBoard(SpriteBatch batch, int pad, int boardW, int boardH)
        {
            Color lineColor = new Color(96, 66, 38);
            Color boardColor = new Color(226, 186, 122);
            batch.Draw(_white, new Rectangle(_originX - pad, _originY - pad, boardW + pad * 2, boardH + pad * 2), null, boardColor);

            Vector2 At(int c, int r)
            {
                return new Vector2(_originX + c * _cell, _originY + r * _cell);
            }

            for (int r = 0; r < GridRows; r++) DrawLine(batch, At(0, r), At(GridCols - 1, r), lineColor);
            for (int c = 0; c < GridCols; c++)
            {
                if (c == 0 || c == GridCols - 1) DrawLine(batch, At(c, 0), At(c, GridRows - 1), lineColor);
                else
                {
                    DrawLine(batch, At(c, 0), At(c, 4), lineColor);
                    DrawLine(batch, At(c, 5), At(c, GridRows - 1), lineColor);
                }
            }

            DrawLine(batch, At(3, 0), At(5, 2), lineColor);
            DrawLine(batch, At(5, 0), At(3, 2), lineColor);
            DrawLine(batch, At(3, 7), At(5, 9), lineColor);
            DrawLine(batch, At(5, 7), At(3, 9), lineColor);

            batch.DrawString(_font, "楚 河", new Vector2(_originX + _cell * 1.6f, _originY + _cell * 4.2f), lineColor);
            batch.DrawString(_font, "汉 界", new Vector2(_originX + _cell * 5.4f, _originY + _cell * 4.2f), lineColor);
        }

        private void DrawPieces(SpriteBatch batch)
        {
            Piece?[,] board = _match.Game.Position.Board;
            int pieceSize = (int)(_cell * 0.88f);
            for (int rank = 0; rank < GridRows; rank++)
            {
                for (int file = 0; file < GridCols; file++)
                {
                    Piece? piece = board[rank, file];
                    if (!piece.HasValue) continue;
                    Square square = new Square(file, rank);
                    Vector2 center = ScreenCenter(square);
                    Texture2D tex = piece.Value.Side == Side.Red ? _redPiece : _blackPiece;
                    batch.Draw(tex, new Rectangle(
                        (int)(center.X - pieceSize / 2f), (int)(center.Y - pieceSize / 2f), pieceSize, pieceSize), null, Color.White);

                    string glyph = RulesTypes.PieceName(piece.Value);
                    Vector2 size = _font.MeasureString(glyph);
                    Color textColor = piece.Value.Side == Side.Red ? new Color(158, 28, 24) : new Color(28, 32, 42);
                    batch.DrawString(_font, glyph, new Vector2(center.X - size.X / 2f, center.Y - size.Y / 2f - 2f), textColor);
                }
            }
        }

        private void DrawHighlights(SpriteBatch batch)
        {
            int dot = Math.Max(6, _cell / 7);
            MoveRecord? last = _match.Game.LastMove;
            if (last != null)
            {
                DrawRing(batch, last.Move.From, new Color(240, 190, 60, 170));
                DrawRing(batch, last.Move.To, new Color(240, 190, 60, 170));
            }
            if (_match.Selected.HasValue)
            {
                DrawRing(batch, _match.Selected.Value, new Color(70, 200, 120, 220));
                foreach (Move move in _match.LegalTargets)
                {
                    Vector2 center = ScreenCenter(move.To);
                    batch.Draw(_white, new Rectangle((int)(center.X - dot / 2f), (int)(center.Y - dot / 2f), dot, dot),
                        null, new Color(50, 180, 90, 180));
                }
            }
            if (_match.HintMove.HasValue)
            {
                DrawRing(batch, _match.HintMove.Value.From, new Color(90, 180, 255, 220));
                DrawLine(batch, ScreenCenter(_match.HintMove.Value.From), ScreenCenter(_match.HintMove.Value.To),
                    new Color(90, 180, 255, 190), 3f);
            }
        }

        private void DrawRing(SpriteBatch batch, Square square, Color color)
        {
            Vector2 center = ScreenCenter(square);
            float r = _cell * 0.46f;
            const int segments = 24;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * MathF.PI * 2f / segments;
                float a1 = (i + 1) * MathF.PI * 2f / segments;
                DrawLine(batch,
                    new Vector2(center.X + MathF.Cos(a0) * r, center.Y + MathF.Sin(a0) * r),
                    new Vector2(center.X + MathF.Cos(a1) * r, center.Y + MathF.Sin(a1) * r),
                    color, 2.5f);
            }
        }

        private void DrawTopBar(SpriteBatch batch)
        {
            batch.DrawString(_font, "KFramework.Pikafish", new Vector2(16, 12), new Color(126, 200, 255));
            string status = _match.Thinking ? "引擎思考中…" : MatchController.ResultSentence(_match.Game.Status());
            batch.DrawString(_smallFont, status, new Vector2(16, 42), new Color(220, 226, 240));
            if (!string.IsNullOrEmpty(_match.ErrorMessage))
                batch.DrawString(_smallFont, _match.ErrorMessage, new Vector2(16, 62), new Color(255, 120, 110));
        }

        private void DrawPanel(SpriteBatch batch, int vh, int panelW)
        {
            _buttons.Clear();
            batch.Draw(_white, new Rectangle(_panelX - 10, 0, panelW, vh), null, new Color(18, 22, 34));

            float y = 16;
            batch.DrawString(_font, "引擎", new Vector2(_panelX, y), new Color(126, 200, 255));
            y += 28;
            batch.DrawString(_smallFont, _match.StatusMessage, new Vector2(_panelX, y), new Color(200, 210, 230));
            y += 24;
            if (_match.Engine?.InfoReady != null)
            {
                ReadyInfo info = _match.Engine.InfoReady;
                batch.DrawString(_smallFont,
                    $"{Caps.BuildLabel(info.Build)} · {info.Threads}线程 · Hash {info.HashMB}MB · 权重 {MatchController.FormatBytes(info.NetBytes)}",
                    new Vector2(_panelX, y), new Color(150, 164, 190));
                y += 22;
            }
            if (_match.LatestInfo != null)
            {
                AnalysisInfo info = _match.LatestInfo;
                batch.DrawString(_smallFont,
                    $"深度 {info.Depth} · 得分 {MatchController.FormatScore(info)} · {MatchController.FormatNps(info.Nps ?? 0)}",
                    new Vector2(_panelX, y), new Color(150, 220, 180));
                y += 22;
                string pv = _match.PvToChinese(info.Pv);
                if (!string.IsNullOrEmpty(pv)) DrawWrapped(batch, pv, _panelX, ref y, panelW - 20, 2);
                y += 8;
            }

            y += 6;
            batch.DrawString(_font, "难度", new Vector2(_panelX, y), new Color(126, 200, 255));
            y += 26;
            AddButton(batch, "−", new Rectangle(_panelX, (int)y, 32, 28), () =>
            {
                _match.Difficulty = Math.Max(1, _match.Difficulty - 1);
            });
            batch.DrawString(_smallFont, MatchController.Levels[_match.Difficulty - 1].Name,
                new Vector2(_panelX + 40, y + 5), new Color(220, 226, 240));
            AddButton(batch, "+", new Rectangle(_panelX + panelW - 42, (int)y, 32, 28), () =>
            {
                _match.Difficulty = Math.Min(MatchController.Levels.Length, _match.Difficulty + 1);
            });
            y += 36;

            AddButton(batch, "新局 (N)", new Rectangle(_panelX, (int)y, 130, 30), () => _match.StartNewGame());
            AddButton(batch, "悔棋 (U)", new Rectangle(_panelX + 138, (int)y, 130, 30), () => _match.Undo());
            y += 36;
            AddButton(batch, "提示 (H)", new Rectangle(_panelX, (int)y, 130, 30), () => _match.ShowHint());
            AddButton(batch, "翻转 (F)", new Rectangle(_panelX + 138, (int)y, 130, 30), () => _match.ToggleFlip());
            y += 36;
            AddButton(batch, _match.AnalysisOn ? "关闭分析 (A)" : "开启分析 (A)",
                new Rectangle(_panelX, (int)y, 268, 30), () => _match.ToggleAnalysis());
            y += 40;

            batch.DrawString(_font, "棋谱", new Vector2(_panelX, y), new Color(126, 200, 255));
            y += 26;
            IReadOnlyList<MoveRecord> history = _match.Game.History;
            int start = Math.Max(0, history.Count - 14);
            for (int i = start; i < history.Count; i++)
            {
                MoveRecord rec = history[i];
                string label = $"{i / 2 + 1}. {(rec.Piece.Side == Side.Red ? "红" : "黑")} {rec.Notation}";
                batch.DrawString(_smallFont, label, new Vector2(_panelX, y), new Color(210, 218, 232));
                y += 21;
            }
        }

        private void AddButton(SpriteBatch batch, string text, Rectangle rect, Action action)
        {
            Color bg = rect.Contains(KInputMgr.MousePosition) ? new Color(58, 72, 104) : new Color(36, 44, 66);
            batch.Draw(_white, rect, null, bg);
            Vector2 size = _smallFont.MeasureString(text);
            batch.DrawString(_smallFont, text, new Vector2(rect.X + 10, rect.Y + (rect.Height - size.Y) / 2f), Color.White);
            _buttons.Add((rect, action));
        }

        private void DrawWrapped(SpriteBatch batch, string text, float x, ref float y, float maxWidth, int maxLines)
        {
            string line = string.Empty;
            int lines = 0;
            foreach (char ch in text)
            {
                string next = line + ch;
                if (_smallFont.MeasureString(next).X > maxWidth && line.Length > 0)
                {
                    batch.DrawString(_smallFont, line, new Vector2(x, y), new Color(160, 180, 210));
                    y += 20;
                    lines++;
                    if (lines >= maxLines) return;
                    line = ch.ToString();
                }
                else
                {
                    line = next;
                }
            }
            if (line.Length > 0 && lines < maxLines)
            {
                batch.DrawString(_smallFont, line, new Vector2(x, y), new Color(160, 180, 210));
                y += 20;
            }
        }

        private void HandleInput()
        {
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (_buttons[i].Rect.Contains(KInputMgr.MousePosition) && KInputMgr.GetMouseButtonDown(MouseButton.Left))
                {
                    _buttons[i].Action();
                    return;
                }
            }

            Vector2 mp = KInputMgr.MousePosition;
            int colF = (int)MathF.Floor((mp.X - _originX + _cell / 2f) / _cell);
            int rowF = (int)MathF.Floor((mp.Y - _originY + _cell / 2f) / _cell);
            Square sq = _match.Flipped
                ? new Square(GridCols - 1 - colF, GridRows - 1 - rowF)
                : new Square(colF, rowF);
            if (RulesTypes.InBounds(sq) && KInputMgr.GetMouseButtonDown(MouseButton.Left))
            {
                _match.OnSquare(sq);
            }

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

        private Vector2 ScreenCenter(Square square)
        {
            int c = _match.Flipped ? GridCols - 1 - square.File : square.File;
            int r = _match.Flipped ? GridRows - 1 - square.Rank : square.Rank;
            return new Vector2(_originX + c * _cell, _originY + r * _cell);
        }

        private void DrawLine(SpriteBatch batch, Vector2 p1, Vector2 p2, Color color, float thickness = 1.5f)
        {
            float dx = p2.X - p1.X;
            float dy = p2.Y - p1.Y;
            float len = MathF.Sqrt(dx * dx + dy * dy);
            float angle = MathF.Atan2(dy, dx);
            batch.Draw(_white, p1, angle, new Vector2(len, thickness), color);
        }

        private static Texture2D MakePieceTexture(GraphicsDevice gd, Color ring, Color fill)
        {
            byte[] pixels = new byte[TextureSize * TextureSize * 4];
            float center = (TextureSize - 1) / 2f;
            float radius = TextureSize * 0.46f;
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    int idx = (y * TextureSize + x) * 4;
                    Color c = dist <= radius ? (dist >= radius - 3.5f ? ring : fill) : new Color(0, 0, 0, 0);
                    pixels[idx] = c.R;
                    pixels[idx + 1] = c.G;
                    pixels[idx + 2] = c.B;
                    pixels[idx + 3] = c.A;
                }
            }
            return gd.CreateTexture(TextureSize, TextureSize, pixels);
        }
    }
}
