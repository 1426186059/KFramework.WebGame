using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using EngineBestmoveInfo = KFramework.Pikafish.Engine.Search.BestmoveInfo;
using EngineCallbacks = KFramework.Pikafish.Engine.Search.SearchCallbacks;
using EngineCore = KFramework.Pikafish.Engine.Core;
using EngineInfoFull = KFramework.Pikafish.Engine.Search.InfoFull;
using EngineInfoIteration = KFramework.Pikafish.Engine.Search.InfoIteration;
using EngineInfoShort = KFramework.Pikafish.Engine.Search.InfoShort;
using EngineLimits = KFramework.Pikafish.Engine.Search.SearchLimits;
using EngineMove = KFramework.Pikafish.Engine.Core.Move;
using EngineScoreUtil = KFramework.Pikafish.Engine.Search.ScoreUtil;
using EngineSession = KFramework.Pikafish.Engine.Search.PikafishEngine;
using EngineUciFormatter = KFramework.Pikafish.Engine.Search.UciFormatter;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// C# NNUE 引擎会话：把 KFramework.Pikafish.Engine 的纯 C# 移植引擎适配成与
    /// WASM 引擎一致的 <see cref="IEngineSession"/> 接口（相同的 <see cref="SearchHandle"/> 语义）。
    /// 流程：JS 带进度拉取 NNUE → SHA-256 校验 → 解压并加载权重 → 后台线程搜索；
    /// 搜索线程只把回调放入队列，所有引擎状态变更与结果派发都由主线程 <see cref="Pump"/> 完成。
    /// </summary>
    public sealed class CSharpEngineSession : IEngineSession
    {
        /// <summary>一次搜索的运行时状态（跨搜索线程与主线程共享，队列加锁保护）。</summary>
        private sealed class SearchRun
        {
            /// <summary>info 更新流：主线程写入，允许同步续体以保证消费方仍在主线程执行。</summary>
            public readonly Channel<AnalysisInfo> Updates = Channel.CreateUnbounded<AnalysisInfo>(
                new UnboundedChannelOptions { SingleReader = true, AllowSynchronousContinuations = true });
            /// <summary>搜索结束后按时间顺序汇总的 info 列表。</summary>
            public readonly List<AnalysisInfo> Infos = new List<AnalysisInfo>();
            /// <summary>搜索线程写入、主线程读取的待派发 info 队列。</summary>
            public readonly Queue<AnalysisInfo> PendingInfos = new Queue<AnalysisInfo>();
            /// <summary>跨线程共享状态的同步对象。</summary>
            public readonly object Gate = new object();
            /// <summary>最终搜索结果任务。</summary>
            public readonly TaskCompletionSource<SearchResult> Result = new TaskCompletionSource<SearchResult>();
            /// <summary>请求参数：起始局面 FEN。</summary>
            public string Fen = string.Empty;
            /// <summary>请求参数：起始局面后的着法序列（UCCI 字符串，可为 null）。</summary>
            public List<string>? Moves;
            /// <summary>请求参数：主变路数。</summary>
            public int MultiPv = 1;
            /// <summary>请求参数：搜索限制。</summary>
            public EngineLimits Limits = new EngineLimits();
            /// <summary>最近一条 info。</summary>
            public AnalysisInfo? LastInfo;
            /// <summary>bestmove 回调产出的原始结果。</summary>
            public EngineBestmoveInfo Bestmove;
            /// <summary>搜索过程抛出的异常（若有）。</summary>
            public Exception? Error;
            /// <summary>搜索线程已结束（正常或异常）。</summary>
            public bool Finished;
            /// <summary>搜索被主动取消（Stop / 取消令牌 / 被新请求取代）。</summary>
            public bool Aborted;
            /// <summary>已请求停止（搜索线程可见，避免 StartSearching 重置 Stop 后漏停）。</summary>
            public volatile bool CancelRequested;
            /// <summary>搜索开始时间戳（毫秒）。</summary>
            public long StartedAt;
            /// <summary>取消令牌注册句柄。</summary>
            public CancellationTokenRegistration Registration;
        }

        private readonly EngineOptions _options;
        private readonly string _netUrl;
        private readonly EngineCallbacks _callbacks = new EngineCallbacks();
        /// <summary>尚未启动就被新请求取代、待主线程收束为“已中止”的请求。</summary>
        private readonly Queue<SearchRun> _superseded = new Queue<SearchRun>();

        private EngineSession? _engine;
        private ReadyInfo? _readyInfo;
        private bool _fetchStarted;
        private bool _initFailed;
        private bool _disposed;
        /// <summary>正在后台搜索的请求；主线程读写，搜索线程只读。</summary>
        private volatile SearchRun? _activeRun;
        /// <summary>等待启动的最新请求（同一时间只允许一个活动搜索）。</summary>
        private SearchRun? _pendingRun;

        public EngineKind Kind => EngineKind.CSharpNnue;
        public string DisplayLabel => "C# NNUE 引擎";
        public bool IsInitialized => _readyInfo != null;
        public ReadyInfo? InfoReady => _readyInfo;

        public event Action<PikafishError>? Error;

        private CSharpEngineSession(EngineOptions options, string netUrl)
        {
            _options = options;
            _netUrl = netUrl;
        }

        /// <summary>
        /// 创建 C# 引擎会话并立即发起 NNUE 权重下载；加载进度与就绪状态由每帧 <see cref="Pump"/> 推进。
        /// </summary>
        public static CSharpEngineSession Create(EngineOptions options)
        {
            string netUrl = options.NetUrl ?? string.Empty;
            if (string.IsNullOrEmpty(netUrl))
                throw new PikafishError("Provide netUrl.", EngineErrorCode.NetSourceInvalid);

            CSharpEngineSession session = new CSharpEngineSession(options, netUrl);
            session._callbacks.OnStart = session.HandleStart;
            session._callbacks.OnUpdateNoMoves = session.HandleUpdateNoMoves;
            session._callbacks.OnUpdateFull = session.HandleUpdateFull;
            session._callbacks.OnIter = session.HandleIter;
            session._callbacks.OnBestmove = session.HandleBestmove;

            EngineBridge.BeginNetFetch(netUrl);
            session._fetchStarted = true;
            return session;
        }

        public void Pump()
        {
            if (_disposed) return;
            if (_readyInfo == null)
            {
                if (!_initFailed) PumpFetch();
                return;
            }
            CompleteSuperseded();
            DrainSearch();
            StartPendingIfIdle();
        }

        // ---- 加载阶段 ----

        /// <summary>轮询 JS 侧带进度下载状态；完成后校验哈希并加载 NNUE 权重。</summary>
        private void PumpFetch()
        {
            if (!_fetchStarted) return;
            string json = EngineBridge.GetNetFetchProgressJson();
            if (string.IsNullOrEmpty(json)) return;

            long loaded = 0, total = 0;
            bool done = false;
            string error = string.Empty;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;
                if (root.TryGetProperty("loaded", out JsonElement loadedEl) && loadedEl.TryGetInt64(out long loadedValue))
                    loaded = loadedValue;
                if (root.TryGetProperty("total", out JsonElement totalEl) && totalEl.TryGetInt64(out long totalValue))
                    total = totalValue;
                if (root.TryGetProperty("done", out JsonElement doneEl))
                    done = doneEl.ValueKind == JsonValueKind.True;
                if (root.TryGetProperty("error", out JsonElement errorEl) && errorEl.ValueKind == JsonValueKind.String)
                    error = errorEl.GetString() ?? string.Empty;
            }
            catch (JsonException)
            {
                return;
            }

            _options.OnNetProgress?.Invoke(new NetProgress { Loaded = loaded, Total = total, Cached = false });
            if (!done) return;

            _fetchStarted = false;
            if (error.Length > 0)
            {
                FailInit("下载 NNUE 权重失败：" + error, EngineErrorCode.NetLoadFailed);
                return;
            }

            byte[] bytes;
            try
            {
                bytes = EngineBridge.TakeNetFetchBytes();
            }
            catch (Exception ex)
            {
                FailInit("读取 NNUE 权重失败：" + ex.Message, EngineErrorCode.NetLoadFailed);
                return;
            }
            if (bytes == null || bytes.Length == 0)
            {
                FailInit("NNUE 权重为空。", EngineErrorCode.NetLoadFailed);
                return;
            }

            try
            {
                InitializeEngine(bytes);
            }
            catch (PikafishError err)
            {
                FailInit(err.Message, err.Code);
            }
            catch (Exception ex)
            {
                FailInit("初始化 C# 引擎失败：" + ex.Message, EngineErrorCode.EngineInitFailed);
            }
        }

        /// <summary>校验权重哈希、创建引擎并加载 NNUE（支持 zstd 压缩流与原始权重）。</summary>
        private void InitializeEngine(byte[] bytes)
        {
            if (_options.VerifyNet && !string.IsNullOrEmpty(_options.NetSha256))
            {
                string actual = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                if (!string.Equals(actual, _options.NetSha256, StringComparison.OrdinalIgnoreCase))
                    throw new PikafishError("NNUE 权重 SHA-256 校验失败。", EngineErrorCode.NetHashMismatch);
            }

            EngineSession engine = new EngineSession(null, ".", _callbacks);
            int hashMb = _options.HashMB.HasValue && _options.HashMB.Value > 0
                ? Math.Clamp(_options.HashMB.Value, 1, 512)
                : 32;
            engine.Options.SetOption("Hash", hashMb.ToString(CultureInfo.InvariantCulture));
            engine.Options.SetOption("MultiPV", "1");
            engine.Options.SetOption("UCI_ShowWDL", "true");
            if (!engine.TryLoadNetwork(bytes, _netUrl))
                throw new PikafishError("NNUE 权重格式或架构不受支持。", EngineErrorCode.NetLoadFailed);

            _engine = engine;
            _readyInfo = new ReadyInfo
            {
                Build = BuildName.SingleNoSimd,
                Threads = 1,
                HashMB = hashMb,
                NetBytes = bytes.Length,
                NetCached = false,
            };
        }

        /// <summary>初始化失败：标记并通知上层（加载阶段一律视为不可用）。</summary>
        private void FailInit(string message, EngineErrorCode code)
        {
            _initFailed = true;
            _fetchStarted = false;
            Error?.Invoke(new PikafishError(message, code));
        }

        // ---- 搜索请求（全部在主线程调用） ----

        public Task<SearchHandle> AnalyzeAsync(GoParams parameters)
        {
            AssertAlive();
            if (!IsInitialized || _engine == null)
                throw new PikafishError("Engine is not initialized.", EngineErrorCode.EngineInitFailed);

            Uci.ValidateFen(parameters.Fen);
            if (parameters.Moves != null)
            {
                foreach (Move move in parameters.Moves) Uci.ValidateMove(move);
            }
            if (parameters.SearchMoves != null)
            {
                foreach (Move move in parameters.SearchMoves) Uci.ValidateMove(move);
            }
            if (!parameters.Depth.HasValue && !parameters.Movetime.HasValue
                && !parameters.Nodes.HasValue && !parameters.Infinite)
            {
                parameters.Depth = 12;
            }
            if (parameters.CancellationToken.IsCancellationRequested)
                throw new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);

            // 新请求取代旧请求：中止活动搜索，尚未启动的旧请求延后由主线程收束为“已中止”。
            AbortActiveForNewRequest();
            if (_pendingRun != null)
            {
                SearchRun stale = _pendingRun;
                _pendingRun = null;
                lock (stale.Gate)
                {
                    stale.CancelRequested = true;
                    stale.Aborted = true;
                }
                _superseded.Enqueue(stale);
            }

            SearchRun run = new SearchRun
            {
                StartedAt = Environment.TickCount64,
                Fen = parameters.Fen,
                Moves = parameters.Moves != null && parameters.Moves.Count > 0 ? ToUcciStrings(parameters.Moves) : null,
                MultiPv = Math.Clamp(parameters.MultiPV ?? 1, 1, 128),
                Limits = BuildLimits(parameters),
            };
            if (parameters.CancellationToken.CanBeCanceled)
            {
                run.Registration = parameters.CancellationToken.Register(() =>
                {
                    if (ReferenceEquals(_activeRun, run))
                    {
                        Stop();
                        return;
                    }
                    lock (run.Gate)
                    {
                        if (run.Finished) return;
                        run.CancelRequested = true;
                        run.Aborted = true;
                    }
                });
            }

            _pendingRun = run;
            return Task.FromResult(new SearchHandle
            {
                Updates = run.Updates.Reader,
                Result = run.Result.Task,
                Stop = () => Stop(),
            });
        }

        public void Stop()
        {
            SearchRun? active = _activeRun;
            if (active != null)
            {
                lock (active.Gate)
                {
                    if (!active.Finished)
                    {
                        active.CancelRequested = true;
                        active.Aborted = true;
                    }
                }
                try { _engine?.Stop(); } catch { }
            }
            SearchRun? pending = _pendingRun;
            if (pending != null)
            {
                lock (pending.Gate)
                {
                    pending.CancelRequested = true;
                    pending.Aborted = true;
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            SearchRun? active = _activeRun;
            if (active != null)
            {
                lock (active.Gate)
                {
                    active.CancelRequested = true;
                    active.Aborted = true;
                }
                try { _engine?.Stop(); } catch { }
                FinishRun(active, new PikafishError("Engine disposed.", EngineErrorCode.Disposed));
            }
            _activeRun = null;

            PikafishError disposedError = new PikafishError("Engine disposed.", EngineErrorCode.Disposed);
            while (_superseded.Count > 0)
                FinishRun(_superseded.Dequeue(), disposedError);
            if (_pendingRun != null)
            {
                FinishRun(_pendingRun, disposedError);
                _pendingRun = null;
            }
            _engine = null;
        }

        private void AssertAlive()
        {
            if (_disposed) throw new PikafishError("Engine has been disposed.", EngineErrorCode.Disposed);
        }

        /// <summary>中止正在搜索的请求（不等待其结束，由后续 Pump 收束）。</summary>
        private void AbortActiveForNewRequest()
        {
            SearchRun? active = _activeRun;
            if (active == null) return;
            lock (active.Gate)
            {
                if (!active.Finished)
                {
                    active.CancelRequested = true;
                    active.Aborted = true;
                }
            }
            try { _engine?.Stop(); } catch { }
        }

        private static List<string> ToUcciStrings(List<Move> moves)
        {
            List<string> result = new List<string>(moves.Count);
            foreach (Move move in moves) result.Add(RulesTypes.MoveToUcci(move));
            return result;
        }

        // 浏览器端 WASM 为单线程运行时，C# 引擎搜索会占用主线程；给单次搜索设置时长上限，
        // 避免一次长时间搜索把游戏循环冻住（后台分析切得更短，走子/提示稍长）。
        private const int MoveSearchSliceMs = 400;
        private const int AnalysisSearchSliceMs = 150;

        private static EngineLimits BuildLimits(GoParams parameters)
        {
            EngineLimits limits = new EngineLimits();
            if (parameters.Depth.HasValue) limits.Depth = Math.Max(1, parameters.Depth.Value);
            if (parameters.Nodes.HasValue) limits.Nodes = (ulong)Math.Max(0, parameters.Nodes.Value);
            limits.Infinite = parameters.Infinite;

            bool analysis = parameters.MultiPV.GetValueOrDefault(1) > 1;
            int sliceMs = analysis ? AnalysisSearchSliceMs : MoveSearchSliceMs;
            if (parameters.Movetime.HasValue)
                limits.MoveTime = Math.Max(1, Math.Min(parameters.Movetime.Value, sliceMs));
            else if (analysis || parameters.Infinite)
                limits.MoveTime = sliceMs;

            if (parameters.SearchMoves != null)
            {
                foreach (Move move in parameters.SearchMoves) limits.SearchMoves.Add(ToEngineMove(move));
            }
            return limits;
        }

        // ---- 主线程推进 ----

        /// <summary>收束被新请求取代、从未启动的请求。</summary>
        private void CompleteSuperseded()
        {
            while (_superseded.Count > 0)
            {
                SearchRun run = _superseded.Dequeue();
                FinishRun(run, new PikafishError("Search aborted.", EngineErrorCode.SearchAborted));
                // FinishRun 可能内联触发上层新请求，继续检查队列直到清空。
            }
        }

        /// <summary>草稿阶段读取并派发活动搜索的 info；结束时收束结果。</summary>
        private void DrainSearch()
        {
            SearchRun? run = _activeRun;
            if (run == null) return;

            bool finished = false;
            Exception? error = null;
            bool aborted = false;
            EngineBestmoveInfo bestmove = default;
            while (true)
            {
                AnalysisInfo? info = null;
                lock (run.Gate)
                {
                    if (run.PendingInfos.Count > 0)
                    {
                        info = run.PendingInfos.Dequeue();
                    }
                    else if (run.Finished)
                    {
                        finished = true;
                        error = run.Error;
                        aborted = run.Aborted || run.CancelRequested;
                        bestmove = run.Bestmove;
                    }
                }
                if (info != null)
                {
                    run.Infos.Add(info);
                    run.LastInfo = info;
                    run.Updates.Writer.TryWrite(info);
                    _options.OnInfo?.Invoke(info);
                    continue;
                }
                break;
            }
            if (!finished) return;

            if (error != null)
            {
                PikafishError searchError = new PikafishError("C# 引擎搜索失败：" + error.Message, EngineErrorCode.EngineCrashed);
                FinishRun(run, searchError);
                Error?.Invoke(searchError);
                return;
            }
            if (aborted)
            {
                FinishRun(run, new PikafishError("Search aborted.", EngineErrorCode.SearchAborted));
                return;
            }

            Move? best = bestmove.Bestmove.IsOk() ? ToClientMove(bestmove.Bestmove) : null;
            Move? ponder = bestmove.Ponder.HasValue && bestmove.Ponder.Value.IsOk()
                ? ToClientMove(bestmove.Ponder.Value)
                : null;
            SearchResult result = new SearchResult
            {
                Bestmove = best,
                Ponder = ponder,
                Info = run.Infos,
                LastInfo = run.LastInfo,
                ElapsedMs = Math.Max(0, Environment.TickCount64 - run.StartedAt),
            };
            FinishRun(run, null, result);
        }

        /// <summary>没有活动搜索时启动最新等待中的请求。</summary>
        private void StartPendingIfIdle()
        {
            while (!_disposed && _activeRun == null)
            {
                SearchRun? next = _pendingRun;
                if (next == null) return;
                _pendingRun = null;

                bool aborted;
                lock (next.Gate)
                {
                    aborted = next.Aborted || next.CancelRequested;
                }
                if (aborted)
                {
                    FinishRun(next, new PikafishError("Search aborted.", EngineErrorCode.SearchAborted));
                    continue;
                }
                StartRun(next);
                return;
            }
        }

        /// <summary>在主线程配置局面与选项，然后把同步搜索交给后台线程执行。</summary>
        private void StartRun(SearchRun run)
        {
            EngineSession? engine = _engine;
            if (engine == null)
            {
                FinishRun(run, new PikafishError("Engine is not initialized.", EngineErrorCode.EngineInitFailed));
                return;
            }

            try
            {
                engine.Options.SetOption("MultiPV", run.MultiPv.ToString(CultureInfo.InvariantCulture));
                string? positionError = engine.SetPosition(run.Fen, run.Moves);
                if (positionError != null)
                {
                    FinishRun(run, new PikafishError("Invalid position: " + positionError, EngineErrorCode.InvalidFen));
                    return;
                }
            }
            catch (Exception ex)
            {
                FinishRun(run, new PikafishError("Position setup failed: " + ex.Message, EngineErrorCode.InvalidFen));
                return;
            }

            _activeRun = run;
            EngineLimits limits = run.Limits;
            _ = Task.Run(() =>
            {
                try
                {
                    bool canceled;
                    lock (run.Gate)
                    {
                        canceled = run.CancelRequested || run.Finished;
                    }
                    if (canceled)
                    {
                        lock (run.Gate)
                        {
                            if (!run.Finished) run.Finished = true;
                        }
                        return;
                    }
                    engine.Go(limits);
                }
                catch (Exception ex)
                {
                    lock (run.Gate)
                    {
                        if (!run.Finished)
                        {
                            run.Error = ex;
                            run.Finished = true;
                        }
                    }
                }
            });
        }

        /// <summary>在主线程收束一次搜索：清空活动引用、完成更新流与结果任务。</summary>
        private void FinishRun(SearchRun run, PikafishError? error, SearchResult? result = null)
        {
            if (run.Finished && run.Result.Task.IsCompleted) return;
            if (ReferenceEquals(_activeRun, run)) _activeRun = null;
            run.Registration.Dispose();

            if (error != null)
            {
                run.Updates.Writer.TryComplete(error);
                run.Result.TrySetException(error);
            }
            else if (result != null)
            {
                run.Updates.Writer.TryComplete();
                run.Result.TrySetResult(result);
            }
        }

        // ---- 引擎回调（在搜索线程触发，只做入队/标记） ----

        private void HandleStart()
        {
            SearchRun? run = _activeRun;
            if (run != null && run.CancelRequested)
            {
                try { _engine?.Stop(); } catch { }
            }
        }

        private void HandleUpdateFull(EngineInfoFull info)
        {
            EnqueueInfo(ConvertInfo(info));
        }

        private void HandleUpdateNoMoves(EngineInfoShort info)
        {
            EnqueueInfo(new AnalysisInfo
            {
                Depth = info.Depth,
                Score = new ScoreInfo
                {
                    Type = info.Score.IsMate ? ScoreType.Mate : ScoreType.Cp,
                    Value = info.Score.Value,
                },
                Raw = $"info depth {info.Depth} score {EngineScoreUtil.FormatScore(info.Score)}",
            });
        }

        private void HandleIter(EngineInfoIteration iter)
        {
            EnqueueInfo(new AnalysisInfo
            {
                Depth = iter.Depth,
                Currmove = iter.Currmove.IsOk() ? ToClientMove(iter.Currmove) : null,
                Currmovenumber = iter.CurrmoveNumber,
                Raw = EngineUciFormatter.FormatIter(iter),
            });
        }

        private void HandleBestmove(EngineBestmoveInfo bestmove)
        {
            SearchRun? run = _activeRun;
            if (run == null) return;
            lock (run.Gate)
            {
                if (run.Finished) return;
                run.Bestmove = bestmove;
                run.Finished = true;
            }
        }

        private void EnqueueInfo(AnalysisInfo info)
        {
            SearchRun? run = _activeRun;
            if (run == null) return;
            lock (run.Gate)
            {
                if (run.Finished) return;
                run.PendingInfos.Enqueue(info);
            }
        }

        // ---- 数据转换 ----

        private static AnalysisInfo ConvertInfo(EngineInfoFull info)
        {
            AnalysisInfo result = new AnalysisInfo
            {
                Depth = info.Depth,
                Seldepth = info.SelDepth,
                Multipv = info.MultiPv,
                Score = new ScoreInfo
                {
                    Type = info.Score.IsMate ? ScoreType.Mate : ScoreType.Cp,
                    Value = info.Score.Value,
                    Bound = info.Bound == "lowerbound" ? ScoreBound.Lower
                        : info.Bound == "upperbound" ? ScoreBound.Upper
                        : (ScoreBound?)null,
                },
                Nodes = (int)Math.Min(int.MaxValue, info.Nodes),
                Nps = (int)Math.Min(int.MaxValue, info.Nps),
                Hashfull = info.HashFull,
                Tbhits = (int)Math.Min(int.MaxValue, info.TbHits),
                Time = (int)Math.Min(int.MaxValue, info.TimeMs),
                Pv = ParsePv(info.Pv),
                Raw = EngineUciFormatter.FormatInfo(info),
            };
            if (!string.IsNullOrWhiteSpace(info.Wdl))
            {
                result.Wdl = ParseWdl(info.Wdl);
            }
            return result;
        }

        private static List<Move> ParsePv(string pv)
        {
            List<Move> moves = new List<Move>();
            if (string.IsNullOrWhiteSpace(pv)) return moves;
            foreach (string token in pv.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                Move? move = RulesTypes.ParseUcci(token);
                if (move.HasValue) moves.Add(move.Value);
            }
            return moves;
        }

        private static int[]? ParseWdl(string wdl)
        {
            string[] parts = wdl.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3) return null;
            int[] values = new int[3];
            for (int i = 0; i < 3; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                    return null;
            }
            return values;
        }

        private static Move ToClientMove(EngineMove move)
        {
            EngineCore.Square from = move.FromSquare();
            EngineCore.Square to = move.ToSquare();
            return new Move(
                new Square((int)EngineCore.SquareOps.FileOf(from), (int)EngineCore.SquareOps.RankOf(from)),
                new Square((int)EngineCore.SquareOps.FileOf(to), (int)EngineCore.SquareOps.RankOf(to)));
        }

        private static EngineMove ToEngineMove(Move move)
        {
            EngineCore.Square from = (EngineCore.Square)(move.From.Rank * 9 + move.From.File);
            EngineCore.Square to = (EngineCore.Square)(move.To.Rank * 9 + move.To.File);
            return new EngineMove(from, to);
        }
    }
}
