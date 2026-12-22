using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using System.Text.Json;

namespace KFramework.Pikafish.WebClient2.Game.Model
{
    /// <summary>
    /// pikafish-js 引擎会话状态机的 C# 移植（对应 packages/engine/src/engine.ts）。
    /// 底层复用 pikafish-js 的 Emscripten WASM Worker，通过 EngineBridge 一推一拉通信；
    /// 单搜索互斥、cancelCurrent 超时、staleSearches 归属、ready 握手保持与 TS 版一致。
    /// </summary>
    public sealed class PikafishEngine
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
        private readonly Queue<SearchState> _staleSearches = new Queue<SearchState>();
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

        public Capabilities Capabilities => _capabilities;
        public BuildName Build => _build;
        public string Variant => _variant;
        public ReadyInfo? InfoReady => _readyInfo;
        public bool IsInitialized => _readyInfo != null;
        public bool IsDisposed => _disposed;
        public IReadOnlyList<string> DebugLog => _debugLines;

        private PikafishEngine(EngineOptions options, Capabilities capabilities, BuildName build,
            string variant, string workerUrl)
        {
            _options = options;
            _capabilities = capabilities;
            _build = build;
            _variant = variant;
            _workerUrl = workerUrl;
        }

        public static async Task<PikafishEngine> CreateAsync(EngineOptions? options = null)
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
            PikafishEngine engine = new PikafishEngine(options, capabilities, build, variantName, workerUrl);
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
                foreach (string move in parameters.Moves) Uci.ValidateMove(move);
            }
            if (parameters.SearchMoves != null)
            {
                foreach (string move in parameters.SearchMoves) Uci.ValidateMove(move);
            }
            if (!parameters.Depth.HasValue && !parameters.Movetime.HasValue
                && !parameters.Nodes.HasValue && !parameters.Infinite)
            {
                parameters.Depth = 12;
            }
            if (parameters.CancellationToken.IsCancellationRequested)
                throw new PikafishError("Search aborted before it started.", EngineErrorCode.SearchAborted);

            await CancelCurrentAsync();
            await SetOptionAsync("MultiPV", parameters.MultiPV ?? 1);

            SearchState search = new SearchState
            {
                Id = ++_searchId,
                StartedAt = Environment.TickCount64,
                CancellationToken = parameters.CancellationToken,
            };
            if (parameters.CancellationToken.CanBeCanceled)
            {
                search.Registration = parameters.CancellationToken.Register(() =>
                {
                    if (_currentSearch != search) return;
                    search.Aborted = true;
                    Command("stop");
                });
            }

            _currentSearch = search;
            Command(Uci.BuildPositionCommand(parameters.Fen, parameters.Moves));
            Command(Uci.BuildGoCommand(parameters));

            return new SearchHandle
            {
                Updates = search.Updates.Reader,
                Result = search.Result.Task,
                Stop = () => Stop(),
            };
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
                using JsonDocument doc = JsonDocument.Parse(batch);
                foreach (JsonElement message in doc.RootElement.EnumerateArray())
                {
                    HandleMessage(message);
                }
            }

            long now = Environment.TickCount64;
            while (_readyWaiters.Count > 0 && _readyWaiters.Peek().DeadlineMs <= now)
            {
                ReadyWaiter expired = _readyWaiters.Dequeue();
                expired.Tcs.TrySetException(new PikafishError("Timed out waiting for readyok.", EngineErrorCode.EngineInitFailed));
            }
        }

        private void HandleMessage(JsonElement message)
        {
            if (!message.TryGetProperty("type", out JsonElement typeEl)) return;
            string type = typeEl.GetString() ?? string.Empty;
            switch (type)
            {
                case "net-progress":
                {
                    NetProgress progress = new NetProgress
                    {
                        Loaded = GetLong(message, "loaded"),
                        Total = GetLong(message, "total"),
                        Cached = message.TryGetProperty("cached", out JsonElement cachedEl) && cachedEl.ValueKind == JsonValueKind.True,
                    };
                    _options.OnNetProgress?.Invoke(progress);
                    NetProgress?.Invoke(progress);
                    break;
                }
                case "ready":
                {
                    ReadyInfo info = new ReadyInfo
                    {
                        Build = _build,
                        Threads = 1,
                        HashMB = 0,
                        NetBytes = GetLong(message, "netBytes"),
                        NetCached = GetBool(message, "netCached"),
                    };
                    _initTcs.TrySetResult(info);
                    break;
                }
                case "stderr":
                {
                    string text = GetString(message, "line") ?? string.Empty;
                    if (_options.Debug) _debugLines.Add("< " + text);
                    Stderr?.Invoke(text);
                    break;
                }
                case "error":
                {
                    string? code = GetString(message, "code");
                    PikafishError error = new PikafishError(
                        $"[{code ?? "UNKNOWN"}] {GetString(message, "message") ?? "Engine error."}",
                        MapErrorCode(code));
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
                case "line":
                {
                    HandleLine(GetString(message, "line") ?? string.Empty);
                    break;
                }
            }
        }

        private void HandleLine(string rawLine)
        {
            string line = rawLine.Trim();
            if (line.Length == 0) return;
            if (_options.Debug) _debugLines.Add("< " + line);
            Line?.Invoke(line);
            _options.OnLine?.Invoke(line);

            if (line == "readyok")
            {
                if (_readyWaiters.Count > 0) _readyWaiters.Dequeue().Tcs.TrySetResult(true);
                return;
            }

            var best = Uci.ParseBestmove(line);
            if (best.HasValue)
            {
                FinishSearch(best.Value.Bestmove, best.Value.Ponder);
                return;
            }

            AnalysisInfo? info = Uci.ParseInfoLine(line);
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
        }

        private async Task CancelCurrentAsync()
        {
            SearchState? search = _currentSearch;
            if (search == null) return;
            Command("stop");
            await Task.WhenAny(search.Result.Task, Task.Delay(2000));
            if (_currentSearch == search) _currentSearch = null;
            if (!search.Result.Task.IsCompleted)
            {
                // 引擎来不及回复 stop，晚到的 bestmove 仍属于本次搜索，不能串给下一次。
                search.Aborted = true;
                _staleSearches.Enqueue(search);
            }
        }

        private void FinishSearch(string bestmove, string? ponder)
        {
            SearchState? stale = _staleSearches.Count > 0 ? _staleSearches.Dequeue() : null;
            SearchState? search = stale ?? _currentSearch;
            if (search == null) return;
            if (stale == null) _currentSearch = null;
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
            List<SearchState> searches = new List<SearchState>();
            if (_currentSearch != null) searches.Add(_currentSearch);
            while (_staleSearches.Count > 0) searches.Add(_staleSearches.Dequeue());
            _currentSearch = null;
            if (searches.Count == 0) return;
            foreach (SearchState search in searches)
            {
                search.Registration.Dispose();
                search.Updates.Writer.TryComplete(error);
                search.Result.TrySetException(error);
            }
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
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            return new Capabilities
            {
                WebAssembly = GetBool(root, "webAssembly"),
                Simd = GetBool(root, "simd"),
                CrossOriginIsolated = GetBool(root, "crossOriginIsolated"),
                SharedArrayBuffer = GetBool(root, "sharedArrayBuffer"),
                DeviceMemory = root.TryGetProperty("deviceMemory", out JsonElement memEl) && memEl.ValueKind == JsonValueKind.Number
                    ? memEl.GetInt32() : (int?)null,
                HardwareConcurrency = GetInt(root, "hardwareConcurrency", 4),
            };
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

        private static EngineErrorCode MapErrorCode(string? code)
        {
            switch (code)
            {
                case "UNSUPPORTED_ENV": return EngineErrorCode.UnsupportedEnv;
                case "BUILD_UNAVAILABLE": return EngineErrorCode.BuildUnavailable;
                case "WORKER_ERROR": return EngineErrorCode.WorkerError;
                case "ASSET_LOAD_FAILED": return EngineErrorCode.AssetLoadFailed;
                case "NET_SOURCE_INVALID": return EngineErrorCode.NetSourceInvalid;
                case "NET_LOAD_FAILED": return EngineErrorCode.NetLoadFailed;
                case "NET_HASH_MISMATCH": return EngineErrorCode.NetHashMismatch;
                case "NET_WRITE_FAILED": return EngineErrorCode.NetWriteFailed;
                case "ENGINE_INIT_FAILED": return EngineErrorCode.EngineInitFailed;
                case "INVALID_FEN": return EngineErrorCode.InvalidFen;
                case "INVALID_MOVE": return EngineErrorCode.InvalidMove;
                case "INVALID_OPTION": return EngineErrorCode.InvalidOption;
                case "SEARCH_ABORTED": return EngineErrorCode.SearchAborted;
                case "DISPOSED": return EngineErrorCode.Disposed;
                default: return EngineErrorCode.EngineCrashed;
            }
        }

        private static string? GetString(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString() : null;
        }

        private static bool GetBool(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value)
                && (value.ValueKind == JsonValueKind.True || (value.ValueKind == JsonValueKind.Number && value.GetInt32() != 0));
        }

        private static long GetLong(JsonElement element, string name)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
                ? value.GetInt64() : 0;
        }

        private static int GetInt(JsonElement element, string name, int fallback)
        {
            return element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Number
                ? value.GetInt32() : fallback;
        }
    }
}
