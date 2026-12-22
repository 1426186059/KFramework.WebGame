using KFramework.MonoGame;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient2
{
    /// <summary>
    /// 人机对弈与局面分析编排（移植自 pikafish-js/apps/demo/src/main.ts 的非渲染逻辑）。
    /// 规则调用 C# 移植层，搜索调用 pikafish-js 的 WASM 引擎，界面由 MainScene 用 MonoGameExtend 绘制。
    /// </summary>
    public sealed class MatchController
    {
        public sealed class Level
        {
            public string Name { get; set; } = string.Empty;
            public int Depth { get; set; }
            public int Movetime { get; set; }
            public bool Random { get; set; }
        }

        public static readonly Level[] Levels =
        {
            new Level { Name = "入门 · 随机走子", Depth = 1, Movetime = 100, Random = true },
            new Level { Name = "轻松 · 1 层", Depth = 1, Movetime = 180 },
            new Level { Name = "业余 · 3 层", Depth = 3, Movetime = 350 },
            new Level { Name = "进阶 · 5 层", Depth = 5, Movetime = 700 },
            new Level { Name = "高手 · 8 层", Depth = 8, Movetime = 1400 },
            new Level { Name = "大师 · 12 层", Depth = 12, Movetime = 2600 },
            new Level { Name = "特级大师 · 16 层", Depth = 16, Movetime = 5000 },
        };

        private readonly Random _random = new Random();
        private CancellationTokenSource? _activeCts;
        private CancellationTokenSource? _analysisCts;
        private long _hintExpireMs;

        public Game Game { get; private set; } = new Game();
        public Side PlayerColor { get; set; } = Side.Red;
        public int Difficulty { get; set; } = 4;
        public bool Flipped { get; set; }
        public bool AnalysisOn { get; set; }
        public bool EngineReady { get; private set; }
        public bool Thinking { get; private set; }
        public Square? Selected { get; private set; }
        public Square FocusSquare { get; set; } = new Square(4, 0);
        public bool BoardFocused { get; set; }
        public List<Move> LegalTargets { get; private set; } = new List<Move>();
        public Move? HintMove { get; private set; }
        public AnalysisInfo? LatestInfo { get; private set; }
        public Dictionary<int, AnalysisInfo> AnalysisRows { get; } = new Dictionary<int, AnalysisInfo>();
        public string StatusMessage { get; private set; } = "正在准备棋盘…";
        public string ToastMessage { get; private set; } = string.Empty;
        public long ToastExpireMs { get; private set; }
        public bool Loading { get; private set; } = true;
        public string LoadingText { get; private set; } = "正在下载 NNUE 权重…";
        public string LoadingDetail { get; private set; } = "首次加载约 48 MB，之后会从缓存读取。";
        public float LoadProgress { get; private set; }
        public string VariantChoice { get; set; } = "strong";
        public string BuildChoice { get; set; } = "auto";
        public PikafishEngine? Engine { get; private set; }

        /// <summary>界面音效事件：select / move / capture / check / checkmate / invalid。</summary>
        public event Action<string>? Sound;

        private void EmitSound(string key)
        {
            Sound?.Invoke(key);
        }

        private void EmitMoveSound(MoveRecord record)
        {
            GameStatus status = Game.Status();
            if (status.Over && status.Reason == GameReason.Checkmate) EmitSound("checkmate");
            else if (record.Check) EmitSound("check");
            else if (record.Captured.HasValue) EmitSound("capture");
            else EmitSound("move");
        }

        public async Task InitializeAsync(EngineOptions? options = null)
        {
            try
            {
                Loading = true;
                LoadProgress = 0f;
                LoadingText = "正在检查运行环境…";
                LoadingDetail = "跨源隔离（COOP/COEP）与 SharedArrayBuffer";
                StatusMessage = "正在初始化 WebAssembly 引擎…";
                options ??= new EngineOptions();
                options.Variant = VariantChoice;
                options.Build = BuildChoice;
                options.OnNetProgress = p =>
                {
                    LoadingText = "正在下载 NNUE 权重…";
                    LoadProgress = p.Total > 0 ? (float)p.Loaded / p.Total : 0f;
                    LoadingDetail = $"{MatchController.FormatBytes(p.Loaded)} / {MatchController.FormatBytes(p.Total)}";
                };
                Engine?.Dispose();
                Engine = await PikafishEngine.CreateAsync(options);
                Engine.Error += err =>
                {
                    if (Loading)
                    {
                        EngineReady = false;
                        Loading = false;
                        StatusMessage = "引擎不可用";
                    }
                    LogError(err.Message);
                };
                Engine.Stderr += line => PrintTool.LogError("[Pikafish][stderr]", line);
            }
            catch (Exception ex)
            {
                EngineReady = false;
                Loading = false;
                StatusMessage = "引擎不可用";
                LogError("初始化失败：" + ex);
            }
        }

        private void FinishEngineReady()
        {
            EngineReady = true;
            Loading = false;
            StatusMessage = "引擎就绪：" + Caps.BuildLabel(Engine!.Build);
            Announce("引擎就绪：" + Caps.BuildLabel(Engine.Build));
            if (PlayerColor != Side.Red) _ = MaybeEngineMoveAsync(260);
            if (AnalysisOn) _ = StartAnalysisAsync();
        }

        private static void LogError(string message)
        {
            PrintTool.LogError("[Pikafish]", message);
        }

        public void Pump()
        {
            Engine?.Pump();
            if (Engine != null && Loading && Engine.IsInitialized) FinishEngineReady();
            if (HintMove.HasValue && Environment.TickCount64 >= _hintExpireMs)
            {
                HintMove = null;
            }
        }

        public void Announce(string message)
        {
            ToastMessage = message;
            ToastExpireMs = Environment.TickCount64 + 2600;
        }

        public void MoveFocus(int df, int dr)
        {
            FocusSquare = new Square(
                Math.Clamp(FocusSquare.File + df, 0, 8),
                Math.Clamp(FocusSquare.Rank + dr, 0, 9));
            BoardFocused = true;
        }

        public void ConfirmFocus()
        {
            BoardFocused = true;
            OnSquare(FocusSquare);
        }

        public void CancelSelection()
        {
            Selected = null;
            LegalTargets.Clear();
        }

        public void SetPlayerColor(Side side)
        {
            if (PlayerColor == side) return;
            PlayerColor = side;
            Flipped = side == Side.Black;
            FocusSquare = new Square(4, side == Side.Red ? 0 : 9);
            StartNewGame();
        }

        public void CycleVariant()
        {
            string[] choices = { "strong", "lite", "w256" };
            int index = Array.IndexOf(choices, VariantChoice);
            VariantChoice = choices[(index + 1) % choices.Length];
            Announce("切换网络：" + VariantChoice);
        }

        public void CycleBuild()
        {
            string[] choices = { "auto", "threads-simd", "single-simd", "single-nosimd" };
            int index = Array.IndexOf(choices, BuildChoice);
            BuildChoice = choices[(index + 1) % choices.Length];
            Announce("切换构建：" + BuildChoice);
        }

        public void OnSquare(Square square)
        {
            if (Thinking || Game.Status().Over || Game.Turn != PlayerColor) return;

            if (Selected.HasValue)
            {
                foreach (Move candidate in LegalTargets)
                {
                    if (candidate.To.File == square.File && candidate.To.Rank == square.Rank)
                    {
                        CommitMove(candidate);
                        return;
                    }
                }
            }

            Piece? piece = Game.Position.Board[square.Rank, square.File];
            bool hadSelection = Selected.HasValue;
            if (piece.HasValue && piece.Value.Side == PlayerColor && piece.Value.Side == Game.Turn)
            {
                Selected = square;
                LegalTargets = Game.LegalMovesFrom(square);
                EmitSound("select");
            }
            else
            {
                if (hadSelection || piece.HasValue) EmitSound("invalid");
                Selected = null;
                LegalTargets.Clear();
            }
        }

        public void CommitMove(Move move)
        {
            StopAnalysis();
            Cancel(ref _activeCts);
            HintMove = null;
            MoveRecord record = Game.Move(move);
            EmitMoveSound(record);
            Selected = null;
            LegalTargets.Clear();
            AnalysisRows.Clear();
            LatestInfo = null;
            if (!Game.Status().Over && Game.Turn != PlayerColor)
            {
                _ = MaybeEngineMoveAsync(180);
            }
        }

        public void Undo()
        {
            if (Thinking || Game.History.Count == 0) return;
            StopAllSearches();
            Game.Undo();
            while (Game.History.Count > 0 && Game.Turn != PlayerColor) Game.Undo();
            Selected = null;
            LegalTargets.Clear();
            HintMove = null;
            AnalysisRows.Clear();
            LatestInfo = null;
            if (Game.Turn != PlayerColor) _ = MaybeEngineMoveAsync(180);
        }

        public void StartNewGame()
        {
            StopAllSearches();
            Game = new Game();
            Selected = null;
            LegalTargets.Clear();
            HintMove = null;
            AnalysisRows.Clear();
            LatestInfo = null;
            StatusMessage = "已开始新的一局";
            if (Game.Turn != PlayerColor) _ = MaybeEngineMoveAsync(300);
        }

        public void ToggleFlip()
        {
            Flipped = !Flipped;
        }

        public void ToggleAnalysis()
        {
            AnalysisOn = !AnalysisOn;
            if (AnalysisOn) _ = StartAnalysisAsync();
            else StopAnalysis();
        }

        public void ShowHint()
        {
            _ = ShowHintAsync();
        }

        private Level CurrentLevel()
        {
            return Difficulty >= 1 && Difficulty <= Levels.Length ? Levels[Difficulty - 1] : Levels[3];
        }

        private async Task MaybeEngineMoveAsync(int delayMs)
        {
            Level level = CurrentLevel();
            // 第一档「随机走子」只用规则层生成合法着法，不依赖 WASM 引擎。
            if (!level.Random && (Engine == null || !EngineReady))
            {
                PrintTool.Log("[Pikafish] 引擎未就绪，机器人无法走子（需 wwwroot/engine/ 资产）");
                return;
            }
            if (Thinking || Game.Status().Over || Game.Turn == PlayerColor) return;
            await Task.Delay(delayMs);
            if (Thinking || Game.Status().Over || Game.Turn == PlayerColor) return;
            await EngineMoveAsync();
        }

        private async Task EngineMoveAsync()
        {
            if (Game.Status().Over || Game.Turn == PlayerColor || Thinking) return;
            Game currentGame = Game;
            Level level = CurrentLevel();
            if (!level.Random && (Engine == null || !EngineReady)) return;
            Thinking = true;
            Selected = null;
            LegalTargets.Clear();

            CancellationTokenSource cts = new CancellationTokenSource();
            _activeCts = cts;
            AnalysisRows.Clear();

            try
            {
                if (level.Random)
                {
                    await Task.Delay(320);
                    List<Move> moves = currentGame.LegalMoves();
                    if (moves.Count > 0)
                    {
                        Move pick = moves[_random.Next(moves.Count)];
                        PrintTool.Log("[Pikafish] 机器人随机走子", Notation.ToChineseNotation(currentGame.Position, pick));
                        MoveRecord record = currentGame.Move(pick);
                        EmitMoveSound(record);
                    }
                    return;
                }

                GoParams go = new GoParams
                {
                    Fen = currentGame.Fen,
                    Depth = level.Depth,
                    Movetime = level.Movetime,
                    CancellationToken = cts.Token,
                };
                PikafishEngine engine = Engine ?? throw new InvalidOperationException("引擎尚未初始化");
                SearchHandle handle = await engine.AnalyzeAsync(go);
                await foreach (AnalysisInfo info in handle.Updates.ReadAllAsync(cts.Token))
                {
                    LatestInfo = info;
                    AnalysisRows[1] = info;
                }
                SearchResult result = await handle.Result;
                if (cts.IsCancellationRequested || Game != currentGame) return;
                if (result.Bestmove == "(none)") return;

                Move? move = RulesTypes.ParseUcci(result.Bestmove);
                if (!move.HasValue || !currentGame.IsLegal(move.Value))
                    throw new RulesError($"引擎返回了非法着法：{result.Bestmove}");
                PrintTool.Log("[Pikafish] 机器人引擎走子", result.Bestmove,
                    Notation.ToChineseNotation(currentGame.Position, move.Value));
                MoveRecord engineRecord = currentGame.Move(move.Value);
                EmitMoveSound(engineRecord);
            }
            catch (OperationCanceledException)
            {
                // 主动取消，不报错。
            }
            catch (PikafishError err) when (err.Code == EngineErrorCode.SearchAborted)
            {
                // 搜索中止，不报错。
            }
            catch (Exception ex)
            {
                LogError(ex.ToString());
            }
            finally
            {
                if (ReferenceEquals(_activeCts, cts)) _activeCts = null;
                cts.Dispose();
                Thinking = false;
                LatestInfo = null;
                AnalysisRows.Clear();
                if (AnalysisOn) _ = StartAnalysisAsync();
            }
        }

        private async Task StartAnalysisAsync()
        {
            if (!AnalysisOn || Engine == null || !EngineReady || Thinking || Game.Status().Over) return;
            StopAnalysis();
            CancellationTokenSource cts = new CancellationTokenSource();
            _analysisCts = cts;
            Game currentGame = Game;

            try
            {
                SearchHandle handle = await Engine.AnalyzeAsync(new GoParams
                {
                    Fen = currentGame.Fen,
                    Depth = 22,
                    MultiPV = 3,
                    CancellationToken = cts.Token,
                });
                await foreach (AnalysisInfo info in handle.Updates.ReadAllAsync(cts.Token))
                {
                    if (cts.IsCancellationRequested || Game != currentGame) break;
                    LatestInfo = info;
                    AnalysisRows[info.Multipv ?? 1] = info;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (PikafishError err) when (err.Code == EngineErrorCode.SearchAborted)
            {
            }
            catch (Exception ex)
            {
                LogError(ex.ToString());
            }
            finally
            {
                if (ReferenceEquals(_analysisCts, cts)) _analysisCts = null;
            }
        }

        private async Task ShowHintAsync()
        {
            if (Engine == null || !EngineReady || Thinking || Game.Status().Over) return;
            StopAnalysis();
            Thinking = true;
            Selected = null;
            LegalTargets.Clear();
            try
            {
                SearchHandle handle = await Engine.AnalyzeAsync(new GoParams
                {
                    Fen = Game.Fen,
                    Depth = 12,
                    Movetime = 1200,
                });
                await foreach (AnalysisInfo info in handle.Updates.ReadAllAsync())
                {
                    LatestInfo = info;
                    AnalysisRows[1] = info;
                }
                SearchResult result = await handle.Result;
                Move? move = RulesTypes.ParseUcci(result.Bestmove);
                if (move.HasValue && Game.IsLegal(move.Value))
                {
                    HintMove = move;
                    _hintExpireMs = Environment.TickCount64 + 6000;
                    StatusMessage = "提示：" + Notation.ToChineseNotation(Game.Position, move.Value);
                }
            }
            catch (Exception ex)
            {
                LogError(ex.ToString());
            }
            finally
            {
                Thinking = false;
                if (AnalysisOn) _ = StartAnalysisAsync();
            }
        }

        private void StopAnalysis()
        {
            Cancel(ref _analysisCts);
        }

        private void StopAllSearches()
        {
            Cancel(ref _activeCts);
            Cancel(ref _analysisCts);
            Thinking = false;
            Engine?.Stop();
        }

        private static void Cancel(ref CancellationTokenSource? cts)
        {
            if (cts == null) return;
            try { cts.Cancel(); } catch { }
            cts.Dispose();
            cts = null;
        }

        public string PvToChinese(List<string>? pv)
        {
            if (pv == null || pv.Count == 0) return string.Empty;
            Position position = Game.Position;
            List<string> parts = new List<string>();
            int count = Math.Min(10, pv.Count);
            for (int i = 0; i < count; i++)
            {
                Move? move = RulesTypes.ParseUcci(pv[i]);
                if (!move.HasValue || !MoveGen.IsLegalMove(position, move.Value)) break;
                parts.Add(Notation.ToChineseNotation(position, move.Value));
                position = MoveGen.ApplyMove(position, move.Value);
            }
            return string.Join(" ", parts);
        }

        public static string FormatScore(AnalysisInfo? info)
        {
            ScoreInfo? score = info?.Score;
            if (score == null) return "--";
            if (score.Type == "mate")
            {
                if (score.Value == 0) return "杀";
                return (score.Value > 0 ? "+" : "−") + "M" + Math.Abs(score.Value);
            }
            double value = score.Value / 100.0;
            return (value > 0 ? "+" : "") + value.ToString("F2", CultureInfo.InvariantCulture);
        }

        public static string FormatNps(int nps)
        {
            if (nps >= 1000000) return (nps / 1000000.0).ToString("F2", CultureInfo.InvariantCulture) + "M n/s";
            if (nps >= 1000) return (nps / 1000.0).ToString("F0", CultureInfo.InvariantCulture) + "K n/s";
            return nps + " n/s";
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "—";
            if (bytes >= 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("F1", CultureInfo.InvariantCulture) + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("F0", CultureInfo.InvariantCulture) + " KB";
            return bytes + " B";
        }

        public static string ResultSentence(GameStatus status)
        {
            if (!status.Over) return "对局进行中";
            string winner = status.Result == GameResult.Draw ? "和棋"
                : status.Result == GameResult.Red ? "红方胜" : "黑方胜";
            string reason;
            switch (status.Reason)
            {
                case GameReason.Checkmate: reason = "将死"; break;
                case GameReason.Stalemate: reason = "困毙"; break;
                case GameReason.Repetition: reason = "三次重复"; break;
                case GameReason.PerpetualCheck: reason = "长将判负"; break;
                case GameReason.SixtyMove: reason = "自然限着"; break;
                case GameReason.Insufficient: reason = "子力不足"; break;
                case GameReason.Resign: reason = "认输"; break;
                case GameReason.Timeout: reason = "超时"; break;
                default: reason = status.Reason.ToString(); break;
            }
            return winner + " · " + reason;
        }
    }
}
