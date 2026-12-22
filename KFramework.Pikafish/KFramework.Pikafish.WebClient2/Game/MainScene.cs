using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2
{
    /// <summary>
    /// 象棋主场景：上层对局/引擎逻辑沿用移植层，界面改用 xiangqiai.com 的美术资源
    /// （整张棋盘底图、高清棋子、选中/落点/可行点标记、真实音效），经 Content 资源管线从 AssetBundle 加载。
    /// </summary>
    public sealed class MainScene : KSceneBase
    {
        // xiangqiai.com 棋盘逻辑画布：500x550，网格起点 33，格距 54，棋子宽 50。
        private const float BoardLogicalWidth = 500f;
        private const float BoardLogicalHeight = 550f;
        private const float GridOrigin = 33f;
        private const float GridStep = 54f;
        private const float PieceSize = 50f;

        private const int SidebarWidth = 336;
        private const int Gap = 14;

        private static readonly Color Transparent = new Color(255, 255, 255, 0);

        private readonly MatchController _match = new MatchController();
        private readonly List<(Rectangle Rect, Action Action, Func<bool> Enabled)> _clickables =
            new List<(Rectangle, Action, Func<bool>)>();

        private GameAssets _assets = null!;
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

        private Rectangle _boardPanel;
        private Rectangle _boardRect;
        private Rectangle _sidebar;
        private float _scale;
        private int _mainY;
        private int _contentHeight;
        private float _scrollY;
        private bool _narrow;
        private bool _veryNarrow;

        // ---------- 下棋特效（对齐 xiangqiai.com 棋盘动效默认参数） ----------
        // animationTime=.2（slide/out）、moveLandEffects 落子/吃子/将军/绝杀、victim fly=.56s、
        // selectionStyle=lift（放大 1.1 + 上浮）、lastMoveMarker=halo（4.5s 旋转一圈）。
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
        private const float SelectLiftRise = 3.5f;
        private const float SelectPressSeconds = 0.24f;

        private float _now;
        private Game? _fxGame;
        private int _fxHistoryCount;
        private MoveRecord? _moveAnimRecord;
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

        public override async Task LoadContentAsync()
        {
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            _assets = await GameAssets.LoadAsync();
            _match.Sound += key =>
            {
                if (key == "select") _selectPressStart = KTime.unscaledTime;
                _assets.Sound(key)?.Play();
            };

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
                WorkerUrl = "./custom_js/engine.worker.js",
                Builds = new Dictionary<BuildName, BuildAssets>
                {
                    { BuildName.ThreadsSimd, new BuildAssets { Js = "./custom_js/pikafish.js", Wasm = "./engine/pikafish.wasm" } },
                    { BuildName.SingleSimd, new BuildAssets { Js = "./custom_js/pikafish.js", Wasm = "./engine/pikafish.wasm" } },
                    { BuildName.SingleNoSimd, new BuildAssets { Js = "./custom_js/pikafish.js", Wasm = "./engine/pikafish.wasm" } },
                },
                NetUrl = "./engine/pikafish.nnue",
                // 官方最新 master-net/pikafish.nnue（Zstd 压缩原文件，约 48 MB）：
                // 配合从最新上游源码重编的 WASM（L1=1024、FullThreats + K6H4、LayerStackTableHash），
                // 引擎内通过 external/zstd 流式解压并校验架构哈希 0xcaca41c8。
                NetSha256 = "071aefc0730e124876a97609a4a75624d62fa5d3155858c9646a1a8272e9e458",
            };
            // 不能 await：引擎就绪依赖 Worker 消息，而消息要在 Update 里通过 Pump 拉取，
            // 若在此等待，场景加载就不会结束，Update/Draw 永远没有机会启动。
            _ = _match.InitializeAsync(options);
        }

        public override void Update()
        {
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            _now = KTime.unscaledTime;
            float minScroll = MathF.Min(0f, gd.Viewport.Height - _contentHeight - 16f);
            if (KInputMgr.ScrollDelta != 0)
                _scrollY = Math.Clamp(_scrollY - KInputMgr.ScrollDelta * 48f, minScroll, 0f);
            _match.Pump();
            UpdateEffects();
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

            DrawBoard(batch);

            // 底栏：状态点 + 状态文字 + 工具按钮
            int fy = _boardRect.Bottom + 14;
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

        // ---------- 棋盘与棋子（xiangqiai 美术资源） ----------

        private Vector2 SquarePoint(Square square)
        {
            int df = _match.Flipped ? 8 - square.File : square.File;
            int dr = _match.Flipped ? square.Rank : 9 - square.Rank;
            return new Vector2(
                _boardRect.X + (GridOrigin + df * GridStep) * _scale + _boardShake.X,
                _boardRect.Y + (GridOrigin + dr * GridStep) * _scale + _boardShake.Y);
        }

        private Rectangle MarkerRect(Square square, float logicalSize)
        {
            Vector2 c = SquarePoint(square);
            float size = logicalSize * _scale;
            return new Rectangle(
                (int)MathF.Round(c.X - size / 2f),
                (int)MathF.Round(c.Y - size / 2f),
                (int)MathF.Round(size),
                (int)MathF.Round(size));
        }

        private void DrawMarker(SpriteBatch batch, Texture2D texture, Square square, float logicalSize)
        {
            batch.Draw(texture, MarkerRect(square, logicalSize), null, Color.White);
        }

        private void DrawBoard(SpriteBatch batch)
        {
            GraphicsDevice gd = KSceneMgr.Game.GraphicsDevice;
            // 棋盘底图（已烘焙格线、九宫、河界与星位）+ 轻微投影；吃子/绝杀时整盘抖动
            Rectangle boardDraw = _boardRect;
            if (_boardShake != Vector2.Zero)
            {
                boardDraw.X += (int)MathF.Round(_boardShake.X);
                boardDraw.Y += (int)MathF.Round(_boardShake.Y);
            }
            UiTheme.DrawRound(gd, batch, boardDraw, 6, Transparent, Transparent, true);
            batch.Draw(_assets.Board, boardDraw, null, Color.White);

            // 上一步标记：起点/落点在棋子下方（与 xiangqiai 绘制顺序一致）
            MoveRecord? last = _match.Game.LastMove;
            if (last != null)
            {
                DrawMarker(batch, _assets.From, last.Move.From, PieceSize);
                DrawMarker(batch, _assets.To, last.Move.To, PieceSize);
            }

            DrawPieces(batch);
            DrawVictim(batch);
            DrawMoveAnimPiece(batch);
            if (_moveAnimRecord == null) DrawLastMoveHalo(batch);
            DrawMoveMarks(batch);
            DrawCheckFx(batch);
        }

        private void DrawPieceAt(SpriteBatch batch, Piece piece, Vector2 center, float scaleMul,
            float rotation, float alpha)
        {
            Texture2D tex = _assets.Piece(piece.Side, piece.Type);
            float diameter = PieceSize * _scale * scaleMul;
            Color tint = alpha >= 0.999f
                ? Color.White
                : new Color(255, 255, 255, (int)MathF.Round(Math.Clamp(alpha, 0f, 1f) * 255f));
            batch.DrawCentered(tex, center, tint, rotation, diameter / tex.Width);
        }

        private void DrawPieces(SpriteBatch batch)
        {
            Piece?[,] board = _match.Game.Position.Board;
            Square? selected = _match.Selected;
            Square? movingTo = _moveAnimRecord != null ? _moveAnimRecord.Move.To : (Square?)null;
            float pressAge = _now - _selectPressStart;
            float press = pressAge >= 0f && pressAge < SelectPressSeconds
                ? MathF.Sin(pressAge / SelectPressSeconds * MathF.PI)
                : 0f;
            float flinchAge = _now - _checkStart;

            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = board[rank, file];
                    if (!piece.HasValue) continue;
                    Square sq = new Square(file, rank);
                    if (movingTo.HasValue && movingTo.Value == sq) continue;

                    Vector2 center = SquarePoint(sq);
                    float scaleMul = 1f;
                    float rotation = 0f;

                    // 选中抬起（selectionStyle=lift）：放大 1.1 + 上浮 + 底部柔和投影，再次点选时脉冲一下
                    if (selected.HasValue && selected.Value == sq)
                    {
                        float lift = _selectLift;
                        scaleMul *= 1f + SelectLiftScale * lift + 0.05f * press;
                        center.Y -= (SelectLiftRise * lift + 2f * press) * _scale;
                        if (lift > 0f)
                        {
                            UiTheme.Glow(batch, _glow, SquarePoint(sq) + new Vector2(1.5f, 5.5f) * _scale,
                                PieceSize * 0.68f * _scale, new Color(0, 0, 0, (int)MathF.Round(70f * lift)));
                        }
                    }

                    // 落子冲击：目标格棋子着陆瞬间压缩→回弹（吃子/绝杀更重，对应 bounce/slam）
                    if (_landRecord != null && _landRecord.Move.To == sq)
                    {
                        bool strong = _landRecord.Captured.HasValue || _checkMateFx;
                        float dur = strong ? LandStrongSeconds : LandBounceSeconds;
                        float t = (_now - _landStart) / dur;
                        if (t >= 0f && t < 1f)
                        {
                            float wave = -(1f - t) * MathF.Cos(t * MathF.PI * 3f);
                            scaleMul *= 1f + _landStrength * wave;
                        }
                    }

                    // 被将方帅/将缩一下（checkFlinch）
                    if (_checkKing.HasValue && _checkKing.Value == sq
                        && flinchAge >= 0f && flinchAge < CheckFlinchSeconds)
                    {
                        float k = 1f - flinchAge / CheckFlinchSeconds;
                        center.X += MathF.Sin(flinchAge * 46f) * 3.2f * _scale * k;
                        rotation = MathF.Sin(flinchAge * 46f) * 0.05f * k;
                        scaleMul *= 1f - 0.035f * k;
                    }

                    DrawPieceAt(batch, piece.Value, center, scaleMul, rotation, 1f);
                }
            }
        }

        /// <summary>走子滑动动画（animationTime=.2s，ease-out），途中微微上浮并带投影。</summary>
        private void DrawMoveAnimPiece(SpriteBatch batch)
        {
            if (_moveAnimRecord == null) return;
            MoveRecord record = _moveAnimRecord;
            float t = Math.Clamp((_now - _moveAnimStart) / MoveAnimSeconds, 0f, 1f);
            float e = 1f - (1f - t) * (1f - t);
            Vector2 from = SquarePoint(record.Move.From);
            Vector2 to = SquarePoint(record.Move.To);
            Vector2 pos = from + (to - from) * e;
            float arc = MathF.Sin(t * MathF.PI);
            pos.Y -= 3.5f * _scale * arc;
            UiTheme.Glow(batch, _glow, pos + new Vector2(1.5f, 6f) * _scale,
                PieceSize * 0.64f * _scale, new Color(0, 0, 0, (int)MathF.Round(52f + 36f * arc)));
            DrawPieceAt(batch, record.Piece, pos, 1f + 0.08f * arc, 0f, 1f);
        }

        /// <summary>被吃子飞出（victim=fly，560ms）：沿走子方向飞出、弧线上扬、旋转并淡出。</summary>
        private void DrawVictim(SpriteBatch batch)
        {
            if (!_victimActive) return;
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
            UiTheme.Glow(batch, _glow, pos + new Vector2(1.5f, 6f) * _scale,
                PieceSize * 0.6f * _scale, new Color(0, 0, 0, (int)MathF.Round(46f * (1f - s))));
            float spin = s * MathF.PI * 2.2f;
            DrawPieceAt(batch, _victimPiece, pos, 1f - 0.15f * s, spin,
                Math.Clamp((1f - s) / 0.35f, 0f, 1f));
        }

        /// <summary>
        /// 上一步落点旋转光环（lastMoveMarker=halo，4.5s 一圈）：辉光环 + 两枚 135°/315° 月牙、四角星芒与 spark。
        /// 用基础图元程序化绘制，小尺寸下比缩小贴图更清晰。
        /// </summary>
        private void DrawLastMoveHalo(SpriteBatch batch)
        {
            MoveRecord? last = _match.Game.LastMove;
            if (last == null) return;
            Vector2 c = SquarePoint(last.Move.To);
            float u = PieceSize * HaloScale * _scale / 100f;   // SVG viewBox 100x100 的 1 单位
            float spin = (_now % HaloSpinSeconds) / HaloSpinSeconds * MathF.PI * 2f;
            float ringR = 36.8f * u;

            // 径向辉光环（峰值在 ringR，向外渐弱；最小线宽保证小尺寸下清晰）
            UiTheme.Circle(batch, _white, c, ringR, new Color(255, 253, 245, 235),
                MathF.Max(2.8f * u, 1.9f));
            UiTheme.Circle(batch, _white, c, ringR + 1.3f * u, new Color(255, 253, 245, 115),
                MathF.Max(4.6f * u, 2.4f));
            UiTheme.Circle(batch, _white, c, ringR + 5f * u, new Color(255, 253, 245, 55),
                MathF.Max(7f * u, 3.2f));
            UiTheme.Circle(batch, _white, c, ringR - 1f * u, new Color(255, 255, 255, 190),
                MathF.Max(1.8f * u, 1.2f));

            float arcR = 35.8f * u;
            float starR = 37.12f * u;
            float halfSpan = 35f * MathF.PI / 180f;
            float starLen = 7.5f * u;
            float sparkR = 9.75f * u;
            float lineW = MathF.Max(1.7f * u, 1.5f);

            for (int g = 0; g < 2; g++)
            {
                float dir = (g == 0 ? 45f : 225f) * MathF.PI / 180f + spin;
                Vector2 radial = new Vector2(MathF.Cos(dir), MathF.Sin(dir));
                Vector2 tangent = new Vector2(-radial.Y, radial.X);

                // 月牙：以 dir 为中心、跨度 70° 的弧
                const int segs = 12;
                Vector2 prev = c + new Vector2(
                    MathF.Cos(dir - halfSpan), MathF.Sin(dir - halfSpan)) * arcR;
                for (int i = 1; i <= segs; i++)
                {
                    float a = dir - halfSpan + halfSpan * 2f * i / segs;
                    Vector2 p = c + new Vector2(MathF.Cos(a), MathF.Sin(a)) * arcR;
                    UiTheme.DrawLine(batch, _white, prev, p, new Color(255, 255, 255, 90), lineW * 2.4f);
                    UiTheme.DrawLine(batch, _white, prev, p, new Color(255, 255, 255, 225), lineW);
                    prev = p;
                }

                // 月牙顶端的 spark（柔光 + 亮核）
                Vector2 starPos = c + radial * starR;
                UiTheme.Glow(batch, _glow, starPos, sparkR * 2.1f, new Color(255, 255, 255, 165));
                UiTheme.Disc(batch, _disc, starPos, MathF.Max(sparkR * 0.42f, 1.4f), new Color(255, 255, 255, 240));

                // 四角星芒（沿径向与切向的两枚细菱形近似）
                float w = MathF.Max(starLen * 0.13f, 1.1f);
                UiTheme.DrawLine(batch, _white, starPos - radial * starLen, starPos + radial * starLen,
                    new Color(255, 255, 255, 245), w);
                UiTheme.DrawLine(batch, _white, starPos - tangent * starLen, starPos + tangent * starLen,
                    new Color(255, 255, 255, 245), w);
                UiTheme.Disc(batch, _disc, starPos, MathF.Max(starLen * 0.22f, 1.6f), new Color(255, 255, 255, 250));
            }
        }

        /// <summary>将军/绝杀：被将帅将红圈呼吸脉冲、扩散冲击圈与绝杀闪光。</summary>
        private void DrawCheckFx(SpriteBatch batch)
        {
            GameStatus status = _match.Game.Status();
            bool mate = status.Over && status.Reason == GameReason.Checkmate;
            if (!status.InCheck && !mate) return;
            Square? king = BoardTools.FindKing(_match.Game.Position.Board, _match.Game.Turn);
            if (!king.HasValue) return;
            Vector2 c = SquarePoint(king.Value);

            float breathe = 0.5f + 0.5f * MathF.Sin(_now * 7.5f);
            UiTheme.Glow(batch, _glow, c, GridStep * (0.68f + 0.05f * breathe) * _scale,
                new Color(169, 46, 36, (int)MathF.Round(140f + 70f * breathe)));
            UiTheme.Circle(batch, _white, c, GridStep * 0.50f * _scale,
                new Color(169, 46, 36, (int)MathF.Round(180f + 50f * breathe)), 3f * _scale);

            float age = _now - _checkStart;
            if (age >= 0f && age < CheckPulseSeconds)
            {
                float k = age / CheckPulseSeconds;
                float radius = GridStep * (0.45f + 0.85f * k) * _scale;
                float a = (1f - k) * (1f - k);
                UiTheme.Glow(batch, _glow, c, radius, new Color(200, 52, 40, (int)MathF.Round(a * 130f)));
                UiTheme.Circle(batch, _white, c, radius,
                    new Color(190, 48, 38, (int)MathF.Round(a * 210f)), 3.2f * _scale * (1f - k * 0.5f));
            }

            if (mate && _checkMateFx)
            {
                float mage = _now - _mateStart;
                if (mage >= 0f && mage < MateFlashSeconds)
                {
                    float k = mage / MateFlashSeconds;
                    float flash = (1f - k) * (1f - k);
                    UiTheme.Glow(batch, _glow, c, GridStep * (0.9f + 1.1f * k) * _scale,
                        new Color(214, 164, 93, (int)MathF.Round(flash * 190f)));
                    for (int i = 0; i < 2; i++)
                    {
                        float kk = Math.Clamp(k * 1.25f - i * 0.18f, 0f, 1f);
                        if (kk <= 0f) continue;
                        float radius = GridStep * (0.55f + 1.55f * kk) * _scale;
                        float a = (1f - kk) * (1f - kk);
                        UiTheme.Circle(batch, _white, c, radius,
                            new Color(214, 164, 93, (int)MathF.Round(a * 220f)), (3.5f - i) * _scale);
                    }
                }
            }
        }

        private void DrawMoveMarks(SpriteBatch batch)
        {
            if (_match.Selected.HasValue)
                DrawMarker(batch, _assets.Selection, _match.Selected.Value, PieceSize);

            foreach (Move move in _match.LegalTargets)
                DrawMarker(batch, _assets.PathGo, move.To, GridStep);

            if (_match.HintMove.HasValue)
            {
                Vector2 a = SquarePoint(_match.HintMove.Value.From);
                Vector2 b = SquarePoint(_match.HintMove.Value.To);
                Color hintColor = new Color(129, 166, 49, 210);
                DashedLine(batch, a, b, hintColor, 5f * _scale, 11f * _scale, 8f * _scale);
                DrawMarker(batch, _assets.Selection, _match.HintMove.Value.From, PieceSize);
                DrawMarker(batch, _assets.PathGo, _match.HintMove.Value.To, GridStep * 1.25f);
            }
            if (_match.BoardFocused)
            {
                UiTheme.Circle(batch, _white, SquarePoint(_match.FocusSquare), GridStep * 0.52f * _scale,
                    new Color(96, 58, 25, 120), 2f * _scale);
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

        // ---------- 下棋特效状态推进 ----------

        private void UpdateEffects()
        {
            Game game = _match.Game;
            int count = game.History.Count;
            if (!ReferenceEquals(game, _fxGame) || count < _fxHistoryCount)
            {
                // 新开一局/悔棋：清除所有在途动画与抖动
                ResetEffects(game, count);
            }
            else if (count > _fxHistoryCount)
            {
                _fxHistoryCount = count;
                BeginMoveFx(game.History[count - 1]);
            }

            float dt = MathF.Min(KTime.unscaledDeltaTime, 0.05f);
            float target = _match.Selected.HasValue ? 1f : 0f;
            _selectLift += (target - _selectLift) * MathF.Min(1f, dt * 16f);
            if (MathF.Abs(target - _selectLift) < 0.002f) _selectLift = target;

            if (_moveAnimRecord != null && _now - _moveAnimStart >= MoveAnimSeconds)
            {
                MoveRecord finished = _moveAnimRecord;
                _moveAnimRecord = null;
                BeginLandingFx(finished);
            }

            if (_victimActive && _now - _victimStart >= VictimFlySeconds) _victimActive = false;

            if (_now - _shakeStart < _shakeDuration)
            {
                float t = (_now - _shakeStart) / _shakeDuration;
                float amp = _shakeStrength * (1f - t) * (1f - t) * _scale;
                _boardShake = new Vector2(MathF.Sin(_now * 95f) * amp, MathF.Cos(_now * 71f) * amp * 0.65f);
            }
            else
            {
                _boardShake = Vector2.Zero;
            }
        }

        private void ResetEffects(Game game, int count)
        {
            _fxGame = game;
            _fxHistoryCount = count;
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

        private void BeginMoveFx(MoveRecord record)
        {
            _moveAnimRecord = record;
            _moveAnimStart = _now;
            _landRecord = null;
            _landStart = -10f;
            _landStrength = 0f;
            _checkKing = null;
            _checkStart = -10f;
            _checkMateFx = false;
            _mateStart = -10f;
        }

        private void BeginLandingFx(MoveRecord record)
        {
            _landRecord = record;
            _landStart = _now;
            _checkKing = null;
            _checkStart = -10f;
            _checkMateFx = false;
            _mateStart = -10f;

            GameStatus status = _match.Game.Status();
            bool mate = status.Over && status.Reason == GameReason.Checkmate;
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
                _checkKing = BoardTools.FindKing(_match.Game.Position.Board, _match.Game.Turn);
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
                    float fx = (boardPoint.X - _boardRect.X) / _scale - GridOrigin;
                    float fy = (boardPoint.Y - _boardRect.Y) / _scale - GridOrigin;
                    int displayFile = (int)MathF.Floor(fx / GridStep + 0.5f);
                    int displayRank = (int)MathF.Floor(fy / GridStep + 0.5f);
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
    }
}
