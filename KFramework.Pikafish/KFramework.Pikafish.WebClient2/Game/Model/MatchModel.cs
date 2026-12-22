using KFramework.Pikafish.WebClient2.Game.Model.Events;
using KFramework.MonoGame;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient2.Game.Model
{
    /// <summary>
    /// 数据层核心：人机对弈状态机、规则裁决与 WASM 引擎搜索编排（移植自 pikafish-js/apps/demo/src/main.ts）。
    /// 不依赖任何视图/组件类型；状态变化通过 <see cref="EventManager"/> 发布领域事件，视图只读状态并调用命令方法。
    /// </summary>
    public sealed class MatchModel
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
        private readonly List<Move> _legalTargets = new List<Move>();
        private readonly Dictionary<int, AnalysisInfo> _analysisRows = new Dictionary<int, AnalysisInfo>();
        private CancellationTokenSource? _activeCts;
        private CancellationTokenSource? _analysisCts;
        private long _hintExpireMs;
        private PikafishEngine? _engine;

        public Game Game { get; private set; } = new Game();
        public Side PlayerColor { get; private set; } = Side.Red;
        public int Difficulty { get; private set; } = 4;
        public bool Flipped { get; private set; }
        public bool AnalysisOn { get; private set; } = true;
        public bool EngineReady { get; private set; }
        public bool Thinking { get; private set; }
        public Square? Selected { get; private set; }
        public Square FocusSquare { get; private set; } = new Square(4, 0);
        public bool BoardFocused { get; private set; }
        public IReadOnlyList<Move> LegalTargets => _legalTargets;
        public Move? HintMove { get; private set; }
        public AnalysisInfo? LatestInfo { get; private set; }
        public IReadOnlyDictionary<int, AnalysisInfo> AnalysisRows => _analysisRows;
        public string StatusMessage { get; private set; } = "正在准备棋盘…";
        public bool Loading { get; private set; } = true;
        public string LoadingText { get; private set; } = "正在下载 NNUE 权重…";
        public string LoadingDetail { get; private set; } = "首次加载约 48 MB，之后会从缓存读取。";
        public float LoadProgress { get; private set; }
        public string VariantChoice { get; private set; } = "strong";
        public string BuildChoice { get; private set; } = "auto";
        public BuildName? EngineBuild => EngineReady ? _engine?.Build : null;
        public ReadyInfo? EngineInfo => _engine?.InfoReady;

        private static void EmitSound(string key)
        {
            EventManager.Publish(new SoundEvent(key));
        }

        private void EmitMoveSound(MoveRecord record)
        {
            GameStatus status = Game.Status();
            if (status.Over && status.Reason == GameReason.Checkmate) EmitSound("checkmate");
            else if (record.Check) EmitSound("check");
            else if (record.Captured.HasValue) EmitSound("capture");
            else EmitSound("move");
        }

        private void Select(Square square)
        {
            Selected = square;
            _legalTargets.Clear();
            _legalTargets.AddRange(Game.LegalMovesFrom(square));
            EventManager.Publish(new SelectionChangedEvent(square));
        }

        private void ClearSelection()
        {
            if (!Selected.HasValue && _legalTargets.Count == 0) return;
            Selected = null;
            _legalTargets.Clear();
            EventManager.Publish(new SelectionChangedEvent(null));
        }

        private void SetHint(Move? hint)
        {
            if (HintMove.HasValue == hint.HasValue)
            {
                if (!hint.HasValue) return;
                if (HintMove.GetValueOrDefault().Equals(hint.GetValueOrDefault())) return;
            }
            HintMove = hint;
            EventManager.Publish(new HintChangedEvent(hint));
        }

        private void SetThinking(bool thinking)
        {
            if (Thinking == thinking) return;
            Thinking = thinking;
            EventManager.Publish(new ThinkingChangedEvent(thinking));
        }

        private void SetAnalysisInfo(AnalysisInfo info, int multipv)
        {
            LatestInfo = info;
            _analysisRows[multipv] = info;
            EventManager.Publish(new AnalysisUpdatedEvent(multipv, info, PvToChinese(info.Pv)));
        }

        private void ClearAnalysis()
        {
            bool had = _analysisRows.Count > 0 || LatestInfo != null;
            _analysisRows.Clear();
            LatestInfo = null;
            if (had) EventManager.Publish(new AnalysisClearedEvent());
        }

        private MoveRecord ApplyMove(Game game, Move move, out GameStatus status)
        {
            MoveRecord record = game.Move(move);
            EmitMoveSound(record);
            status = game.Status();
            EventManager.Publish(new MoveMadeEvent(record, status));
            if (status.Over)
            {
                int rounds = Math.Max(1, (game.History.Count + 1) / 2);
                int levelIndex = Math.Clamp(Difficulty - 1, 0, Levels.Length - 1);
                EventManager.Publish(new GameEndedEvent(status, rounds, PlayerColor, Levels[levelIndex].Name));
            }
            return record;
        }

        private static EngineOptions CreateEngineOptions()
        {
            return new EngineOptions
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
        }

        public async Task InitializeAsync()
        {
            try
            {
                Loading = true;
                LoadProgress = 0f;
                LoadingText = "正在检查运行环境…";
                LoadingDetail = "跨源隔离（COOP/COEP）与 SharedArrayBuffer";
                StatusMessage = "正在初始化 WebAssembly 引擎…";
                EngineOptions options = CreateEngineOptions();
                options.Variant = VariantChoice;
                options.Build = BuildChoice;
                options.OnNetProgress = p =>
                {
                    LoadingText = "正在下载 NNUE 权重…";
                    LoadProgress = p.Total > 0 ? (float)p.Loaded / p.Total : 0f;
                    LoadingDetail = $"{MatchModel.FormatBytes(p.Loaded)} / {MatchModel.FormatBytes(p.Total)}";
                };
                _engine?.Dispose();
                _engine = await PikafishEngine.CreateAsync(options);
                _engine.Error += err =>
                {
                    if (Loading)
                    {
                        EngineReady = false;
                        Loading = false;
                        StatusMessage = "引擎不可用";
                    }
                    LogError(err.Message);
                };
                _engine.Stderr += line => PrintTool.LogError("[Pikafish][stderr]", line);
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
            StatusMessage = "引擎就绪：" + Caps.BuildLabel(_engine!.Build);
            Announce("引擎就绪：" + Caps.BuildLabel(_engine.Build));
            if (PlayerColor != Side.Red) _ = MaybeEngineMoveAsync(260);
            if (AnalysisOn) _ = StartAnalysisAsync();
        }

        private static void LogError(string message)
        {
            PrintTool.LogError("[Pikafish]", message);
        }

        public void Pump()
        {
            _engine?.Pump();
            if (_engine != null && Loading && _engine.IsInitialized) FinishEngineReady();
            if (HintMove.HasValue && Environment.TickCount64 >= _hintExpireMs)
            {
                SetHint(null);
            }
        }

        public void Announce(string message)
        {
            EventManager.Publish(new ToastEvent(message, Environment.TickCount64 + 2600));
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
            ClearSelection();
        }

        /// <summary>仅切换执子（含棋盘翻转与焦点），不重置棋局；用于开始界面与开局前配置。</summary>
        public void SetPlayerSide(Side side)
        {
            if (PlayerColor == side) return;
            PlayerColor = side;
            Flipped = side == Side.Black;
            FocusSquare = new Square(4, side == Side.Red ? 0 : 9);
        }

        public void SetPlayerColor(Side side, int engineDelayMs = 300)
        {
            if (PlayerColor == side) return;
            SetPlayerSide(side);
            StartNewGame(engineDelayMs);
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
            FocusSquare = square;
            if (Thinking || Game.Status().Over || Game.Turn != PlayerColor) return;

            if (Selected.HasValue)
            {
                for (int i = 0; i < _legalTargets.Count; i++)
                {
                    Move candidate = _legalTargets[i];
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
                Select(square);
                EmitSound("select");
            }
            else
            {
                if (hadSelection || piece.HasValue) EmitSound("invalid");
                ClearSelection();
            }
        }

        public void CommitMove(Move move)
        {
            StopAnalysis();
            Cancel(ref _activeCts);
            SetHint(null);
            ApplyMove(Game, move, out GameStatus status);
            ClearSelection();
            ClearAnalysis();
            if (!status.Over && Game.Turn != PlayerColor)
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
            ClearSelection();
            SetHint(null);
            ClearAnalysis();
            EventManager.Publish(new GameResetEvent(Game, true));
            if (Game.Turn != PlayerColor) _ = MaybeEngineMoveAsync(180);
            else if (AnalysisOn) _ = StartAnalysisAsync();
        }

        public void StartNewGame(int engineDelayMs = 300)
        {
            StopAllSearches();
            Game = new Game();
            ClearSelection();
            SetHint(null);
            ClearAnalysis();
            StatusMessage = "已开始新的一局";
            EventManager.Publish(new GameResetEvent(Game, false));
            if (Game.Turn != PlayerColor) _ = MaybeEngineMoveAsync(engineDelayMs);
            else if (AnalysisOn) _ = StartAnalysisAsync();
        }

        public void ToggleFlip()
        {
            Flipped = !Flipped;
        }

        public void SetDifficulty(int level)
        {
            int clamped = Math.Clamp(level, 1, Levels.Length);
            if (Difficulty == clamped) return;
            Difficulty = clamped;
        }

        public void CycleDifficulty()
        {
            SetDifficulty(Difficulty >= Levels.Length ? 1 : Difficulty + 1);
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
            if (!level.Random && (_engine == null || !EngineReady))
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
            if (!level.Random && (_engine == null || !EngineReady)) return;
            SetThinking(true);
            ClearSelection();

            CancellationTokenSource cts = new CancellationTokenSource();
            _activeCts = cts;
            ClearAnalysis();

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
                        ApplyMove(currentGame, pick, out _);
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
                PikafishEngine engine = _engine ?? throw new InvalidOperationException("引擎尚未初始化");
                SearchHandle handle = await engine.AnalyzeAsync(go);
                await foreach (AnalysisInfo info in handle.Updates.ReadAllAsync(cts.Token))
                {
                    SetAnalysisInfo(info, 1);
                }
                SearchResult result = await handle.Result;
                if (cts.IsCancellationRequested || Game != currentGame) return;
                if (result.Bestmove == "(none)") return;

                Move? move = RulesTypes.ParseUcci(result.Bestmove);
                if (!move.HasValue || !currentGame.IsLegal(move.Value))
                    throw new RulesError($"引擎返回了非法着法：{result.Bestmove}");
                PrintTool.Log("[Pikafish] 机器人引擎走子", result.Bestmove,
                    Notation.ToChineseNotation(currentGame.Position, move.Value));
                ApplyMove(currentGame, move.Value, out _);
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
                SetThinking(false);
                ClearAnalysis();
                if (AnalysisOn) _ = StartAnalysisAsync();
            }
        }

        private async Task StartAnalysisAsync()
        {
            if (!AnalysisOn || _engine == null || !EngineReady || Thinking || Game.Status().Over) return;
            StopAnalysis();
            CancellationTokenSource cts = new CancellationTokenSource();
            _analysisCts = cts;
            Game currentGame = Game;

            try
            {
                SearchHandle handle = await _engine.AnalyzeAsync(new GoParams
                {
                    Fen = currentGame.Fen,
                    Depth = 22,
                    MultiPV = 3,
                    CancellationToken = cts.Token,
                });
                await foreach (AnalysisInfo info in handle.Updates.ReadAllAsync(cts.Token))
                {
                    if (cts.IsCancellationRequested || Game != currentGame) break;
                    SetAnalysisInfo(info, info.Multipv ?? 1);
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
            if (_engine == null || !EngineReady || Thinking || Game.Status().Over) return;
            StopAnalysis();
            SetThinking(true);
            ClearSelection();
            try
            {
                SearchHandle handle = await _engine.AnalyzeAsync(new GoParams
                {
                    Fen = Game.Fen,
                    Depth = 12,
                    Movetime = 1200,
                });
                await foreach (AnalysisInfo info in handle.Updates.ReadAllAsync())
                {
                    SetAnalysisInfo(info, 1);
                }
                SearchResult result = await handle.Result;
                Move? move = RulesTypes.ParseUcci(result.Bestmove);
                if (move.HasValue && Game.IsLegal(move.Value))
                {
                    SetHint(move);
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
                SetThinking(false);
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
            SetThinking(false);
            _engine?.Stop();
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

        public void Dispose()
        {
            StopAllSearches();
            _engine?.Dispose();
            _engine = null;
        }
    }
}
