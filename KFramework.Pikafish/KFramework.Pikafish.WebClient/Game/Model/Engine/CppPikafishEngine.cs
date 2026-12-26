using KFramework.MonoGame;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Text.Json;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// pikafish-js 引擎会话状态机的 C# 移植（对应 packages/engine/src/engine.ts）。
    /// 底层复用 pikafish-js 的 Emscripten WASM Worker，通过 EngineBridge 一推一拉通信；
    /// 搜索请求通过 _gate 互斥串行（停旧搜索 → setoption → position/go），保证 bestmove 只归属当前搜索。
    /// </summary>
    public sealed class CppPikafishEngine : IEngineSession
    {
        private sealed class SearchState
        {
            public int Id;
            public Channel<AnalysisInfo> Updates = Channel.CreateUnbounded<AnalysisInfo>();
            public List<AnalysisInfo> Infos = new List<AnalysisInfo>();
            public AnalysisInfo? LastInfo;
            public TaskCompletionSource<SearchResult> Result =
                new TaskCompletionSource<SearchResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            public long StartedAt;
            public bool Aborted;
            public CancellationToken CancellationToken;
            public CancellationTokenRegistration Registration;
        }

        private sealed class ReadyWaiter
        {
            public TaskCompletionSource<bool> Tcs =
                new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public long DeadlineMs;
        }

        private readonly EngineOptions _options;
        private readonly Capabilities _capabilities;
        private readonly BuildName _build;
        private readonly string _variant;
        private readonly string _workerUrl;
        private readonly List<string> _debugLines = new List<string>();
        private readonly Queue<ReadyWaiter> _readyWaiters = new Queue<ReadyWaiter>();
        /// <summary>搜索请求串行锁：保证“停旧搜索 → setoption → position/go”不会并发交错。</summary>
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly TaskCompletionSource<ReadyInfo> _initTcs =
            new TaskCompletionSource<ReadyInfo>(TaskCreationOptions.RunContinuationsAsynchronously);

        private ReadyInfo? _readyInfo;
        private SearchState? _currentSearch;
        private int _searchId;
        private bool _disposed;

        public event Action<AnalysisInfo>? Info;
        public event Action<SearchResult>? Bestmove;
        public event Action<NetProgress>? NetProgress;
        public event Action<string>? Line;
        public event Action<string>? Stderr;
        public event Action<PikafishError>? Error;

        public EngineKind Kind
        {
            get
            {
                return EngineKind.CppNnue;
            }
        }
        public string DisplayLabel
        {
            get
            {
                return "C++ NNUE 引擎（" + Caps.BuildLabel(_build) + "）";
            }
        }
        public Capabilities Capabilities
        {
            get
            {
                return _capabilities;
            }
        }
        public BuildName Build
        {
            get
            {
                return _build;
            }
        }
        public string Variant
        {
            get
            {
                return _variant;
            }
        }
        public ReadyInfo? InfoReady
        {
            get
            {
                return _readyInfo;
            }
        }
        public bool IsInitialized
        {
            get
            {
                return _readyInfo != null;
            }
        }
        public bool IsDisposed
        {
            get
            {
                return _disposed;
            }
        }
        public IReadOnlyList<string> DebugLog
        {
            get
            {
                return _debugLines;
            }
        }

        private CppPikafishEngine(EngineOptions options, Capabilities capabilities, BuildName build,
            string variant, string workerUrl)
        {
            _options = options;
            _capabilities = capabilities;
            _build = build;
            _variant = variant;
            _workerUrl = workerUrl;
        }

        public static async Task<CppPikafishEngine> CreateAsync(EngineOptions? options = null)
        {
            options ??= new EngineOptions();
            await EngineBridge.EnsureLoadedAsync();

            Capabilities capabilities = ParseCapabilities(EngineBridge.GetCapabilitiesJson());
            (string variantName, Dictionary<BuildName, BuildAssets>? builds, string? netUrl, string? netSha256) =
                Caps.ResolveVariant(options);
            BuildName build = Caps.ChooseBuild(capabilities, options.Build, builds?.Keys);
            BuildAssets assets = ResolveAssets(options, build, builds);
            string netUrlResolved = ResolveNetUrl(netUrl, options.NetUrl);
            if (string.IsNullOrEmpty(netUrlResolved))
                throw new PikafishError("Provide netUrl.", EngineErrorCode.NetSourceInvalid);

            string workerUrl = options.WorkerUrl ?? "./custom_js/engine.worker.js";
            CppPikafishEngine engine = new CppPikafishEngine(options, capabilities, build, variantName, workerUrl);
            // 不 await：Worker 的 ready/error 消息要靠调用方每帧 Pump 拉取，
            // 否则场景加载会卡在等待引擎就绪。
            _ = engine.InitializeAsync(assets, netUrlResolved, netSha256);
            return engine;
        }

        private async Task InitializeAsync(BuildAssets assets, string netUrl, string? netSha256)
        {
            EngineBridge.Start(_workerUrl, BuildInitJson(assets, netUrl, netSha256));

            Task timeout = Task.Delay(300000);
            Task completed = await Task.WhenAny(_initTcs.Task, timeout);
            if (completed != _initTcs.Task)
            {
                PikafishError timeoutError = new PikafishError(
                    "Timed out loading the engine or NNUE weights.", EngineErrorCode.EngineInitFailed);
                Error?.Invoke(timeoutError);
                throw timeoutError;
            }
            ReadyInfo info = await _initTcs.Task;

            _readyInfo = new ReadyInfo
            {
                Build = _build,
                Threads = 1,
                HashMB = 0,
                NetBytes = info.NetBytes,
                NetCached = info.NetCached,
            };

            await CommandAndReadyAsync("uci");
            int threads = Caps.ClampThreads(_options.Threads, _capabilities, _build);
            int hash = Caps.ClampHash(_options.HashMB, _capabilities, _build);
            _readyInfo.Threads = threads;
            _readyInfo.HashMB = hash;
            await SetOptionAsync("Threads", threads);
            await SetOptionAsync("Hash", hash);
            await SetOptionAsync("MultiPV", 1);
        }

        public async Task SetOptionAsync(string name, object value)
        {
            AssertAlive();
            Command(Uci.FormatOption(name, value));
            await ReadyAsync();
        }

        public async Task ReadyAsync(int timeoutMs = 15000)
        {
            AssertAlive();
            ReadyWaiter waiter = new ReadyWaiter { DeadlineMs = Environment.TickCount64 + timeoutMs };
            _readyWaiters.Enqueue(waiter);
            Command("isready");
            await waiter.Tcs.Task;
        }

        public async Task<SearchHandle> AnalyzeAsync(GoParams parameters)
        {
            AssertAlive();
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
            CancellationToken token = parameters.CancellationToken;
            if (token.IsCancellationRequested)
                throw new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);

            // 串行化整个“停旧搜索 → setoption → position/go”流程：Worker 内的 C++ 引擎
            // 不允许在上一次 go 的 bestmove 尚未返回时收到新的 position/go，
            // 否则旧搜索迟到的 bestmove 会与本次请求错配。
            try
            {
                await _gate.WaitAsync(token).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                throw new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);
            }
            try
            {
                AssertAlive();
                if (token.IsCancellationRequested)
                    throw new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);

                await CancelCurrentAsync();
                AssertAlive();
                if (token.IsCancellationRequested)
                    throw new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);

                await SetOptionAsync("MultiPV", parameters.MultiPV ?? 1);
                AssertAlive();
                if (token.IsCancellationRequested)
                    throw new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);

                SearchState search = new SearchState
                {
                    Id = ++_searchId,
                    StartedAt = Environment.TickCount64,
                    CancellationToken = token,
                };
                _currentSearch = search;
                if (token.CanBeCanceled)
                {
                    search.Registration = token.Register(() =>
                    {
                        if (!ReferenceEquals(_currentSearch, search)) return;
                        search.Aborted = true;
                        Command("stop");
                    });
                }
                // 注册时令牌已取消（回调同步触发且当时尚未挂到 _currentSearch）：不得再发出 go。
                if (search.Aborted || token.IsCancellationRequested)
                {
                    search.Aborted = true;
                    search.Registration.Dispose();
                    if (ReferenceEquals(_currentSearch, search)) _currentSearch = null;
                    PikafishError aborted = new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);
                    search.Updates.Writer.TryComplete(aborted);
                    search.Result.TrySetException(aborted);
                    throw aborted;
                }

                Command(Uci.BuildPositionCommand(parameters.Fen, parameters.Moves));
                Command(Uci.BuildGoCommand(parameters));

                return new SearchHandle
                {
                    Updates = search.Updates.Reader,
                    Result = search.Result.Task,
                    Stop = () => Stop(),
                };
            }
            finally
            {
                _gate.Release();
            }
        }

        public async Task<SearchResult> PlayAsync(GoParams parameters)
        {
            SearchHandle handle = await AnalyzeAsync(parameters);
            return await handle.Result;
        }

        public void Stop()
        {
            if (_disposed || _currentSearch == null) return;
            Command("stop");
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            FailSearch(new PikafishError("Engine disposed.", EngineErrorCode.Disposed));
            while (_readyWaiters.Count > 0)
            {
                _readyWaiters.Dequeue().Tcs.TrySetException(new PikafishError("Engine disposed.", EngineErrorCode.Disposed));
            }
            _initTcs.TrySetException(new PikafishError("Engine disposed.", EngineErrorCode.Disposed));
            try { EngineBridge.Stop(); } catch { }
        }

        /// <summary>由 MainScene.Update 每帧调用，拉取 Worker 消息并推进状态机。</summary>
        public void Pump()
        {
            if (_disposed) return;
            string batch = EngineBridge.TakeMessagesJson();
            if (!string.IsNullOrEmpty(batch))
            {
                // 源头直接反序列化为 DTO：走框架 JsonTool + 源生成的 EngineJsonContext（AOT，无反射）。
                List<EngineWorkerMessage>? messages =
                    JsonTool.FromJson(batch, EngineJsonContext.Default.EngineWorkerMessageList);
                if (messages != null)
                {
                    foreach (EngineWorkerMessage message in messages)
                    {
                        HandleMessage(message);
                    }
                }
            }

            long now = Environment.TickCount64;
            while (_readyWaiters.Count > 0 && _readyWaiters.Peek().DeadlineMs <= now)
            {
                ReadyWaiter expired = _readyWaiters.Dequeue();
                expired.Tcs.TrySetException(new PikafishError("Timed out waiting for readyok.", EngineErrorCode.EngineInitFailed));
            }
        }

        private void HandleMessage(EngineWorkerMessage message)
        {
            switch (message.Type)
            {
                case EngineMessageType.NetProgress:
                {
                    NetProgress progress = new NetProgress
                    {
                        Loaded = message.Loaded,
                        Total = message.Total,
                        Cached = message.Cached,
                    };
                    _options.OnNetProgress?.Invoke(progress);
                    NetProgress?.Invoke(progress);
                    break;
                }
                case EngineMessageType.Ready:
                {
                    ReadyInfo info = new ReadyInfo
                    {
                        Build = _build,
                        Threads = 1,
                        HashMB = 0,
                        NetBytes = message.NetBytes,
                        NetCached = message.NetCached,
                    };
                    _initTcs.TrySetResult(info);
                    break;
                }
                case EngineMessageType.Stderr:
                {
                    string text = message.Line?.Raw ?? string.Empty;
                    if (_options.Debug) _debugLines.Add("< " + text);
                    Stderr?.Invoke(text);
                    break;
                }
                case EngineMessageType.Error:
                {
                    EngineErrorCode code = message.Code ?? EngineErrorCode.EngineCrashed;
                    PikafishError error = new PikafishError(
                        $"[{code}] {message.Message ?? "Engine error."}",
                        code);
                    if (_readyInfo == null)
                    {
                        _initTcs.TrySetException(error);
                        Error?.Invoke(error);
                    }
                    else
                    {
                        FailSearch(error);
                        Error?.Invoke(error);
                    }
                    break;
                }
                case EngineMessageType.Line:
                {
                    if (message.Line != null) HandleLine(message.Line);
                    break;
                }
            }
        }

        private void HandleLine(EngineLine parsedLine)
        {
            string line = parsedLine.Raw.Trim();
            if (line.Length == 0) return;
            if (_options.Debug) _debugLines.Add("< " + line);
            Line?.Invoke(line);
            _options.OnLine?.Invoke(line);

            switch (parsedLine.Kind)
            {
                case EngineLineKind.ReadyOk:
                    if (_readyWaiters.Count > 0) _readyWaiters.Dequeue().Tcs.TrySetResult(true);
                    return;
                case EngineLineKind.Bestmove:
                    FinishSearch(parsedLine.Bestmove, parsedLine.Ponder);
                    return;
                case EngineLineKind.Info:
                    AnalysisInfo? info = parsedLine.Info;
                    if (info != null)
                    {
                        SearchState? search = _currentSearch;
                        if (search != null)
                        {
                            search.Infos.Add(info);
                            search.LastInfo = info;
                            search.Updates.Writer.TryWrite(info);
                        }
                        _options.OnInfo?.Invoke(info);
                        Info?.Invoke(info);
                    }
                    return;
            }
        }

        private async Task CancelCurrentAsync()
        {
            SearchState? search = _currentSearch;
            if (search == null) return;
            search.Aborted = true;
            Command("stop");
            try
            {
                // 必须等旧搜索真正返回 bestmove 后才能发新的 position/go，否则迟到的旧 bestmove 会错配给新请求。
                await search.Result.Task.ConfigureAwait(true);
            }
            catch (Exception)
            {
                // 旧搜索以中止/错误收束属于正常情况。
            }
            search.Registration.Dispose();
            if (ReferenceEquals(_currentSearch, search)) _currentSearch = null;
        }

        private void FinishSearch(Move? bestmove, Move? ponder)
        {
            SearchState? search = _currentSearch;
            if (search == null) return;
            _currentSearch = null;
            search.Registration.Dispose();

            SearchResult result = new SearchResult
            {
                Bestmove = bestmove,
                Ponder = ponder,
                Info = search.Infos,
                LastInfo = search.LastInfo,
                ElapsedMs = Math.Max(0, Environment.TickCount64 - search.StartedAt),
            };

            if (search.Aborted)
            {
                PikafishError aborted = new PikafishError("Search aborted.", EngineErrorCode.SearchAborted);
                search.Updates.Writer.TryComplete(aborted);
                search.Result.TrySetException(aborted);
                return;
            }
            search.Updates.Writer.TryComplete();
            search.Result.TrySetResult(result);
            Bestmove?.Invoke(result);
        }

        private void FailSearch(PikafishError error)
        {
            SearchState? search = _currentSearch;
            _currentSearch = null;
            if (search == null) return;
            search.Registration.Dispose();
            search.Updates.Writer.TryComplete(error);
            search.Result.TrySetException(error);
            Error?.Invoke(error);
        }

        private async Task CommandAndReadyAsync(string command)
        {
            Command(command);
            await ReadyAsync();
        }

        private void Command(string line)
        {
            if (_disposed) return;
            if (_options.Debug) _debugLines.Add("> " + line);
            try
            {
                EngineBridge.SendCommand(line);
            }
            catch (Exception)
            {
                FailSearch(new PikafishError("Failed to send a command to the engine.", EngineErrorCode.EngineCrashed));
            }
        }

        private void AssertAlive()
        {
            if (_disposed) throw new PikafishError("Engine has been disposed.", EngineErrorCode.Disposed);
        }

        // 用 Utf8JsonWriter 拼 MainToWorker init 消息，避免反射序列化在 NativeAOT 下被裁剪。
        private string BuildInitJson(BuildAssets assets, string netUrl, string? netSha256)
        {
            using MemoryStream stream = new MemoryStream();
            using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
            {
                writer.WriteStartObject();
                writer.WriteString("type", "init");
                writer.WriteString("jsUrl", assets.Js);
                writer.WriteString("wasmUrl", assets.Wasm);
                writer.WriteString("build", Caps.BuildNameText(_build));
                writer.WriteBoolean("verifyNet", _options.VerifyNet);
                writer.WriteStartObject("net");
                writer.WriteString("kind", "url");
                writer.WriteString("url", netUrl);
                writer.WriteString("sha256", (netSha256 ?? string.Empty).ToLowerInvariant());
                writer.WriteBoolean("cache", _options.CacheNet);
                writer.WriteEndObject();
                writer.WriteEndObject();
            }
            return System.Text.Encoding.UTF8.GetString(stream.ToArray());
        }

        private static Capabilities ParseCapabilities(string json)
        {
            return JsonTool.FromJson(json, EngineJsonContext.Default.Capabilities) ?? new Capabilities();
        }

        private static BuildAssets ResolveAssets(EngineOptions options, BuildName build,
            Dictionary<BuildName, BuildAssets>? builds)
        {
            BuildAssets? selected = null;
            if (builds != null && builds.TryGetValue(build, out BuildAssets? found)) selected = found;
            if (selected == null && !string.IsNullOrEmpty(options.JsUrl) && !string.IsNullOrEmpty(options.WasmUrl))
            {
                selected = new BuildAssets { Js = options.JsUrl!, Wasm = options.WasmUrl! };
            }
            if (selected == null)
                throw new PikafishError($"Missing JS/WASM assets for build {build}.", EngineErrorCode.BuildUnavailable);
            return selected;
        }

        private static string ResolveNetUrl(string? variantNet, string? optionsNet)
        {
            return !string.IsNullOrEmpty(variantNet) ? variantNet! : optionsNet ?? string.Empty;
        }
    }
}
