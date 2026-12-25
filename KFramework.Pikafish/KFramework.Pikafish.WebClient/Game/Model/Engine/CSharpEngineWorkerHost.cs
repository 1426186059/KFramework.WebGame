using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KFramework.MonoGame;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.Search;
using CoreMove = KFramework.Pikafish.Engine.Core.Move;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// Worker 侧 C# 入口：运行在独立 .NET WASM Worker 中（ Worker 直接加载本应用已有的
    /// _framework/dotnet.js 与本地程序集），内部直接调用 KFramework.Pikafish.Engine 的纯 C# NNUE 引擎。
    /// 本类在模块初始化器里订阅框架 <see cref="JSBind_WorkerHost.JSWorkEvent"/>，按 eventId 分发 fetchNet/Init/Go；
    /// 通用 Worker 入口（jsengine/csharp_worker_host.js）只做协议转发，统一调框架的 JSBind_WorkerHost.OnJSWorkEvent。
    /// 事件统一经 <see cref="JSBind_WorkerHost.PostEvent"/> 推回主线程，上层引擎逻辑不写任何 [JSImport] / [JSExport]。
    ///
    /// 协议（payload/result 均为 JSON 字符串，结果统一由本类 PostEvent 推回主线程）：
    ///   fetchNet { netUrl }（绝对 HTTP(S) URL）
    ///         无单独应答：校验失败直接推送 fetchDone 失败事件；成功则经框架 JSBind_Http 异步下载，
    ///         完成后推送 fetchDone 事件；下载的权重字节保存在 Worker C# 侧，供 Init 使用。
    ///   Init  { netUrl, netSha256, verifyNet, hashMb }
    ///         处理结果以事件名 Init 推送：{ ok, netBytes, hashMb } 或 { ok:false, code, message }
    ///   Go    { runId, fen, moves, depth, movetime, nodes, infinite, multipv, searchMoves }
    ///         处理结果以事件名 Go 推送：{ ok:true, bestmove, ponder, elapsedMs } 或 { ok:false, code, message }
    /// 事件（csharp_worker_host_postEvent.postEvent(eventId, payload)）：
    ///   info        单条分析记录的扁平 JSON（含 runId）
    ///   fetchDone   { ok:true, loaded, total } 或 { ok:false, code, message }
    /// </summary>
    public static partial class CSharpEngineWorkerHost
    {
        /// <summary>模块初始化器：程序集加载时订阅框架 Worker 事件，按 eventId 分发。</summary>
        [ModuleInitializer]
        internal static void RegisterWorkerEvents()
        {
            JSBind_WorkerHost.JSWorkEvent += HandleJSWorkEvent;
        }

        private static void HandleJSWorkEvent(int workerId, string eventId, string payload)
        {
            switch (eventId)
            {
                case CSharpEngineWorkerEvents.FetchNet:
                    JSWorkFunc_StartFetchNet(payload);
                    break;
                case CSharpEngineWorkerEvents.Init:
                    JSWorkFunc_Init(payload);
                    break;
                case CSharpEngineWorkerEvents.Go:
                    JSWorkFunc_Go(payload);
                    break;
            }
        }

        private static readonly SearchCallbacks Callbacks = CreateCallbacks();
        private static CSharpPikafishEngine? _engine;
        private static byte[]? _netBytes;
        private static bool _fetching;
        /// <summary>Worker 内是否已动态加载 http_func 模块（框架 JSBind_Http 的 JS 实现）。</summary>
        private static bool _httpFuncLoaded;
        private static int _hashMb = 32;

        // 当前搜索的汇总状态（搜索是同步阻塞调用，worker 单线程下不会并发）。
        private static long _runId;
        private static CoreMove _bestmove = CoreMove.None;
        private static CoreMove? _ponder;

        // ---- Worker 回调（引擎搜索线程 = worker 主线程，直接推送 info 事件） ----

        /// <summary>静态初始化时即挂好回调，保证首次 Go 前回调已就绪。</summary>
        private static SearchCallbacks CreateCallbacks()
        {
            SearchCallbacks callbacks = new SearchCallbacks();
            callbacks.OnUpdateFull = HandleUpdateFull;
            callbacks.OnUpdateNoMoves = HandleUpdateNoMoves;
            callbacks.OnIter = HandleIter;
            callbacks.OnBestmove = HandleBestmove;
            return callbacks;

            void HandleUpdateFull(InfoFull info)
            {
                AnalysisInfo analysis = new AnalysisInfo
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
                    Wdl = info.Wdl,
                    Pv = info.Pv,
                    Raw = UciFormatter.FormatInfo(info),
                };
                JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Info, ToJson(analysis));
            }

            void HandleUpdateNoMoves(InfoShort info)
            {
                AnalysisInfo analysis = new AnalysisInfo
                {
                    Depth = info.Depth,
                    Score = new ScoreInfo
                    {
                        Type = info.Score.IsMate ? ScoreType.Mate : ScoreType.Cp,
                        Value = info.Score.Value,
                    },
                    Raw = UciFormatter.FormatInfo(info),
                };
                JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Info, ToJson(analysis));
            }

            void HandleIter(InfoIteration iter)
            {
                AnalysisInfo analysis = new AnalysisInfo
                {
                    Depth = iter.Depth,
                    Currmove = iter.Currmove.IsOk() ? iter.Currmove.ToString() : null,
                    Currmovenumber = iter.CurrmoveNumber,
                    Raw = UciFormatter.FormatIter(iter),
                };
                JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Info, ToJson(analysis));
            }

            void HandleBestmove(BestmoveInfo bestmove)
            {
                _bestmove = bestmove.Bestmove;
                _ponder = bestmove.Ponder;
            }

            // 线上格式：AnalysisInfo → 扁平 JSON
            string ToJson(AnalysisInfo info)
            {
                StringBuilder sb = new StringBuilder(160);
                sb.Append("{\"runId\":").Append(_runId.ToString(CultureInfo.InvariantCulture));
                if (info.Depth.HasValue) AppendInt(sb, "depth", info.Depth.Value);
                if (info.Seldepth.HasValue) AppendInt(sb, "seldepth", info.Seldepth.Value);
                if (info.Multipv.HasValue) AppendInt(sb, "multipv", info.Multipv.Value);
                if (info.Score != null)
                {
                    AppendInt(sb, "scoreType", (int)info.Score.Type);
                    AppendInt(sb, "scoreValue", info.Score.Value);
                    AppendInt(sb, "bound", info.Score.Bound.HasValue ? (int)info.Score.Bound.Value : -1);
                }
                if (info.Nodes.HasValue) AppendInt(sb, "nodes", info.Nodes.Value);
                if (info.Nps.HasValue) AppendInt(sb, "nps", info.Nps.Value);
                if (info.Hashfull.HasValue) AppendInt(sb, "hashfull", info.Hashfull.Value);
                if (info.Tbhits.HasValue) AppendInt(sb, "tbhits", info.Tbhits.Value);
                if (info.Time.HasValue) AppendInt(sb, "time", info.Time.Value);
                if (info.Wdl != null) sb.Append(",\"wdl\":").Append(JsonString(info.Wdl));
                if (info.Pv != null) sb.Append(",\"pv\":").Append(JsonString(info.Pv));
                if (info.Currmove != null) sb.Append(",\"currmove\":").Append(JsonString(info.Currmove));
                if (info.Currmovenumber.HasValue) AppendInt(sb, "currmovenumber", info.Currmovenumber.Value);
                sb.Append(",\"raw\":").Append(JsonString(info.Raw ?? string.Empty));
                sb.Append('}');
                return sb.ToString();
            }

            void AppendInt(StringBuilder sb, string key, int value)
            {
                sb.Append(",\"").Append(key).Append("\":").Append(value.ToString(CultureInfo.InvariantCulture));
            }
        }

        // ---- 下载阶段（复用框架 JSBind_Http：JS fetch 下载后一次 MemoryView 拷贝进 C#） ----

        /// <summary>注册的 fetchNet 处理器：启动异步下载，校验失败/下载完成都通过 fetchDone 事件通知主线程。</summary>
        private static void JSWorkFunc_StartFetchNet(string payload)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload);
                string netUrl = GetString(doc.RootElement, "netUrl");
                if (string.IsNullOrWhiteSpace(netUrl))
                {
                    JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.FetchDone, Error("NetSourceInvalid", "缺少 netUrl。"));
                    return;
                }
                if (!Uri.TryCreate(netUrl, UriKind.Absolute, out Uri? uri)
                    || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                {
                    JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.FetchDone, Error("NetSourceInvalid", "netUrl 必须为绝对 HTTP(S) 地址。"));
                    return;
                }
                if (_fetching)
                {
                    JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.FetchDone, Error("NetLoadFailed", "已有下载任务正在进行中。"));
                    return;
                }

                _fetching = true;
                _netBytes = null;
                // 用框架 JSBind_Http 下载权重：JS fetch 下载完只回长度，C# 按长度分配后一次拷走，
                // 避免 .NET WASM HttpClient 对大响应体变慢；异步执行，下载完成后保存字节并推送 fetchDone 事件。
                _ = ((Func<Task>)(async () =>
                {
                    string url = uri.AbsoluteUri;
                    try
                    {
                        // Worker 是独立 JS 域，按需动态加载框架的 http_func 模块供 JSBind_Http 使用。
                        if (!_httpFuncLoaded)
                        {
                            await JSHost.ImportAsync("http_func", "../jsengine/http_func.js").ConfigureAwait(false);
                            _httpFuncLoaded = true;
                        }
                        // 不走 HTTP 缓存：权重 URL 不带指纹，避免旧缓存与新 netSha256 不匹配。
                        int length = await JSBind_Http.FetchBytesAsync(url, false).ConfigureAwait(false);
                        if (length <= 0)
                            throw new InvalidOperationException("网络错误或 HTTP 状态异常。");

                        byte[] bytes = new byte[length];
                        JSBind_Http.TakePending(url, bytes);
                        _netBytes = bytes;
                        JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.FetchDone,
                            "{\"ok\":true,\"loaded\":" + bytes.Length.ToString(CultureInfo.InvariantCulture)
                            + ",\"total\":" + bytes.Length.ToString(CultureInfo.InvariantCulture) + "}");
                    }
                    catch (Exception ex)
                    {
                        _netBytes = null;
                        try { JSBind_Http.ReleasePending(url); } catch { }
                        JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.FetchDone, Error("NetLoadFailed", "下载 NNUE 权重失败：" + ex.Message));
                    }
                    finally
                    {
                        _fetching = false;
                    }
                }))();
            }
            catch (Exception ex)
            {
                JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.FetchDone, Error("NetLoadFailed", "启动下载失败：" + ex.Message));
            }
        }

        /// <summary>初始化：取 Worker C# 已下载的权重字节、校验哈希并加载 C# 引擎；结果以 Init 事件推回。</summary>
        public static void JSWorkFunc_Init(string payload)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload);
                JsonElement root = doc.RootElement;
                string netUrl = GetString(root, "netUrl");
                string netSha = GetString(root, "netSha256");
                bool verifyNet = GetBool(root, "verifyNet", true);
                int hashMb = Math.Clamp(GetInt(root, "hashMb", 32), 1, 512);

                byte[]? bytes = _netBytes;
                if (bytes == null || bytes.Length == 0)
                {
                    JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Init, Error("NetLoadFailed", "NNUE 权重为空。"));
                    return;
                }

                if (verifyNet && netSha.Length > 0)
                {
                    string actual = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                    if (!string.Equals(actual, netSha, StringComparison.OrdinalIgnoreCase))
                    {
                        JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Init, Error("NetHashMismatch", "NNUE 权重 SHA-256 校验失败。"));
                        return;
                    }
                }

                CSharpPikafishEngine engine = new CSharpPikafishEngine(null, ".", Callbacks);
                engine.Options.SetOption("Hash", hashMb.ToString(CultureInfo.InvariantCulture));
                engine.Options.SetOption("MultiPV", "1");
                engine.Options.SetOption("UCI_ShowWDL", "true");
                if (!engine.TryLoadNetwork(bytes, netUrl.Length > 0 ? netUrl : "worker"))
                {
                    JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Init, Error("NetLoadFailed", "NNUE 权重格式或架构不受支持。"));
                    return;
                }

                _engine = engine;
                _netBytes = null;
                _hashMb = hashMb;
                JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Init,
                    "{\"ok\":true,\"netBytes\":" + bytes.Length.ToString(CultureInfo.InvariantCulture)
                    + ",\"hashMb\":" + hashMb.ToString(CultureInfo.InvariantCulture) + "}");
            }
            catch (Exception ex)
            {
                JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Init, Error("EngineInitFailed", ex.Message));
            }
        }

        /// <summary>执行一次搜索：解析限制参数、走子，结果以 Go 事件推回 bestmove/ponder/耗时 JSON。</summary>
        public static void JSWorkFunc_Go(string payload)
        {
            long startedAt = Environment.TickCount64;
            try
            {
                if (_engine == null)
                {
                    JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Go, Error("EngineInitFailed", "引擎尚未初始化"));
                    return;
                }

                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload);
                JsonElement root = doc.RootElement;
                _runId = GetLong(root, "runId", 0);
                _bestmove = CoreMove.None;
                _ponder = null;

                string fen = GetString(root, "fen");
                List<string>? moves = GetStringList(root, "moves");

                int multipv = Math.Clamp(GetInt(root, "multipv", 1), 1, 128);
                _engine.Options.SetOption("MultiPV", multipv.ToString(CultureInfo.InvariantCulture));

                string? positionError = _engine.SetPosition(fen, moves);
                if (positionError != null)
                {
                    JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Go, Error("InvalidFen", "Invalid position: " + positionError));
                    return;
                }

                SearchLimits limits = new SearchLimits { StartTime = startedAt };
                int depth = GetInt(root, "depth", 0);
                int movetime = GetInt(root, "movetime", 0);
                long nodes = GetLong(root, "nodes", 0);
                if (depth > 0) limits.Depth = depth;
                if (movetime > 0) limits.MoveTime = movetime;
                if (nodes > 0) limits.Nodes = (ulong)nodes;
                limits.Infinite = GetBool(root, "infinite", false);

                List<string>? searchMoves = GetStringList(root, "searchMoves");
                if (searchMoves != null)
                {
                    foreach (string token in searchMoves)
                    {
                        CoreMove move = CSharpPikafishEngine.ParseUciMove(_engine.Position, token.ToLowerInvariant());
                        if (move.IsOk()) limits.SearchMoves.Add(move);
                    }
                }

                _engine.Go(limits);

                long elapsed = Math.Max(0, Environment.TickCount64 - startedAt);
                string best = _bestmove.IsOk() ? JsonString(_bestmove.ToString()) : "null";
                string ponder = _ponder.HasValue && _ponder.Value.IsOk() ? JsonString(_ponder.Value.ToString()) : "null";
                JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Go,
                    "{\"ok\":true,\"bestmove\":" + best + ",\"ponder\":" + ponder
                    + ",\"elapsedMs\":" + elapsed.ToString(CultureInfo.InvariantCulture) + "}");
            }
            catch (Exception ex)
            {
                JSBind_WorkerHost.PostEvent(CSharpEngineWorkerEvents.Go, Error("EngineCrashed", ex.Message));
            }
        }

        private static string JsonString(string value)
        {
            StringBuilder sb = new StringBuilder(value.Length + 8);
            sb.Append('"');
            foreach (char c in value)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static string Error(string code, string message) =>
            "{\"ok\":false,\"code\":" + JsonString(code) + ",\"message\":" + JsonString(message ?? string.Empty) + "}";

        // ---- payload 读取辅助 ----

        private static string GetString(JsonElement root, string name) =>
            root.TryGetProperty(name, out JsonElement el) && el.ValueKind == JsonValueKind.String ? el.GetString() ?? string.Empty : string.Empty;

        private static bool GetBool(JsonElement root, string name, bool fallback) =>
            root.TryGetProperty(name, out JsonElement el)
                ? el.ValueKind == JsonValueKind.True || (el.ValueKind == JsonValueKind.False ? false : fallback)
                : fallback;

        private static int GetInt(JsonElement root, string name, int fallback) =>
            root.TryGetProperty(name, out JsonElement el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int v) ? v : fallback;

        private static long GetLong(JsonElement root, string name, long fallback) =>
            root.TryGetProperty(name, out JsonElement el) && el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out long v) ? v : fallback;

        private static List<string>? GetStringList(JsonElement root, string name)
        {
            if (!root.TryGetProperty(name, out JsonElement el) || el.ValueKind != JsonValueKind.Array) return null;
            List<string> list = new List<string>();
            foreach (JsonElement item in el.EnumerateArray())
                if (item.ValueKind == JsonValueKind.String) list.Add(item.GetString() ?? string.Empty);
            return list;
        }

        /// <summary>线上传输用的扁平分析记录（与主线程 AnalysisInfo 对应）。</summary>
        private sealed class AnalysisInfo
        {
            public int? Depth;
            public int? Seldepth;
            public int? Multipv;
            public ScoreInfo? Score;
            public int? Nodes;
            public int? Nps;
            public int? Hashfull;
            public int? Tbhits;
            public int? Time;
            public string? Wdl;
            public string? Pv;
            public string? Currmove;
            public int? Currmovenumber;
            public string? Raw;
        }

        private sealed class ScoreInfo
        {
            public ScoreType Type;
            public int Value;
            public ScoreBound? Bound;
        }

        private enum ScoreType { Cp = 0, Mate = 1 }
        private enum ScoreBound { Lower = 0, Upper = 1 }
    }
}
