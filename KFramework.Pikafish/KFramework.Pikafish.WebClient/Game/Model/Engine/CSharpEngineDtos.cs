using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// C# 引擎 Worker 通信协议（主线程 ↔ Worker）。全部 DTO 经 <see cref="CSharpEngineJsonContext"/>
    /// AOT 源生成序列化，禁止手写 JSON 字符串；JSON 属性名为 camelCase，与 Worker 侧 C# / JS 协议一致。
    /// </summary>
    public sealed class CSharpWorkerFetchNetRequest
    {
        /// <summary>NNUE 权重 HTTP(S) 绝对地址。</summary>
        public string NetUrl { get; set; } = string.Empty;
    }

    /// <summary>Init 请求：Worker 校验哈希并加载 Worker 内已下载的 NNUE 权重。</summary>
    public sealed class CSharpWorkerInitRequest
    {
        /// <summary>NNUE 权重 URL（加载引擎时的标识）。</summary>
        public string NetUrl { get; set; } = string.Empty;
        /// <summary>期望的 NNUE 权重 SHA-256（小写十六进制；空串表示不校验）。</summary>
        public string NetSha256 { get; set; } = string.Empty;
        /// <summary>是否校验哈希。</summary>
        public bool VerifyNet { get; set; } = true;
        /// <summary>置换表大小（MB）。</summary>
        public int HashMb { get; set; } = 32;
    }

    /// <summary>Go 请求：发送一次搜索及其限制。</summary>
    public sealed class CSharpWorkerGoRequest
    {
        /// <summary>本次搜索的递增编号，用于丢弃旧请求的迟到 info。</summary>
        public long RunId { get; set; }
        /// <summary>起始局面 FEN。</summary>
        public string Fen { get; set; } = string.Empty;
        /// <summary>起始局面后的着法序列（UCCI 字符串，可为 null）。</summary>
        public List<string>? Moves { get; set; }
        /// <summary>搜索深度限制（0 表示不限）。</summary>
        public int Depth { get; set; }
        /// <summary>单次搜索时长限制（毫秒，0 表示不限）。</summary>
        public int Movetime { get; set; }
        /// <summary>节点数限制（0 表示不限）。</summary>
        public long Nodes { get; set; }
        /// <summary>是否无限分析。</summary>
        public bool Infinite { get; set; }
        /// <summary>主变路数。</summary>
        public int Multipv { get; set; } = 1;
        /// <summary>限定搜索着法（UCCI 字符串，可为 null）。</summary>
        public List<string>? SearchMoves { get; set; }
    }

    /// <summary>fetchDone 事件：下载结果（成功时带 loaded/total，失败时带 code/message）。</summary>
    public sealed class CSharpWorkerFetchDone
    {
        /// <summary>是否成功。</summary>
        public bool Ok { get; set; }
        /// <summary>已下载字节数。</summary>
        public long Loaded { get; set; }
        /// <summary>总字节数。</summary>
        public long Total { get; set; }
        /// <summary>失败错误码。</summary>
        public string? Code { get; set; }
        /// <summary>失败错误描述。</summary>
        public string? Message { get; set; }
    }

    /// <summary>netProgress 事件：NNUE 下载进度。</summary>
    public sealed class CSharpWorkerNetProgress
    {
        /// <summary>已下载字节数。</summary>
        public long Loaded { get; set; }
        /// <summary>总字节数。</summary>
        public long Total { get; set; }
    }

    /// <summary>Init 应答：引擎初始化结果（成功时带 netBytes/hashMb，失败时带 code/message）。</summary>
    public sealed class CSharpWorkerInitResult
    {
        /// <summary>是否成功。</summary>
        public bool Ok { get; set; }
        /// <summary>成功时：已加载的 NNUE 字节数。</summary>
        public long NetBytes { get; set; }
        /// <summary>成功时：实际使用的置换表大小（MB）。</summary>
        public int HashMb { get; set; } = 32;
        /// <summary>失败错误码。</summary>
        public string? Code { get; set; }
        /// <summary>失败错误描述。</summary>
        public string? Message { get; set; }
    }

    /// <summary>Go 应答：一次搜索切片的结果（成功时带 bestmove/ponder/elapsedMs，失败时带 code/message）。</summary>
    public sealed class CSharpWorkerGoResult
    {
        /// <summary>是否成功。</summary>
        public bool Ok { get; set; }
        /// <summary>成功时：最佳着法（UCCI 字符串，可能为 null）。</summary>
        public string? Bestmove { get; set; }
        /// <summary>成功时：ponder 着法（UCCI 字符串，可能为 null）。</summary>
        public string? Ponder { get; set; }
        /// <summary>成功时：Worker 汇报的搜索耗时（毫秒）。</summary>
        public long ElapsedMs { get; set; }
        /// <summary>失败错误码。</summary>
        public string? Code { get; set; }
        /// <summary>失败错误描述。</summary>
        public string? Message { get; set; }
    }

    /// <summary>info 事件：单条分析记录（扁平 DTO，含 runId 与可选字段）。</summary>
    public sealed class CSharpWorkerInfo
    {
        /// <summary>所属搜索编号。</summary>
        public long RunId { get; set; }
        /// <summary>搜索深度。</summary>
        public int? Depth { get; set; }
        /// <summary>选择深度。</summary>
        public int? Seldepth { get; set; }
        /// <summary>主变路数。</summary>
        public int? Multipv { get; set; }
        /// <summary>评分类型：0 = Cp，1 = Mate。</summary>
        public int? ScoreType { get; set; }
        /// <summary>评分值。</summary>
        public int? ScoreValue { get; set; }
        /// <summary>评分边界：0 = lower，1 = upper，其他/缺失表示无边界。</summary>
        public int? Bound { get; set; }
        /// <summary>已搜索节点数。</summary>
        public int? Nodes { get; set; }
        /// <summary>每秒节点数。</summary>
        public int? Nps { get; set; }
        /// <summary>置换表使用率（千分比）。</summary>
        public int? Hashfull { get; set; }
        /// <summary>残局库命中数。</summary>
        public int? Tbhits { get; set; }
        /// <summary>已用时间（毫秒）。</summary>
        public int? Time { get; set; }
        /// <summary>WDL 字符串（"win draw loss"）。</summary>
        public string? Wdl { get; set; }
        /// <summary>主变着法序列（UCCI 字符串，空格分隔）。</summary>
        public string? Pv { get; set; }
        /// <summary>当前搜索着法（UCCI 字符串）。</summary>
        public string? Currmove { get; set; }
        /// <summary>当前搜索着法序号。</summary>
        public int? Currmovenumber { get; set; }
        /// <summary>引擎输出的原始行文本。</summary>
        public string? Raw { get; set; }
    }

    /// <summary>workerError 事件：Worker 加载/初始化/请求处理失败时的错误描述。</summary>
    public sealed class CSharpWorkerError
    {
        /// <summary>错误信息。</summary>
        public string? Message { get; set; }
    }

    /// <summary>
    /// C# 引擎 Worker 协议的 JSON AOT 源生成上下文：主线程与 Worker 两侧都走源生成，
    /// 不依赖运行时反射，避免 WebAssembly AOT/裁剪后序列化失败。
    /// </summary>
    [JsonSourceGenerationOptions(
        WriteIndented = false,
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true)]
    [JsonSerializable(typeof(CSharpWorkerFetchNetRequest))]
    [JsonSerializable(typeof(CSharpWorkerInitRequest))]
    [JsonSerializable(typeof(CSharpWorkerGoRequest))]
    [JsonSerializable(typeof(CSharpWorkerFetchDone))]
    [JsonSerializable(typeof(CSharpWorkerNetProgress))]
    [JsonSerializable(typeof(CSharpWorkerInitResult))]
    [JsonSerializable(typeof(CSharpWorkerGoResult))]
    [JsonSerializable(typeof(CSharpWorkerInfo))]
    [JsonSerializable(typeof(CSharpWorkerError))]
    internal sealed partial class CSharpEngineJsonContext : JsonSerializerContext
    {
    }
}
