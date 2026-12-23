using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// Worker → 主线程的消息类型；数值与 engine.worker.js / pikafish-bridge.js 中的 MESSAGE_TYPE 保持一致。
    /// </summary>
    public enum EngineMessageType
    {
        /// <summary>NNUE 网络下载进度。</summary>
        NetProgress = 0,
        /// <summary>引擎初始化完成。</summary>
        Ready = 1,
        /// <summary>引擎 stderr 输出行。</summary>
        Stderr = 2,
        /// <summary>结构化错误。</summary>
        Error = 3,
        /// <summary>引擎 stdout 输出行。</summary>
        Line = 4,
    }

    /// <summary>引擎单行输出的种类；数值与 engine.worker.js 中的 LINE_KIND 保持一致。</summary>
    public enum EngineLineKind
    {
        /// <summary>其他未识别行（stderr 行通常也归为此类）。</summary>
        Other = 0,
        /// <summary>info 行，解析结果见 <see cref="EngineLine.Info"/>。</summary>
        Info = 1,
        /// <summary>bestmove 行，结果见 <see cref="EngineLine.Bestmove"/> 与 <see cref="EngineLine.Ponder"/>。</summary>
        Bestmove = 2,
        /// <summary>readyok 行（isready 的应答）。</summary>
        ReadyOk = 3,
    }

    /// <summary>
    /// 引擎单行输出的 DTO：由 engine.worker.js 在源头解析后直接以 JSON 对象发回，
    /// 保留原始行，并携带 info / bestmove 等结构化结果。
    /// </summary>
    public sealed class EngineLine
    {
        /// <summary>引擎输出的原始行文本。</summary>
        public string Raw { get; set; } = string.Empty;
        /// <summary>该行种类。</summary>
        public EngineLineKind Kind { get; set; }
        /// <summary>info 行的解析结果；仅 Kind 为 Info 时有值。</summary>
        public AnalysisInfo? Info { get; set; }
        /// <summary>bestmove 行的最佳着法；仅 Kind 为 Bestmove 且引擎返回有效着法时有值。</summary>
        public Move? Bestmove { get; set; }
        /// <summary>bestmove 行的 ponder 着法；仅 Kind 为 Bestmove 且引擎返回时才有值。</summary>
        public Move? Ponder { get; set; }
    }

    /// <summary>
    /// 引擎 Worker 推送到主线程的消息 DTO（对应 engine.worker.js / pikafish-bridge.js 的 post）。
    /// 各消息类型共用同一 DTO，未使用的字段保持默认值；在 Pump() 中经 AOT 源生成反序列化。
    /// </summary>
    public sealed class EngineWorkerMessage
    {
        /// <summary>消息类型。</summary>
        public EngineMessageType Type { get; set; }
        /// <summary>net-progress：已加载字节数。</summary>
        public long Loaded { get; set; }
        /// <summary>net-progress：总字节数。</summary>
        public long Total { get; set; }
        /// <summary>net-progress：是否命中缓存；消息未带该字段时为 false。</summary>
        public bool Cached { get; set; }
        /// <summary>ready：NNUE 网络文件字节数。</summary>
        public long NetBytes { get; set; }
        /// <summary>ready：NNUE 网络是否命中缓存。</summary>
        public bool NetCached { get; set; }
        /// <summary>error：结构化错误码。</summary>
        public EngineErrorCode? Code { get; set; }
        /// <summary>error：错误描述（自由文本）。</summary>
        public string? Message { get; set; }
        /// <summary>line / stderr：引擎输出行 DTO。</summary>
        public EngineLine? Line { get; set; }
    }

    /// <summary>
    /// 引擎相关的 JSON AOT 源生成上下文：Worker 消息批与浏览器能力探测都走源生成，
    /// 不依赖运行时反射，避免 WebAssembly AOT/裁剪后反序列化失败。
    /// </summary>
    [JsonSourceGenerationOptions(
        WriteIndented = false,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true)]
    [JsonSerializable(typeof(EngineWorkerMessage))]
    [JsonSerializable(typeof(List<EngineWorkerMessage>), TypeInfoPropertyName = "EngineWorkerMessageList")]
    [JsonSerializable(typeof(Capabilities))]
    internal sealed partial class EngineJsonContext : JsonSerializerContext
    {
    }
}
