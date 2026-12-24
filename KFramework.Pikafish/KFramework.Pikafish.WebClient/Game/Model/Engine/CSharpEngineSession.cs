using KFramework.MonoGame;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// C# NNUE 引擎会话：通过 <see cref="JSBind_Worker"/> 把搜索交给运行在独立 Web Worker 中的
    /// .NET WASM 运行时（Worker 复用本应用的 _framework 与本地程序集，经 CSharpEngineWorkerHost
    /// 直接调用 KFramework.Pikafish.Engine），
    /// 主线程只负责装载进度、搜索编排与结果派发，不再被 NNUE 推理/搜索阻塞。
    /// 流程：Worker 下载 NNUE → Worker 内 SHA-256 校验并解压加载 → AnalyzeAsync 发送 Go →
    /// Worker 推送 info 事件（经 JSBind_Worker.Message）→ Pump 排空到更新流与结果任务。
    ///
    /// 单线程 Worker 的约束：一次 Go 在 Worker 里同步执行，无法从外部打断；
    /// 因此单次搜索限时切块（走子/提示截到 <see cref="MoveSearchSliceMs"/>，后台分析切成
    /// <see cref="AnalysisSearchSliceMs"/> 由上层循环重发），保证悔棋/新局等操作最多等一个切片。
    /// </summary>
    public sealed class CSharpEngineSession : IEngineSession
    {
        /// <summary>C# Worker 入口脚本（相对 jsengine/ 解析到页面 wwwroot/custom_js/）。</summary>
        private const string WorkerScriptUrl = "./csharp_worker_host.js";

        // 单次 Go 的时长切块：Worker 内的搜索是同步阻塞调用，不能外部中止；
        // 限时后 Go 自然返回，UI 操作（悔棋/新局/切换请求）最多等待一个切片。
        private const int MoveSearchSliceMs = 1500;
        private const int AnalysisSearchSliceMs = 500;

        /// <summary>一次搜索的运行时状态（主线程编排；所有字段访问走 <see cref="Gate"/>）。</summary>
        private sealed class SearchRun
        {
            /// <summary>info 更新流：主线程写入，允许同步续体以保证消费方仍在主线程执行。</summary>
            public readonly Channel<AnalysisInfo> Updates = Channel.CreateUnbounded<AnalysisInfo>(
                new UnboundedChannelOptions { SingleReader = true, AllowSynchronousContinuations = true });
            /// <summary>搜索结束后按时间顺序汇总的 info 列表。</summary>
            public readonly List<AnalysisInfo> Infos = new List<AnalysisInfo>();
            /// <summary>Worker 推送、主线程泵送时读取的待派发 info 队列。</summary>
            public readonly Queue<AnalysisInfo> PendingInfos = new Queue<AnalysisInfo>();
            /// <summary>跨回调共享状态的同步对象。</summary>
            public readonly object Gate = new object();
            /// <summary>最终搜索结果任务。</summary>
            public readonly TaskCompletionSource<SearchResult> Result = new TaskCompletionSource<SearchResult>();
            /// <summary>本次搜索的递增编号（与 Worker info 事件里的 runId 对应，用于丢弃旧请求的迟到消息）。</summary>
            public long RunId;
            /// <summary>请求参数：起始局面 FEN。</summary>
            public string Fen = string.Empty;
            /// <summary>请求参数：起始局面后的着法序列（UCCI 字符串，可为 null）。</summary>
            public List<string>? Moves;
            /// <summary>请求参数：主变路数。</summary>
            public int MultiPv = 1;
            /// <summary>请求参数：发给 Worker 的 Go JSON。</summary>
            public string PayloadJson = string.Empty;
            /// <summary>最近一条 info。</summary>
            public AnalysisInfo? LastInfo;
            /// <summary>Worker 返回的最佳着法（客户端坐标）。</summary>
            public Move? Bestmove;
            /// <summary>Worker 返回的 ponder 着法（客户端坐标）。</summary>
            public Move? Ponder;
            /// <summary>Worker 汇报的搜索耗时（毫秒）。</summary>
            public long WorkerElapsedMs;
            /// <summary>搜索过程抛出的异常（若有）。</summary>
            public Exception? Error;
            /// <summary>搜索已结束（正常或异常）。</summary>
            public bool Finished;
            /// <summary>搜索被主动取消（Stop / 取消令牌 / 被新请求取代）。</summary>
            public bool Aborted;
            /// <summary>已请求停止（在途 Go 返回后按中止收束）。</summary>
            public bool CancelRequested;
            /// <summary>搜索开始时间戳（毫秒）。</summary>
            public long StartedAt;
            /// <summary>取消令牌注册句柄。</summary>
            public CancellationTokenRegistration Registration;
        }

        /// <summary>发给 Worker Go 方法的搜索限制。</summary>
        private sealed class WireLimits
        {
            public int Depth;
            public int Movetime;
            public long Nodes;
            public bool Infinite;
            public List<string>? SearchMoves;
        }

        private readonly EngineOptions _options;
        private readonly string _netUrl;
        /// <summary>尚未启动就被新请求取代、待主线程收束为“已中止”的请求。</summary>
        private readonly Queue<SearchRun> _superseded = new Queue<SearchRun>();

        private ReadyInfo? _readyInfo;
        private bool _initFailed;
        private bool _disposed;
        /// <summary>本会话对应的 Worker 句柄（由 JSBind_Worker.Create 分配）。</summary>
        private int _workerId;
        private long _runSeq;
        /// <summary>Worker 最新下载进度（事件回调写入，Pump 读取派发）。</summary>
        private NetProgress? _latestProgress;
        /// <summary>正在后台搜索的请求；主线程读写，事件回调只读。</summary>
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
        /// 创建 C# 引擎会话：订阅 Worker 事件并启动 Worker，随即在 Worker 内下载/加载 NNUE；
        /// 加载进度与就绪状态由每帧 <see cref="Pump"/> 推进。
        /// </summary>
        public static CSharpEngineSession Create(EngineOptions options)
        {
            string netUrl = options.NetUrl ?? string.Empty;
            if (string.IsNullOrEmpty(netUrl))
                throw new PikafishError("Provide netUrl.", EngineErrorCode.NetSourceInvalid);

            CSharpEngineSession session = new CSharpEngineSession(options, netUrl);
            JSBind_Worker.Message += session.HandleWorkerMessage;
            try
            {
                session._workerId = JSBind_Worker.Create(WorkerScriptUrl);
            }
            catch
            {
                JSBind_Worker.Message -= session.HandleWorkerMessage;
                throw;
            }
            session.StartFetch();
            return session;
        }

        public void Pump()
        {
            if (_disposed) return;
            DrainProgress();
            if (_readyInfo == null) return;
            CompleteSuperseded();
            DrainSearch();
            StartPendingIfIdle();
        }

        // ---- 加载阶段（Worker 内下载 + 加载权重） ----

        private void DrainProgress()
        {
            NetProgress? progress = _latestProgress;
            if (progress == null) return;
            _latestProgress = null;
            _options.OnNetProgress?.Invoke(progress);
        }

        /// <summary>让 Worker 侧启动异步下载 NNUE 权重；校验应答走 fetchNet 事件，下载完成后由 fetchDone 事件触发 <see cref="HandleFetchDone"/>。</summary>
        private void StartFetch()
        {
            try
            {
                string payload = "{\"netUrl\":" + JsonString(ResolveNetUrl()) + "}";
                JSBind_Worker.CallAsync(_workerId, CSharpEngineWorkerEvents.FetchNet, payload);
            }
            catch (Exception ex)
            {
                if (_disposed) return;
                FailInit("下载 NNUE 权重失败：" + ex.Message, EngineErrorCode.NetLoadFailed);
            }
        }

        /// <summary>fetchNet 调用应答：只关心启动失败（参数无效/重复下载）；成功则继续等待 fetchDone 事件。</summary>
        private void HandleFetchNetResult(string payload)
        {
            if (_disposed || _initFailed) return;
            try
            {
                bool ok;
                string code = string.Empty;
                string message = string.Empty;
                using (JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload))
                {
                    JsonElement root = doc.RootElement;
                    ok = !root.TryGetProperty("ok", out JsonElement okEl) || okEl.ValueKind != JsonValueKind.False;
                    if (root.TryGetProperty("code", out JsonElement ce) && ce.ValueKind == JsonValueKind.String) code = ce.GetString() ?? string.Empty;
                    if (root.TryGetProperty("message", out JsonElement me) && me.ValueKind == JsonValueKind.String) message = me.GetString() ?? string.Empty;
                }
                if (!ok)
                {
                    FailInit(message.Length > 0 ? message : "下载 NNUE 权重失败。", MapErrorCode(code, EngineErrorCode.NetLoadFailed));
                }
            }
            catch (JsonException ex)
            {
                FailInit("解析下载应答失败：" + ex.Message, EngineErrorCode.NetLoadFailed);
            }
        }

        /// <summary>把引擎传入的相对/绝对 netUrl 解析成绝对 HTTP(S) URL（Worker 内 HttpClient 需要绝对地址）。</summary>
        private string ResolveNetUrl()
        {
            if (Uri.TryCreate(_netUrl, UriKind.Absolute, out Uri? absolute)
                && (absolute.Scheme == Uri.UriSchemeHttp || absolute.Scheme == Uri.UriSchemeHttps))
                return absolute.AbsoluteUri;
            string baseUri = HTML_Window.GetBaseUri();
            if (Uri.TryCreate(baseUri, UriKind.Absolute, out Uri? baseAbsolute))
                return new Uri(baseAbsolute, _netUrl).AbsoluteUri;
            return _netUrl;
        }

        /// <summary>Worker 下载完成事件：成功则记录最终进度并启动 Init；失败则上报加载错误。</summary>
        private void HandleFetchDone(string payload)
        {
            if (_disposed || _initFailed) return;
            try
            {
                bool ok;
                long loaded = 0, total = 0;
                string code = string.Empty;
                string message = string.Empty;
                using (JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload))
                {
                    JsonElement root = doc.RootElement;
                    ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
                    if (root.TryGetProperty("loaded", out JsonElement le) && le.TryGetInt64(out long lv)) loaded = lv;
                    if (root.TryGetProperty("total", out JsonElement te) && te.TryGetInt64(out long tv)) total = tv;
                    if (root.TryGetProperty("code", out JsonElement ce) && ce.ValueKind == JsonValueKind.String) code = ce.GetString() ?? string.Empty;
                    if (root.TryGetProperty("message", out JsonElement me) && me.ValueKind == JsonValueKind.String) message = me.GetString() ?? string.Empty;
                }
                if (!ok)
                {
                    FailInit(message.Length > 0 ? message : "下载 NNUE 权重失败。", MapErrorCode(code, EngineErrorCode.NetLoadFailed));
                    return;
                }
                if (total <= 0) total = loaded;
                _latestProgress = new NetProgress { Loaded = loaded, Total = total, Cached = false };
                StartInit();
            }
            catch (JsonException ex)
            {
                FailInit("解析下载结果失败：" + ex.Message, EngineErrorCode.NetLoadFailed);
            }
        }

        /// <summary>让 Worker 校验哈希、解压并加载 NNUE 权重，创建 C# 引擎；结果由 Init 应答事件返回。</summary>
        private void StartInit()
        {
            try
            {
                int hashMb = _options.HashMB.HasValue && _options.HashMB.Value > 0
                    ? Math.Clamp(_options.HashMB.Value, 1, 512)
                    : 32;
                string payload = "{\"netUrl\":" + JsonString(_netUrl)
                    + ",\"netSha256\":" + JsonString(_options.NetSha256 ?? string.Empty)
                    + ",\"verifyNet\":" + (_options.VerifyNet ? "true" : "false")
                    + ",\"hashMb\":" + hashMb.ToString(CultureInfo.InvariantCulture) + "}";
                JSBind_Worker.CallAsync(_workerId, CSharpEngineWorkerEvents.Init, payload);
            }
            catch (Exception ex)
            {
                if (_disposed) return;
                FailInit("初始化 C# 引擎失败：" + ex.Message, EngineErrorCode.EngineInitFailed);
            }
        }

        /// <summary>Init 调用应答：解析 netBytes/hashMb，成功标记就绪，失败上报初始化错误。</summary>
        private void HandleInitResult(string payload)
        {
            if (_disposed || _initFailed) return;
            try
            {
                bool ok;
                string code = string.Empty;
                string message = string.Empty;
                long netBytes = 0;
                int usedHash = 32;
                using (JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload))
                {
                    JsonElement root = doc.RootElement;
                    ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
                    if (root.TryGetProperty("code", out JsonElement ce) && ce.ValueKind == JsonValueKind.String) code = ce.GetString() ?? string.Empty;
                    if (root.TryGetProperty("message", out JsonElement me) && me.ValueKind == JsonValueKind.String) message = me.GetString() ?? string.Empty;
                    if (root.TryGetProperty("netBytes", out JsonElement ne) && ne.TryGetInt64(out long nb)) netBytes = nb;
                    if (root.TryGetProperty("hashMb", out JsonElement he) && he.TryGetInt32(out int hm)) usedHash = hm;
                }
                if (!ok)
                {
                    FailInit(message.Length > 0 ? message : "初始化 C# 引擎失败。", MapErrorCode(code, EngineErrorCode.EngineInitFailed));
                    return;
                }
                _readyInfo = new ReadyInfo
                {
                    Build = BuildName.SingleNoSimd,
                    Threads = 1,
                    HashMB = usedHash,
                    NetBytes = netBytes,
                    NetCached = false,
                };
            }
            catch (Exception ex)
            {
                FailInit("初始化 C# 引擎失败：" + ex.Message, EngineErrorCode.EngineInitFailed);
            }
        }

        /// <summary>初始化失败：标记并通知上层（加载阶段一律视为不可用）。</summary>
        private void FailInit(string message, EngineErrorCode code)
        {
            if (_initFailed) return;
            _initFailed = true;
            _latestProgress = null;
            Error?.Invoke(new PikafishError(message, code));
        }

        private static EngineErrorCode MapErrorCode(string code, EngineErrorCode fallback) => code switch
        {
            "NetLoadFailed" => EngineErrorCode.NetLoadFailed,
            "NetHashMismatch" => EngineErrorCode.NetHashMismatch,
            "InvalidFen" => EngineErrorCode.InvalidFen,
            "EngineCrashed" => EngineErrorCode.EngineCrashed,
            "EngineInitFailed" => EngineErrorCode.EngineInitFailed,
            _ => fallback,
        };

        // ---- 搜索请求（全部在主线程调用） ----

        public Task<SearchHandle> AnalyzeAsync(GoParams parameters)
        {
            AssertAlive();
            if (!IsInitialized)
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

            // 新请求取代旧请求：标记中止活动搜索（在途 Go 返回后收束），尚未启动的旧请求延后收束为“已中止”。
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

            long runId = ++_runSeq;
            List<string>? moves = parameters.Moves != null && parameters.Moves.Count > 0 ? ToUcciStrings(parameters.Moves) : null;
            int multiPv = Math.Clamp(parameters.MultiPV ?? 1, 1, 128);
            WireLimits limits = BuildLimits(parameters);

            SearchRun run = new SearchRun
            {
                RunId = runId,
                StartedAt = Environment.TickCount64,
                Fen = parameters.Fen,
                Moves = moves,
                MultiPv = multiPv,
                PayloadJson = BuildGoPayload(runId, parameters.Fen, moves, multiPv, limits),
            };
            if (parameters.CancellationToken.CanBeCanceled)
            {
                try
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
                catch (ObjectDisposedException)
                {
                    // 令牌源已被释放（调用方取消即释放）：按已中止处理，不再启动搜索。
                    throw new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);
                }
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
            // Worker 内的 Go 无法外部打断：只做中止标记，等这次 Go 切片返回后按 SearchAborted 收束。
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
            JSBind_Worker.Message -= HandleWorkerMessage;

            PikafishError disposedError = new PikafishError("Engine disposed.", EngineErrorCode.Disposed);
            SearchRun? active = _activeRun;
            if (active != null)
            {
                lock (active.Gate)
                {
                    active.CancelRequested = true;
                    active.Aborted = true;
                }
                FinishRun(active, disposedError);
            }
            _activeRun = null;

            while (_superseded.Count > 0)
                FinishRun(_superseded.Dequeue(), disposedError);
            if (_pendingRun != null)
            {
                FinishRun(_pendingRun, disposedError);
                _pendingRun = null;
            }
            // 销毁本会话的 Worker（连同其中装载的 .NET 运行时与 NNUE 权重一并释放）。
            try { JSBind_Worker.Destroy(_workerId); } catch { }
        }

        private void AssertAlive()
        {
            if (_disposed) throw new PikafishError("Engine has been disposed.", EngineErrorCode.Disposed);
        }

        /// <summary>标记中止正在搜索的请求（不等待其结束，由后续 Pump 收束）。</summary>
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
        }

        private static List<string> ToUcciStrings(List<Move> moves)
        {
            List<string> result = new List<string>(moves.Count);
            foreach (Move move in moves) result.Add(RulesTypes.MoveToUcci(move));
            return result;
        }

        /// <summary>
        /// 把 GoParams 换算成发给 Worker 的限制：显式 Movetime 原样保留（再限一个切片上限），
        /// 后台分析（MultiPV &gt; 1）与 infinite 无显式时长时切一块，保证单次 Go 有界。
        /// </summary>
        private static WireLimits BuildLimits(GoParams parameters)
        {
            WireLimits limits = new WireLimits();
            if (parameters.Depth.HasValue) limits.Depth = Math.Max(1, parameters.Depth.Value);
            if (parameters.Nodes.HasValue) limits.Nodes = Math.Max(0, parameters.Nodes.Value);
            limits.Infinite = parameters.Infinite;

            bool analysis = parameters.MultiPV.GetValueOrDefault(1) > 1;
            if (parameters.Movetime.HasValue)
                limits.Movetime = Math.Max(1, Math.Min(parameters.Movetime.Value, MoveSearchSliceMs));
            else if (analysis || parameters.Infinite)
                limits.Movetime = AnalysisSearchSliceMs;

            if (parameters.SearchMoves != null)
            {
                limits.SearchMoves = new List<string>(parameters.SearchMoves.Count);
                foreach (Move move in parameters.SearchMoves) limits.SearchMoves.Add(RulesTypes.MoveToUcci(move));
            }
            return limits;
        }

        private static string BuildGoPayload(long runId, string fen, List<string>? moves, int multiPv, WireLimits limits)
        {
            StringBuilder sb = new StringBuilder(256);
            sb.Append("{\"runId\":").Append(runId.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"fen\":").Append(JsonString(fen));
            sb.Append(",\"moves\":");
            AppendStringList(sb, moves);
            sb.Append(",\"depth\":").Append(limits.Depth.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"movetime\":").Append(limits.Movetime.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"nodes\":").Append(limits.Nodes.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"infinite\":").Append(limits.Infinite ? "true" : "false");
            sb.Append(",\"multipv\":").Append(multiPv.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"searchMoves\":");
            AppendStringList(sb, limits.SearchMoves);
            sb.Append('}');
            return sb.ToString();
        }

        private static void AppendStringList(StringBuilder sb, List<string>? list)
        {
            if (list == null)
            {
                sb.Append("null");
                return;
            }
            sb.Append('[');
            for (int i = 0; i < list.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(JsonString(list[i]));
            }
            sb.Append(']');
        }

        private static string JsonString(string value)
        {
            // JsonEncodedText.Encode 只做转义、不反射，WASM/裁剪下可用。
            return "\"" + JsonEncodedText.Encode(value).ToString() + "\"";
        }

        // ---- Worker 事件（JS 回调进入；只入队/记录，不驱动搜索流程） ----

        private void HandleWorkerMessage(int workerId, string name, string payload)
        {
            if (_disposed || workerId != _workerId) return;
            switch (name)
            {
                case CSharpEngineWorkerEvents.FetchNet:
                    HandleFetchNetResult(payload);
                    break;
                case CSharpEngineWorkerEvents.FetchDone:
                    HandleFetchDone(payload);
                    break;
                case CSharpEngineWorkerEvents.NetProgress:
                    HandleNetProgress(payload);
                    break;
                case CSharpEngineWorkerEvents.Init:
                    HandleInitResult(payload);
                    break;
                case CSharpEngineWorkerEvents.Go:
                    HandleGoResult(payload);
                    break;
                case CSharpEngineWorkerEvents.Info:
                    HandleInfo(payload);
                    break;
                case CSharpEngineWorkerEvents.WorkerError:
                    HandleWorkerError(payload);
                    break;
            }
        }

        /// <summary>Worker 运行时/桥接错误：初始化前按加载失败上报，就绪后按搜索失败收束当前搜索。</summary>
        private void HandleWorkerError(string payload)
        {
            if (_disposed) return;
            string message = "Worker 出错。";
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload))
                {
                    if (doc.RootElement.TryGetProperty("message", out JsonElement me) && me.ValueKind == JsonValueKind.String)
                    {
                        string text = me.GetString() ?? string.Empty;
                        if (text.Length > 0) message = text;
                    }
                }
            }
            catch (JsonException)
            {
            }
            if (_readyInfo == null)
            {
                FailInit(message, EngineErrorCode.EngineInitFailed);
                return;
            }
            SearchRun? run = _activeRun;
            if (run == null) return;
            lock (run.Gate)
            {
                if (!run.Finished)
                {
                    run.Error = new PikafishError(message, EngineErrorCode.EngineCrashed);
                    run.Finished = true;
                }
            }
        }

        private void HandleNetProgress(string payload)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload);
                JsonElement root = doc.RootElement;
                long loaded = root.TryGetProperty("loaded", out JsonElement le) && le.TryGetInt64(out long lv) ? lv : 0;
                long total = root.TryGetProperty("total", out JsonElement te) && te.TryGetInt64(out long tv) ? tv : 0;
                _latestProgress = new NetProgress { Loaded = loaded, Total = total, Cached = false };
            }
            catch (JsonException)
            {
            }
        }

        private void HandleInfo(string payload)
        {
            try
            {
                long runId;
                AnalysisInfo info;
                using (JsonDocument doc = JsonDocument.Parse(payload))
                {
                    JsonElement root = doc.RootElement;
                    runId = root.TryGetProperty("runId", out JsonElement re) && re.TryGetInt64(out long rv) ? rv : -1;
                    info = ParseAnalysisInfo(root);
                }
                SearchRun? run = _activeRun;
                if (run == null || run.RunId != runId) return;
                EnqueueInfo(run, info);
            }
            catch (JsonException)
            {
            }
        }

        private static AnalysisInfo ParseAnalysisInfo(JsonElement root)
        {
            AnalysisInfo info = new AnalysisInfo();
            if (root.TryGetProperty("depth", out JsonElement el) && el.TryGetInt32(out int depth)) info.Depth = depth;
            if (root.TryGetProperty("seldepth", out el) && el.TryGetInt32(out int seldepth)) info.Seldepth = seldepth;
            if (root.TryGetProperty("multipv", out el) && el.TryGetInt32(out int multipv)) info.Multipv = multipv;
            if (root.TryGetProperty("scoreType", out el) && el.TryGetInt32(out int scoreType)
                && root.TryGetProperty("scoreValue", out JsonElement valueEl) && valueEl.TryGetInt32(out int scoreValue))
            {
                ScoreInfo score = new ScoreInfo
                {
                    Type = scoreType == (int)ScoreType.Mate ? ScoreType.Mate : ScoreType.Cp,
                    Value = scoreValue,
                };
                if (root.TryGetProperty("bound", out el) && el.TryGetInt32(out int bound))
                {
                    score.Bound = bound == (int)ScoreBound.Lower ? ScoreBound.Lower
                        : bound == (int)ScoreBound.Upper ? ScoreBound.Upper
                        : (ScoreBound?)null;
                }
                info.Score = score;
            }
            if (root.TryGetProperty("nodes", out el) && el.TryGetInt32(out int nodes)) info.Nodes = nodes;
            if (root.TryGetProperty("nps", out el) && el.TryGetInt32(out int nps)) info.Nps = nps;
            if (root.TryGetProperty("hashfull", out el) && el.TryGetInt32(out int hashfull)) info.Hashfull = hashfull;
            if (root.TryGetProperty("tbhits", out el) && el.TryGetInt32(out int tbhits)) info.Tbhits = tbhits;
            if (root.TryGetProperty("time", out el) && el.TryGetInt32(out int time)) info.Time = time;
            if (root.TryGetProperty("wdl", out el) && el.ValueKind == JsonValueKind.String)
            {
                string wdl = el.GetString() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(wdl)) info.Wdl = ParseWdl(wdl);
            }
            if (root.TryGetProperty("pv", out el) && el.ValueKind == JsonValueKind.String)
                info.Pv = ParsePv(el.GetString() ?? string.Empty);
            if (root.TryGetProperty("currmove", out el) && el.ValueKind == JsonValueKind.String)
                info.Currmove = RulesTypes.ParseUcci(el.GetString() ?? string.Empty);
            if (root.TryGetProperty("currmovenumber", out el) && el.TryGetInt32(out int currmovenumber))
                info.Currmovenumber = currmovenumber;
            info.Raw = root.TryGetProperty("raw", out el) && el.ValueKind == JsonValueKind.String
                ? el.GetString() ?? string.Empty
                : string.Empty;
            return info;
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

        /// <summary>读取并派发活动搜索的 info；结束时收束结果。</summary>
        private void DrainSearch()
        {
            SearchRun? run = _activeRun;
            if (run == null) return;

            bool finished = false;
            Exception? error = null;
            bool aborted = false;
            Move? bestmove = null;
            long elapsedMs = 0;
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
                        elapsedMs = run.WorkerElapsedMs;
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
                PikafishError searchError = error as PikafishError
                    ?? new PikafishError("C# 引擎搜索失败：" + error.Message, EngineErrorCode.EngineCrashed);
                FinishRun(run, searchError);
                Error?.Invoke(searchError);
                return;
            }
            if (aborted)
            {
                FinishRun(run, new PikafishError("Search aborted.", EngineErrorCode.SearchAborted));
                return;
            }

            // Worker 已产出客户端坐标的 bestmove / ponder（UCCI 文本 → RulesTypes.ParseUcci）。
            SearchResult result = new SearchResult
            {
                Bestmove = bestmove,
                Ponder = run.Ponder,
                Info = run.Infos,
                LastInfo = run.LastInfo,
                ElapsedMs = elapsedMs > 0 ? elapsedMs : Math.Max(0, Environment.TickCount64 - run.StartedAt),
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

        /// <summary>把搜索发给 Worker（Go 同步阻塞 Worker 线程，结果由 Go 应答事件写入后由 Pump 收束）。</summary>
        private void StartRun(SearchRun run)
        {
            _activeRun = run;
            try
            {
                JSBind_Worker.CallAsync(_workerId, CSharpEngineWorkerEvents.Go, run.PayloadJson);
            }
            catch (Exception ex)
            {
                if (_disposed) return;
                lock (run.Gate)
                {
                    if (!run.Finished)
                    {
                        run.Error = ex;
                        run.Finished = true;
                    }
                }
            }
        }

        /// <summary>Go 调用应答（一次搜索切片的最终结果）：写入当前活动搜索的 bestmove/ponder/耗时或错误。</summary>
        private void HandleGoResult(string payload)
        {
            if (_disposed) return;
            SearchRun? run = _activeRun;
            if (run == null) return;
            ParseGoResult(payload, out bool ok, out Move? bestmove, out Move? ponder, out long elapsedMs,
                out string code, out string message);
            lock (run.Gate)
            {
                if (run.Finished) return;
                if (!ok)
                {
                    run.Error = new PikafishError(message.Length > 0 ? message : "搜索失败。",
                        MapErrorCode(code, EngineErrorCode.EngineCrashed));
                }
                else
                {
                    run.Bestmove = bestmove;
                    run.Ponder = ponder;
                    run.WorkerElapsedMs = elapsedMs;
                }
                run.Finished = true;
            }
        }

        private static void ParseGoResult(string result, out bool ok, out Move? bestmove, out Move? ponder,
            out long elapsedMs, out string code, out string message)
        {
            ok = false;
            bestmove = null;
            ponder = null;
            elapsedMs = 0;
            code = string.Empty;
            message = string.Empty;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(result) ? "{}" : result);
                JsonElement root = doc.RootElement;
                ok = root.TryGetProperty("ok", out JsonElement okEl) && okEl.ValueKind == JsonValueKind.True;
                if (root.TryGetProperty("code", out JsonElement ce) && ce.ValueKind == JsonValueKind.String) code = ce.GetString() ?? string.Empty;
                if (root.TryGetProperty("message", out JsonElement me) && me.ValueKind == JsonValueKind.String) message = me.GetString() ?? string.Empty;
                if (root.TryGetProperty("elapsedMs", out JsonElement ee) && ee.TryGetInt64(out long ev)) elapsedMs = ev;
                if (root.TryGetProperty("bestmove", out JsonElement be) && be.ValueKind == JsonValueKind.String)
                    bestmove = RulesTypes.ParseUcci(be.GetString() ?? string.Empty);
                if (root.TryGetProperty("ponder", out JsonElement pe) && pe.ValueKind == JsonValueKind.String)
                    ponder = RulesTypes.ParseUcci(pe.GetString() ?? string.Empty);
            }
            catch (JsonException ex)
            {
                ok = false;
                message = "解析 Worker 结果失败：" + ex.Message;
            }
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

        /// <summary>Worker 推送单条 info 时入队（若该请求已中止/结束则丢弃）。</summary>
        private void EnqueueInfo(SearchRun run, AnalysisInfo info)
        {
            lock (run.Gate)
            {
                if (run.Finished || run.Aborted || run.CancelRequested) return;
                run.PendingInfos.Enqueue(info);
            }
        }
    }
}
