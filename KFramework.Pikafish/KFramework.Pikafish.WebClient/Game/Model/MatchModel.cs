using KFramework.MonoGame;
using KFramework.MonoGameExtend;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 数据层核心：人机对弈状态机、规则裁决与 WASM 引擎搜索编排（移植自 pikafish-js/apps/demo/src/main.ts）。
    /// 不依赖任何视图/组件类型；状态变化通过 <see cref="EventManager"/> 发布领域事件，视图只读状态并调用命令方法。
    /// </summary>
    public sealed class MatchModel
    {
        /// <summary>AI 难度档位：引擎搜索深度/时间上限，或随机走子标记。</summary>
        public sealed class Level
        {
            /// <summary>界面显示的档位名称。</summary>
            public string Name { get; set; } = string.Empty;
            /// <summary>引擎搜索深度上限（层）。</summary>
            public int Depth { get; set; }
            /// <summary>引擎搜索时间上限（毫秒）。</summary>
            public int Movetime { get; set; }
            /// <summary>是否随机走子（不调用引擎，仅从合法着法中随机选择）。</summary>
            public bool Random { get; set; }
        }

        /// <summary>全部可选难度档位，按由弱到强排列，索引 + 1 即界面难度编号。</summary>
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

        /// <summary>当前选中棋子可走到的合法着法缓存（供棋盘高亮落点与点击换算）。</summary>
        private readonly List<Move> _legalTargets = new List<Move>();
        /// <summary>当前局面分析结果按主变序号（MultiPV）缓存的信息行。</summary>
        private readonly Dictionary<int, AnalysisInfo> _analysisRows = new Dictionary<int, AnalysisInfo>();
        /// <summary>当前引擎走子搜索的取消令牌源。</summary>
        private CancellationTokenSource? _activeCts;
        /// <summary>当前后台局面分析的取消令牌源。</summary>
        private CancellationTokenSource? _analysisCts;
        /// <summary>提示着法自动清除定时器（KTween 计时）。</summary>
        private KTween.Handle _hintTimer;
        /// <summary>底层引擎会话（WASM 引擎或 C# NNUE 引擎）；未初始化或已释放时为 null。</summary>
        private IEngineSession? _engine;

        /// <summary>当前对局实例（棋盘局面、走子历史与裁决状态）。</summary>
        public Game Game { get; private set; } = new Game();
        /// <summary>玩家执子方（红/黑），决定可操作棋子与翻转视角。</summary>
        public Side PlayerColor { get; private set; } = Side.Red;
        /// <summary>当前 AI 难度编号（1 起，对应 <see cref="Levels"/> 索引 + 1）。</summary>
        public int Difficulty { get; private set; } = 4;
        /// <summary>棋盘是否翻转显示（玩家执黑时默认翻转）。</summary>
        public bool Flipped { get; private set; }
        /// <summary>是否启用后台引擎局面分析（默认开启）。</summary>
        public bool AnalysisOn { get; private set; } = true;
        /// <summary>WASM 引擎是否已完成初始化并可用（C# 引擎同样经由此状态）。</summary>
        public bool EngineReady { get; private set; }
        /// <summary>引擎或机器人当前是否正在思考（搜索中）。</summary>
        public bool Thinking { get; private set; }
        /// <summary>当前选中的己方棋子坐标；未选中时为 null。</summary>
        public Square? Selected { get; private set; }
        /// <summary>键盘焦点所在棋盘格。</summary>
        public Square FocusSquare { get; private set; } = new Square(4, 0);
        /// <summary>棋盘是否已获得键盘/操作焦点。</summary>
        public bool BoardFocused { get; private set; }
        /// <summary>当前选中棋子的全部合法目标着法。</summary>
        public IReadOnlyList<Move> LegalTargets => _legalTargets;
        /// <summary>当前提示着法（由“提示”按钮/引擎给出，超时或新走子后清空）。</summary>
        public Move? HintMove { get; private set; }
        /// <summary>最近一次分析得到的最新引擎信息行。</summary>
        public AnalysisInfo? LatestInfo { get; private set; }
        /// <summary>按主变序号索引的当前分析行集合。</summary>
        public IReadOnlyDictionary<int, AnalysisInfo> AnalysisRows => _analysisRows;
        /// <summary>底部状态栏展示的当前状态文案。</summary>
        public string StatusMessage { get; private set; } = "正在准备棋盘…";
        /// <summary>是否处于引擎资产加载阶段（加载期间禁止对局操作）。</summary>
        public bool Loading { get; private set; } = true;
        /// <summary>加载进度弹层的主标题文案。</summary>
        public string LoadingText { get; private set; } = "正在下载 NNUE 权重…";
        /// <summary>加载进度弹层的详细说明文案。</summary>
        public string LoadingDetail { get; private set; } = "首次加载约 48 MB，之后会从缓存读取。";
        /// <summary>加载进度（0~1），网络下载阶段按字节比例更新。</summary>
        public float LoadProgress { get; private set; }
        /// <summary>开始界面选中的引擎类型：WASM 引擎 / C# NNUE 引擎。</summary>
        public EngineKind EngineKindChoice { get; private set; } = EngineKind.CppNnue;
        /// <summary>开始界面选中的构建策略（仅 WASM 引擎使用）：auto / threads-simd / single-simd / single-nosimd。</summary>
        public string BuildChoice { get; private set; } = "auto";
        /// <summary>引擎类型的中文展示名。</summary>
        public string EngineKindLabel => EngineKindChoice == EngineKind.CSharpNnue ? "C# NNUE 引擎" : "C++ NNUE 引擎";
        /// <summary>引擎就绪后的构建/实现展示名；未就绪时为 null。</summary>
        public string? EngineBuildLabel => EngineReady ? _engine?.DisplayLabel : null;
        /// <summary>引擎就绪后回报的线程数、置换表与网络信息；未就绪时为 null。</summary>
        public ReadyInfo? EngineInfo => _engine?.InfoReady;

        /// <summary>发布一条界面音效事件。</summary>
        private static void EmitSound(string key)
        {
            EventManager.Publish(new SoundEvent(key));
        }

        /// <summary>按走子结果选择走子音效：将杀 / 将军 / 吃子 / 普通落子。</summary>
        private void EmitMoveSound(MoveRecord record)
        {
            GameStatus status = Game.Status();
            if (status.Over && status.Reason == GameReason.Checkmate) EmitSound("checkmate");
            else if (record.Check) EmitSound("check");
            else if (record.Captured.HasValue) EmitSound("capture");
            else EmitSound("move");
        }

        /// <summary>选中指定棋子并计算其全部合法目标着法，同时发布选中变化事件。</summary>
        private void Select(Square square)
        {
            Selected = square;
            _legalTargets.Clear();
            _legalTargets.AddRange(Game.LegalMovesFrom(square));
            EventManager.Publish(new SelectionChangedEvent(square));
        }

        /// <summary>清空当前选子与合法目标缓存，状态确有变化时发布选中变化事件。</summary>
        private void ClearSelection()
        {
            if (!Selected.HasValue && _legalTargets.Count == 0) return;
            Selected = null;
            _legalTargets.Clear();
            EventManager.Publish(new SelectionChangedEvent(null));
        }

        /// <summary>更新提示着法，值未变化时不重复发布事件；有提示时用 KTween 定时 6 秒后自动清除。</summary>
        private void SetHint(Move? hint)
        {
            if (HintMove.HasValue == hint.HasValue)
            {
                if (!hint.HasValue) return;
                if (HintMove.GetValueOrDefault().Equals(hint.GetValueOrDefault())) return;
            }
            _hintTimer.Cancel();
            _hintTimer = default;
            HintMove = hint;
            EventManager.Publish(new HintChangedEvent(hint));
            if (hint.HasValue)
                _hintTimer = KTween.delayedCall(6f, () => SetHint(null)).GetHandle();
        }

        /// <summary>切换“引擎思考中”状态并发布事件。</summary>
        private void SetThinking(bool thinking)
        {
            if (Thinking == thinking) return;
            Thinking = thinking;
            EventManager.Publish(new ThinkingChangedEvent(thinking));
        }

        /// <summary>记录一行分析结果（含中文主变转换）并发布分析更新事件。</summary>
        private void SetAnalysisInfo(AnalysisInfo info, int multipv)
        {
            LatestInfo = info;
            _analysisRows[multipv] = info;
            EventManager.Publish(new AnalysisUpdatedEvent(multipv, info, PvToChinese(info.Pv)));
        }

        /// <summary>清空全部分析结果；此前有数据时发布分析清空事件。</summary>
        private void ClearAnalysis()
        {
            bool had = _analysisRows.Count > 0 || LatestInfo != null;
            _analysisRows.Clear();
            LatestInfo = null;
            if (had) EventManager.Publish(new AnalysisClearedEvent());
        }

        /// <summary>
        /// 在指定对局上执行一步合法着法：更新棋局、播放走子音效、发布走子事件；
        /// 若局面已终局则同时发布终局事件（携带回合数、玩家执色与难度名）。
        /// </summary>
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

        /// <summary>构造引擎默认选项：Worker 地址、各构建产物路径、NNUE 网络地址与校验值。</summary>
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

        /// <summary>
        /// 异步初始化当前选中的引擎：WASM 引擎按构建选择加载 Worker 与 WASM 资产；
        /// C# NNUE 引擎下载同一份 NNUE 权重后调用 KFramework.Pikafish.Engine 创建会话。
        /// 初始化后的就绪检测与消息推进由 <see cref="Pump"/> 每帧驱动，不在本方法内阻塞等待。
        /// </summary>
        public async Task InitializeAsync()
        {
            StopAllSearches();
            ClearAnalysis();
            _engine?.Dispose();
            _engine = null;
            EngineReady = false;
            Loading = true;
            LoadProgress = 0f;
            try
            {
                EngineOptions options = CreateEngineOptions();
                options.Build = BuildChoice;
                options.OnNetProgress = p =>
                {
                    LoadingText = "正在下载 NNUE 权重…";
                    LoadProgress = p.Total > 0 ? (float)p.Loaded / p.Total : 0f;
                    LoadingDetail = $"{FormatBytes(p.Loaded)} / {FormatBytes(p.Total)}";
                };

                IEngineSession session;
                if (EngineKindChoice == EngineKind.CSharpNnue)
                {
                    LoadingText = "正在加载 NNUE 权重…";
                    LoadingDetail = "C# 引擎在独立 Worker 中下载并解压 NNUE 权重（约 48 MB）";
                    StatusMessage = "正在初始化 C# NNUE 引擎…";
                    session = CSharpEngineSession.Create(options);
                }
                else
                {
                    LoadingText = "正在检查运行环境…";
                    LoadingDetail = "跨源隔离（COOP/COEP）与 SharedArrayBuffer";
                    StatusMessage = "正在初始化 WebAssembly 引擎…";
                    CppPikafishEngine wasm = await CppPikafishEngine.CreateAsync(options);
                    wasm.Stderr += line => PrintTool.LogError("[Pikafish][stderr]", line);
                    session = wasm;
                }
                session.Error += err =>
                {
                    if (Loading)
                    {
                        EngineReady = false;
                        Loading = false;
                        StatusMessage = "引擎不可用";
                    }
                    LogError(err.Message);
                };
                _engine = session;
            }
            catch (Exception ex)
            {
                EngineReady = false;
                Loading = false;
                StatusMessage = "引擎不可用";
                LogError("初始化失败：" + ex);
            }
        }

        /// <summary>引擎完成初始化后的收尾：更新就绪状态、提示消息，并在需要时触发 AI 走子或局面分析。</summary>
        private void FinishEngineReady()
        {
            EngineReady = true;
            Loading = false;
            StatusMessage = "引擎就绪：" + (_engine?.DisplayLabel ?? EngineKindLabel);
            Announce(StatusMessage);
            if (PlayerColor != Side.Red) _ = MaybeEngineMoveAsync(260);
            if (AnalysisOn) _ = StartAnalysisAsync();
        }

        /// <summary>统一带 [Pikafish] 前缀输出错误日志。</summary>
        private static void LogError(string message)
        {
            PrintTool.LogError("[Pikafish]", message);
        }

        /// <summary>每帧泵送引擎消息并检测 isready 完成。</summary>
        public void Pump()
        {
            _engine?.Pump();
            if (_engine != null && Loading && _engine.IsInitialized) FinishEngineReady();
        }

        /// <summary>发布一条 Toast 提示消息（由视图层用 KTween 控制显示与淡出）。</summary>
        public void Announce(string message)
        {
            EventManager.Publish(new ToastEvent(message));
        }

        /// <summary>按文件/横线增量移动键盘焦点，并夹紧在棋盘范围内。</summary>
        public void MoveFocus(int df, int dr)
        {
            FocusSquare = new Square(
                Math.Clamp(FocusSquare.File + df, 0, 8),
                Math.Clamp(FocusSquare.Rank + dr, 0, 9));
            BoardFocused = true;
        }

        /// <summary>键盘确认焦点格：等价于鼠标点击该格。</summary>
        public void ConfirmFocus()
        {
            BoardFocused = true;
            OnSquare(FocusSquare);
        }

        /// <summary>取消当前选子（不改变对局状态）。</summary>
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

        /// <summary>切换玩家执子并立即重开一局（用于开始界面确认执子）。</summary>
        public void SetPlayerColor(Side side, int engineDelayMs = 300)
        {
            if (PlayerColor == side) return;
            SetPlayerSide(side);
            StartNewGame(engineDelayMs);
        }

        /// <summary>循环切换引擎类型（WASM 引擎 ↔ C# NNUE 引擎），切换后立即重新初始化。</summary>
        public void CycleEngineKind()
        {
            if (Loading) return;
            EngineKindChoice = EngineKindChoice == EngineKind.CppNnue ? EngineKind.CSharpNnue : EngineKind.CppNnue;
            Announce("切换引擎：" + EngineKindLabel);
            _ = InitializeAsync();
        }

        /// <summary>循环切换 WASM 构建策略（auto → threads-simd → single-simd → single-nosimd），切换后立即重新初始化。</summary>
        public void CycleBuild()
        {
            if (Loading || EngineKindChoice != EngineKind.CppNnue) return;
            string[] choices = { "auto", "threads-simd", "single-simd", "single-nosimd" };
            int index = Array.IndexOf(choices, BuildChoice);
            BuildChoice = choices[(index + 1) % choices.Length];
            Announce("切换构建：" + BuildChoice);
            _ = InitializeAsync();
        }

        /// <summary>
        /// 处理棋盘格点击：已选子且点到合法目标则落子；点到己方棋子则选中/改选；否则取消选子并播放无效音效。
        /// </summary>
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

        /// <summary>执行玩家着法：停止分析/提示，落子后若轮到 AI 则调度引擎走子。</summary>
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

        /// <summary>悔棋：回退到玩家上一回合（包含 AI 的应手），随后恢复分析或重新让 AI 走子。</summary>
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

        /// <summary>重开一局：重置棋盘与选择、清空分析与提示并广播重置事件；必要时让 AI 先手或开始分析。</summary>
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

        /// <summary>反转棋盘显示方向（不改变实际棋局）。</summary>
        public void ToggleFlip()
        {
            Flipped = !Flipped;
        }

        /// <summary>设置 AI 难度编号（1~7，越界自动夹紧）。</summary>
        public void SetDifficulty(int level)
        {
            int clamped = Math.Clamp(level, 1, Levels.Length);
            if (Difficulty == clamped) return;
            Difficulty = clamped;
        }

        /// <summary>循环递增 AI 难度（到顶后回到第 1 档）。</summary>
        public void CycleDifficulty()
        {
            SetDifficulty(Difficulty >= Levels.Length ? 1 : Difficulty + 1);
        }

        /// <summary>切换后台引擎分析开关；开启时立即发起分析，关闭时中止当前分析。</summary>
        public void ToggleAnalysis()
        {
            AnalysisOn = !AnalysisOn;
            if (AnalysisOn) _ = StartAnalysisAsync();
            else StopAnalysis();
        }

        /// <summary>请求引擎给出当前局面的最佳着法提示（异步，结果显示 6 秒）。</summary>
        public void ShowHint()
        {
            _ = ShowHintAsync();
        }

        /// <summary>获取当前难度档位，编号异常时回退到第 4 档。</summary>
        private Level CurrentLevel()
        {
            return Difficulty >= 1 && Difficulty <= Levels.Length ? Levels[Difficulty - 1] : Levels[3];
        }

        /// <summary>延迟调度 AI 走子：检查难度与引擎就绪条件，等待指定延时后再次确认局面仍轮到 AI。</summary>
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
            await WaitSeconds(delayMs / 1000f);
            if (Thinking || Game.Status().Over || Game.Turn == PlayerColor) return;
            await EngineMoveAsync();
        }

        /// <summary>基于 KTween 的异步等待计时器（替代 Task.Delay，跟随引擎帧更新与 timeScale）。</summary>
        private static Task WaitSeconds(float seconds)
        {
            TaskCompletionSource<bool> tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            KTween.delayedCall(seconds, () => tcs.TrySetResult(true)).GetHandle();
            return tcs.Task;
        }

        /// <summary>执行 AI 走子：随机档位直接随机挑合法着法，其余档位调用引擎搜索并落子；结束后恢复分析。</summary>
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
                    await WaitSeconds(0.32f);
                    List<Move> moves = currentGame.LegalMoves();
                    if (moves.Count > 0)
                    {
                        Move pick = moves[RandomTool.RandomArrayIndex(0, moves.Count)];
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
                IEngineSession engine = _engine ?? throw new InvalidOperationException("引擎尚未初始化");
                SearchHandle handle = await engine.AnalyzeAsync(go);
                await foreach (AnalysisInfo info in handle.Updates.ReadAllAsync(cts.Token))
                {
                    SetAnalysisInfo(info, 1);
                }
                SearchResult result = await handle.Result;
                if (cts.IsCancellationRequested || Game != currentGame) return;
                if (!result.Bestmove.HasValue) return;

                Move move = result.Bestmove.Value;
                if (!currentGame.IsLegal(move))
                    throw new RulesError($"引擎返回了非法着法：{RulesTypes.MoveToUcci(move)}");
                PrintTool.Log("[Pikafish] 机器人引擎走子", RulesTypes.MoveToUcci(move),
                    Notation.ToChineseNotation(currentGame.Position, move));
                ApplyMove(currentGame, move, out _);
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

        /// <summary>
        /// 后台局面分析：以 MultiPV=3、深度 22 持续分析当前局面，把 info 流写入分析行。
        /// 单次搜索结束（WASM 引擎到达深度上限，或 C# Worker 引擎的单片时长到期）后，
        /// 只要分析仍开启且局面未变就立刻重发，形成连续的实时分析。
        /// </summary>
        private async Task StartAnalysisAsync()
        {
            if (!AnalysisOn || _engine == null || !EngineReady || Thinking || Game.Status().Over) return;
            StopAnalysis();
            IEngineSession engine = _engine;
            CancellationTokenSource cts = new CancellationTokenSource();
            CancellationToken token = cts.Token;
            _analysisCts = cts;
            Game currentGame = Game;

            try
            {
                while (!token.IsCancellationRequested && AnalysisOn && !Thinking
                    && !Game.Status().Over && ReferenceEquals(Game, currentGame) && ReferenceEquals(_engine, engine))
                {
                    SearchHandle handle = await engine.AnalyzeAsync(new GoParams
                    {
                        Fen = currentGame.Fen,
                        Depth = 22,
                        MultiPV = 3,
                        CancellationToken = token,
                    });
                    await foreach (AnalysisInfo info in handle.Updates.ReadAllAsync(token))
                    {
                        if (token.IsCancellationRequested || !ReferenceEquals(Game, currentGame)) break;
                        SetAnalysisInfo(info, info.Multipv ?? 1);
                    }
                    if (token.IsCancellationRequested || !AnalysisOn || Thinking
                        || !ReferenceEquals(Game, currentGame) || Game.Status().Over || !ReferenceEquals(_engine, engine))
                        break;
                    await handle.Result;
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException)
            {
            }
            catch (PikafishError err) when (err.Code == EngineErrorCode.SearchAborted || err.Code == EngineErrorCode.Disposed)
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

        /// <summary>向引擎请求一次短搜索（深度 12 / 1.2 秒）作为提示着法，设置 6 秒有效期并在结束后恢复分析。</summary>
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
                Move? move = result.Bestmove;
                if (move.HasValue && Game.IsLegal(move.Value))
                {
                    SetHint(move);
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

        /// <summary>取消并清理当前后台分析任务。</summary>
        private void StopAnalysis()
        {
            Cancel(ref _analysisCts);
        }

        /// <summary>取消所有进行中的搜索（AI 走子与分析），复位思考状态并通知引擎中止。</summary>
        private void StopAllSearches()
        {
            Cancel(ref _activeCts);
            Cancel(ref _analysisCts);
            SetThinking(false);
            _engine?.Stop();
        }

        /// <summary>取消并释放 CancellationTokenSource，同时把引用置空（忽略取消/释放回调中的异常）。</summary>
        private static void Cancel(ref CancellationTokenSource? cts)
        {
            // 先取局部副本并置空字段：Cancel 会同步触发等待方/续体的 finally，
            // 它们可能回写字段（如 _analysisCts = null），不能让 ref 参数指向的对象被改掉。
            CancellationTokenSource? source = cts;
            cts = null;
            if (source == null) return;
            try { source.Cancel(); } catch { }
            try { source.Dispose(); } catch { }
        }

        /// <summary>把引擎 PV 着法序列转换为中文记谱（最多 10 步，遇到非法着法提前截断）。</summary>
        public string PvToChinese(List<Move>? pv)
        {
            if (pv == null || pv.Count == 0) return string.Empty;
            Position position = Game.Position;
            List<string> parts = new List<string>();
            int count = Math.Min(10, pv.Count);
            for (int i = 0; i < count; i++)
            {
                Move move = pv[i];
                if (!MoveGen.IsLegalMove(position, move)) break;
                parts.Add(Notation.ToChineseNotation(position, move));
                position = MoveGen.ApplyMove(position, move);
            }
            return string.Join(" ", parts);
        }

        /// <summary>
        /// 把引擎评分格式化为界面显示文本。
        /// 输出规则（符号均以“行棋方/引擎思考方”为视角）：
        /// <list type="bullet">
        /// <item><description>无评分（<c>info</c> 或 <c>score</c> 为空）：返回 <c>"--"</c> 占位，表示引擎尚未给出评估。</description></item>
        /// <item><description>将杀评分（<see cref="ScoreType.Mate"/>）：<c>Value</c> 为“将杀所需步数”。
        /// <c>Value &gt; 0</c> 表示行棋方可以强制将死对手，输出 <c>"+M步数"</c>（如 <c>+M3</c>）；
        /// <c>Value &lt; 0</c> 表示行棋方将被对手将死，输出 <c>"-M步数"</c>（如 <c>-M3</c>）；
        /// <c>Value == 0</c> 表示已经处于将杀状态，输出 <c>"杀"</c>。</description></item>
        /// <item><description>普通评分（<see cref="ScoreType.Cp"/>）：<c>Value</c> 单位为“厘兵分”（100 = 1 个兵的优势），
        /// 除以 100 换算成兵数并保留两位小数。优势（正数）带 <c>"+"</c> 前缀，如 <c>"+1.25"</c>；
        /// 劣势（负数）自带 <c>"-"</c> 前缀，如 <c>"-0.50"</c>（<c>"-0.00"</c> 这类情况按零分显示 <c>"0.00"</c>）；
        /// <c>0</c> 显示 <c>"0.00"</c> 表示均势。因此 <c>+</c> = 优势、<c>-</c> = 劣势、<c>--</c> = 暂无评分。</description></item>
        /// </list>
        /// </summary>
        public static string FormatScore(AnalysisInfo? info)
        {
            ScoreInfo? score = info?.Score;
            if (score == null) return "--";
            if (score.Type == ScoreType.Mate)
            {
                // 将杀步数：0 = 已杀，正 = 己方可杀对方，负 = 己方被杀。
                if (score.Value == 0) return "杀";
                return (score.Value > 0 ? "+" : "-") + "M" + Math.Abs(score.Value);
            }
            // 厘兵分 → 兵数（两位小数）；正数补 "+"，负数使用 ASCII '-'，-0.00 归一为 0.00。
            double value = score.Value / 100.0;
            string text = value.ToString("F2", CultureInfo.InvariantCulture);
            return value > 0 ? "+" + text : text == "-0.00" ? "0.00" : text;
        }

        /// <summary>把每秒节点数格式化为 K/M 单位文本。</summary>
        public static string FormatNps(int nps)
        {
            if (nps >= 1000000) return (nps / 1000000.0).ToString("F2", CultureInfo.InvariantCulture) + "M n/s";
            if (nps >= 1000) return (nps / 1000.0).ToString("F0", CultureInfo.InvariantCulture) + "K n/s";
            return nps + " n/s";
        }

        /// <summary>把字节数格式化为 B/KB/MB 文本；非正数显示占位符。</summary>
        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "—";
            if (bytes >= 1024 * 1024) return (bytes / 1024.0 / 1024.0).ToString("F1", CultureInfo.InvariantCulture) + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("F0", CultureInfo.InvariantCulture) + " KB";
            return bytes + " B";
        }

        /// <summary>把局面状态转换为结果文案（如“红方胜 · 将死”“和棋 · 子力不足”）。</summary>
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

        /// <summary>释放模型资源：中止所有搜索并销毁底层引擎。</summary>
        public void Dispose()
        {
            _hintTimer.Cancel();
            StopAllSearches();
            _engine?.Dispose();
            _engine = null;
        }
    }
}
