using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.Search;
using EngineSession = KFramework.Pikafish.Engine.Search.PikafishEngine;
using CoreMove = KFramework.Pikafish.Engine.Core.Move;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// Worker 侧 C# 入口：运行在独立 .NET WASM Worker 中（Worker 直接加载本应用已有的
    /// _framework/dotnet.js 与本地程序集，再从 KFramework.Pikafish.WebClient 取本类导出），
    /// 内部直接调用 KFramework.Pikafish.Engine 的纯 C# NNUE 引擎。
    /// 主线程通过 JSBind_Worker.CallAsync 调这里的 [JSExport] 方法，
    /// 搜索过程中的 info 与下载进度通过 [JSImport("postEvent", "worker_host")] 推回主线程。
    ///
    /// 协议（payload/result 均为 JSON 字符串）：
    ///   Init  { netUrl, netSha256, verifyNet, hashMb }
    ///         → { ok, netBytes, hashMb } 或 { ok:false, code, message }
    ///   Go    { runId, fen, moves, depth, movetime, nodes, infinite, multipv, searchMoves }
    ///         → { ok:true, bestmove, ponder, elapsedMs } 或 { ok:false, code, message }
    /// 事件（postEvent(name, payload)）：
    ///   info        单条分析记录的扁平 JSON（含 runId）
    ///   netProgress { loaded, total }
    /// </summary>
    public static partial class CSharpEngineWorkerHost
    {
        private static readonly SearchCallbacks Callbacks = CreateCallbacks();
        private static EngineSession? _engine;
        private static int _hashMb = 32;

        // 当前搜索的汇总状态（搜索是同步阻塞调用，worker 单线程下不会并发）。
        private static long _runId;
        private static CoreMove _bestmove = CoreMove.None;
        private static CoreMove? _ponder;

        /// <summary>静态初始化时即挂好回调，保证首次 Go 前回调已就绪。</summary>
        private static SearchCallbacks CreateCallbacks()
        {
            SearchCallbacks callbacks = new SearchCallbacks();
            callbacks.OnUpdateFull = HandleUpdateFull;
            callbacks.OnUpdateNoMoves = HandleUpdateNoMoves;
            callbacks.OnIter = HandleIter;
            callbacks.OnBestmove = HandleBestmove;
            return callbacks;
        }

        /// <summary>Worker JS 侧已下载并缓存的 NNUE 网络原始字节（zstd 压缩流）。</summary>
        [JSImport("takeNetBytes", "worker_host")]
        private static partial byte[] TakeNetBytes();

        /// <summary>向主线程推送事件或 info（经 worker JS 的 postEvent → self.postMessage）。</summary>
        [JSImport("postEvent", "worker_host")]
        private static partial void PostEvent(string name, string payload);

        // ---- Worker 回调方法 ----

        [JSExport]
        public static string Init(string payload)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrEmpty(payload) ? "{}" : payload);
                JsonElement root = doc.RootElement;
                string netUrl = GetString(root, "netUrl");
                string netSha = GetString(root, "netSha256");
                bool verifyNet = GetBool(root, "verifyNet", true);
                int hashMb = Math.Clamp(GetInt(root, "hashMb", 32), 1, 512);

                byte[] bytes = TakeNetBytes();
                if (bytes == null || bytes.Length == 0)
                    return Error("NetLoadFailed", "NNUE 权重为空。");

                if (verifyNet && netSha.Length > 0)
                {
                    string actual = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
                    if (!string.Equals(actual, netSha, StringComparison.OrdinalIgnoreCase))
                        return Error("NetHashMismatch", "NNUE 权重 SHA-256 校验失败。");
                }

                EngineSession engine = new EngineSession(null, ".", Callbacks);
                engine.Options.SetOption("Hash", hashMb.ToString(CultureInfo.InvariantCulture));
                engine.Options.SetOption("MultiPV", "1");
                engine.Options.SetOption("UCI_ShowWDL", "true");
                if (!engine.TryLoadNetwork(bytes, netUrl.Length > 0 ? netUrl : "worker"))
                    return Error("NetLoadFailed", "NNUE 权重格式或架构不受支持。");

                _engine = engine;
                _hashMb = hashMb;
                return "{\"ok\":true,\"netBytes\":" + bytes.Length.ToString(CultureInfo.InvariantCulture)
                    + ",\"hashMb\":" + hashMb.ToString(CultureInfo.InvariantCulture) + "}";
            }
            catch (Exception ex)
            {
                return Error("EngineInitFailed", ex.Message);
            }
        }

        [JSExport]
        public static string Go(string payload)
        {
            long startedAt = Environment.TickCount64;
            try
            {
                if (_engine == null) return Error("EngineInitFailed", "引擎尚未初始化");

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
                    return Error("InvalidFen", "Invalid position: " + positionError);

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
                        CoreMove move = EngineSession.ParseUciMove(_engine.Position, token.ToLowerInvariant());
                        if (move.IsOk()) limits.SearchMoves.Add(move);
                    }
                }

                _engine.Go(limits);

                long elapsed = Math.Max(0, Environment.TickCount64 - startedAt);
                string best = _bestmove.IsOk() ? JsonString(_bestmove.ToString()) : "null";
                string ponder = _ponder.HasValue && _ponder.Value.IsOk() ? JsonString(_ponder.Value.ToString()) : "null";
                return "{\"ok\":true,\"bestmove\":" + best + ",\"ponder\":" + ponder
                    + ",\"elapsedMs\":" + elapsed.ToString(CultureInfo.InvariantCulture) + "}";
            }
            catch (Exception ex)
            {
                return Error("EngineCrashed", ex.Message);
            }
        }

        // ---- 引擎回调（搜索线程 = worker 主线程，直接推送事件） ----

        private static void HandleUpdateFull(InfoFull info)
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
            PostEvent("info", ToJson(analysis));
        }

        private static void HandleUpdateNoMoves(InfoShort info)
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
            PostEvent("info", ToJson(analysis));
        }

        private static void HandleIter(InfoIteration iter)
        {
            AnalysisInfo analysis = new AnalysisInfo
            {
                Depth = iter.Depth,
                Currmove = iter.Currmove.IsOk() ? iter.Currmove.ToString() : null,
                Currmovenumber = iter.CurrmoveNumber,
                Raw = UciFormatter.FormatIter(iter),
            };
            PostEvent("info", ToJson(analysis));
        }

        private static void HandleBestmove(BestmoveInfo bestmove)
        {
            _bestmove = bestmove.Bestmove;
            _ponder = bestmove.Ponder;
        }

        // ---- 线上格式：AnalysisInfo → 扁平 JSON ----

        private static string ToJson(AnalysisInfo info)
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

        private static void AppendInt(StringBuilder sb, string key, int value)
        {
            sb.Append(",\"").Append(key).Append("\":").Append(value.ToString(CultureInfo.InvariantCulture));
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
