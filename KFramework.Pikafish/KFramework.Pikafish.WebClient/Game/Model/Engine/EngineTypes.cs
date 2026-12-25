using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 引擎公共数据模型（移植自 pikafish-js/packages/engine/src/types.ts）。
    /// 涵盖构建类型、错误码、初始化选项、搜索参数与回调产物。
    /// </summary>

    /// <summary>可用引擎类型：浏览器 WASM 引擎或纯 C# 移植的 NNUE 引擎。</summary>
    public enum EngineKind
    {
        /// <summary>C++ NNUE 引擎：运行在 Web Worker 中的 C++/WASM 编译产物，支持多线程与 SIMD 构建。</summary>
        CppNnue,
        /// <summary>C# NNUE 引擎：直接调用 KFramework.Pikafish.Engine 的纯 C# 移植实现。</summary>
        CSharpNnue,
    }

    /// <summary>引擎构建类型：决定 JS/WASM 产物选用多线程、SIMD 还是兼容性版本。</summary>
    public enum BuildName
    {
        /// <summary>多线程 + SIMD 版本，性能最高，需要 SharedArrayBuffer（跨源隔离）。</summary>
        ThreadsSimd,
        /// <summary>单线程 + SIMD 版本，不需要 SharedArrayBuffer。</summary>
        SingleSimd,
        /// <summary>单线程且不启用 SIMD 的兼容性兜底版本。</summary>
        SingleNoSimd,
    }

    /// <summary>引擎初始化、资源加载与搜索过程中的结构化错误码。</summary>
    public enum EngineErrorCode
    {
        /// <summary>当前浏览器环境不满足引擎运行条件（如缺少 WebAssembly/Worker 支持）。</summary>
        UnsupportedEnv,
        /// <summary>当前环境没有可用的构建产物（例如多线程产物缺少跨源隔离支持）。</summary>
        BuildUnavailable,
        /// <summary>Worker 线程创建或运行异常。</summary>
        WorkerError,
        /// <summary>JS / WASM / 网络等引擎资源下载失败。</summary>
        AssetLoadFailed,
        /// <summary>网络（NNUE）来源配置非法。</summary>
        NetSourceInvalid,
        /// <summary>网络（NNUE）文件下载失败。</summary>
        NetLoadFailed,
        /// <summary>网络文件 SHA-256 校验不匹配。</summary>
        NetHashMismatch,
        /// <summary>网络文件写入缓存失败。</summary>
        NetWriteFailed,
        /// <summary>引擎初始化（uci / isready 握手）失败。</summary>
        EngineInitFailed,
        /// <summary>引擎 Worker 意外崩溃或退出。</summary>
        EngineCrashed,
        /// <summary>传入的 FEN 局面非法。</summary>
        InvalidFen,
        /// <summary>传入的着法或走法串非法。</summary>
        InvalidMove,
        /// <summary>不支持的引擎选项。</summary>
        InvalidOption,
        /// <summary>当前搜索被主动中止（超时、悔棋、新局等）。</summary>
        SearchAborted,
        /// <summary>引擎实例已释放，不能再使用。</summary>
        Disposed,
    }

    /// <summary>引擎抛出的带错误码异常，调用方据此区分失败原因。</summary>
    public sealed class PikafishError : Exception
    {
        /// <summary>结构化错误码。</summary>
        public EngineErrorCode Code { get; }

        /// <summary>创建引擎异常实例。</summary>
        public PikafishError(string message, EngineErrorCode code) : base(message)
        {
            Code = code;
        }
    }

    /// <summary>单个构建产物对应的资源地址与展示名称。</summary>
    public sealed class BuildAssets
    {
        /// <summary>引擎胶水 JS 的相对/绝对地址。</summary>
        public string Js { get; set; } = string.Empty;
        /// <summary>引擎 WASM 二进制地址。</summary>
        public string Wasm { get; set; } = string.Empty;
        /// <summary>可选展示标签（用于界面或日志显示）。</summary>
        public string? Label { get; set; }
    }

    /// <summary>浏览器环境能力探测结果，用于自动选择可用的构建产物。</summary>
    public sealed class Capabilities
    {
        /// <summary>浏览器是否支持 WebAssembly。</summary>
        public bool WebAssembly { get; set; }
        /// <summary>WASM 是否支持 SIMD。</summary>
        public bool Simd { get; set; }
        /// <summary>页面是否处于跨源隔离（COOP/COEP）状态。</summary>
        public bool CrossOriginIsolated { get; set; }
        /// <summary>是否可使用 SharedArrayBuffer（多线程构建的前提）。</summary>
        public bool SharedArrayBuffer { get; set; }
        /// <summary>设备内存估算值（GB）；浏览器未提供时为 null。</summary>
        public int? DeviceMemory { get; set; }
        /// <summary>逻辑 CPU 核心数，默认按 4 处理。</summary>
        public int HardwareConcurrency { get; set; } = 4;
    }

    /// <summary>引擎的一个网络（NNUE）变体配置。</summary>
    public sealed class EngineVariant
    {
        /// <summary>该变体下各构建类型的产物地址表。</summary>
        public Dictionary<BuildName, BuildAssets>? Builds { get; set; }
        /// <summary>NNUE 网络文件地址。</summary>
        public string? NetUrl { get; set; }
        /// <summary>NNUE 网络文件的 SHA-256 校验值（可选）。</summary>
        public string? NetSha256 { get; set; }
    }

    /// <summary>引擎初始化选项：构建选择、网络变体、线程/置换表与各类回调。</summary>
    public sealed class EngineOptions
    {
        /// <summary>构建选择："auto" 自动探测，或 <see cref="BuildName"/> 名称。</summary>
        public string Build { get; set; } = "auto";
        /// <summary>各构建类型的产物地址表（缺省由内置资源清单提供）。</summary>
        public Dictionary<BuildName, BuildAssets>? Builds { get; set; }
        /// <summary>可用网络变体表，键为变体名。</summary>
        public Dictionary<string, EngineVariant>? Variants { get; set; }
        /// <summary>选用的网络变体名，默认 "default"。</summary>
        public string Variant { get; set; } = "default";
        /// <summary>直接指定 JS 产物地址，覆盖构建表解析结果。</summary>
        public string? JsUrl { get; set; }
        /// <summary>直接指定 WASM 产物地址，覆盖构建表解析结果。</summary>
        public string? WasmUrl { get; set; }
        /// <summary>直接指定 NNUE 网络地址，覆盖变体配置。</summary>
        public string? NetUrl { get; set; }
        /// <summary>直接指定 NNUE 网络 SHA-256 校验值。</summary>
        public string? NetSha256 { get; set; }
        /// <summary>是否把下载的网络文件写入 Cache Storage 以便复用。</summary>
        public bool CacheNet { get; set; } = true;
        /// <summary>自定义 Worker 脚本地址（可选）。</summary>
        public string? WorkerUrl { get; set; }
        /// <summary>USI 线程数；null 表示由引擎/环境自动决定。</summary>
        public int? Threads { get; set; }
        /// <summary>USI 置换表大小（MB）；null 表示使用引擎默认值。</summary>
        public int? HashMB { get; set; }
        /// <summary>搜索返回的主变路数（MultiPV），默认 1。</summary>
        public int MultiPV { get; set; } = 1;
        /// <summary>是否校验网络文件的 SHA-256。</summary>
        public bool VerifyNet { get; set; } = true;
        /// <summary>是否输出调试日志。</summary>
        public bool Debug { get; set; }
        /// <summary>收到完整 info 行解析结果时的回调。</summary>
        public Action<AnalysisInfo>? OnInfo { get; set; }
        /// <summary>收到引擎原始输出行时的回调。</summary>
        public Action<string>? OnLine { get; set; }
        /// <summary>NNUE 网络下载进度回调。</summary>
        public Action<NetProgress>? OnNetProgress { get; set; }
    }

    /// <summary>一次搜索（go）请求的参数集合。</summary>
    public sealed class GoParams
    {
        /// <summary>起始局面 FEN。</summary>
        public string Fen { get; set; } = string.Empty;
        /// <summary>从起始局面起依次执行的着法序列（可选）。</summary>
        public List<Move>? Moves { get; set; }
        /// <summary>限制搜索深度（层数，可选）。</summary>
        public int? Depth { get; set; }
        /// <summary>限制搜索时间（毫秒，可选）。</summary>
        public int? Movetime { get; set; }
        /// <summary>限制搜索节点数（可选）。</summary>
        public int? Nodes { get; set; }
        /// <summary>是否无限搜索，直到外部中止。</summary>
        public bool Infinite { get; set; }
        /// <summary>本次搜索的主变路数（可选，覆盖初始化选项）。</summary>
        public int? MultiPV { get; set; }
        /// <summary>只在这些根着法中搜索（可选）。</summary>
        public List<Move>? SearchMoves { get; set; }
        /// <summary>用于取消本次搜索的令牌。</summary>
        public System.Threading.CancellationToken CancellationToken { get; set; }
    }

    //在棋类引擎分析中，“厘兵分”通常指以 “厘兵” 为单位的局面评分。
    //定义：100 厘兵 = 1 个兵的价值。它是引擎用来量化局面优劣的精细单位。
    //视角：评分通常是 “走子方视角”。正数表示轮到走棋的一方占优，负数表示劣势。
    //用途：用于计算机辅助复盘，能比“均势/优势”更精确地排序局面或区分着法质量。
    /// <summary>引擎评分类型；数值与 engine.worker.js 中的 score.type 映射一致。</summary>
    public enum ScoreType
    {
        /// <summary>厘兵分评分（cp）。</summary>
        Cp = 0,
        /// <summary>将杀步数评分（mate）。</summary>
        Mate = 1,
    }

    /// <summary>评分边界；数值与 engine.worker.js 中的 score.bound 映射一致。</summary>
    public enum ScoreBound
    {
        /// <summary>下界（lowerbound）。</summary>
        Lower = 0,
        /// <summary>上界（upperbound）。</summary>
        Upper = 1,
    }

    /// <summary>引擎返回的评分信息（cp 为厘兵分，mate 为将杀步数）。</summary>
    public sealed class ScoreInfo
    {
        /// <summary>评分类型。</summary>
        public ScoreType Type { get; set; } = ScoreType.Cp;
        /// <summary>评分数值。</summary>
        public int Value { get; set; }
        /// <summary>评分边界（下界 / 上界），完整搜索时为 null。</summary>
        public ScoreBound? Bound { get; set; }
    }

    /// <summary>一行引擎 "info" 输出的解析结果。</summary>
    public sealed class AnalysisInfo
    {
        /// <summary>当前搜索深度。</summary>
        public int? Depth { get; set; }
        /// <summary>选择性搜索深度。</summary>
        public int? Seldepth { get; set; }
        /// <summary>本条 info 对应的主变序号（从 1 开始）。</summary>
        public int? Multipv { get; set; }
        /// <summary>局面评分。</summary>
        public ScoreInfo? Score { get; set; }
        /// <summary>胜/和/负概率估算（千分比）。</summary>
        public int[]? Wdl { get; set; }
        /// <summary>已搜索节点数。</summary>
        public int? Nodes { get; set; }
        /// <summary>每秒搜索节点数。</summary>
        public int? Nps { get; set; }
        /// <summary>置换表使用率（千分比）。</summary>
        public int? Hashfull { get; set; }
        /// <summary>残局库命中次数。</summary>
        public int? Tbhits { get; set; }
        /// <summary>已消耗搜索时间（毫秒）。</summary>
        public int? Time { get; set; }
        /// <summary>主变着法序列。</summary>
        public List<Move>? Pv { get; set; }
        /// <summary>当前正在搜索的根着法。</summary>
        public Move? Currmove { get; set; }
        /// <summary>当前根着法的序号。</summary>
        public int? Currmovenumber { get; set; }
        /// <summary>引擎输出的字符串信息。</summary>
        public string? String { get; set; }
        /// <summary>原始 info 输出行文本。</summary>
        public string Raw { get; set; } = string.Empty;
    }

    /// <summary>一次搜索结束后的汇总结果。</summary>
    public sealed class SearchResult
    {
        /// <summary>最佳着法；引擎返回 "(none)" 或没有合法着法时为 null。</summary>
        public Move? Bestmove { get; set; }
        /// <summary>引擎建议的下一手 ponder 着法（可选）。</summary>
        public Move? Ponder { get; set; }
        /// <summary>本次搜索收集到的全部 info 记录。</summary>
        public List<AnalysisInfo> Info { get; set; } = new List<AnalysisInfo>();
        /// <summary>最后一条 info 记录（通常信息最完整）。</summary>
        public AnalysisInfo? LastInfo { get; set; }
        /// <summary>搜索耗时（毫秒）。</summary>
        public long ElapsedMs { get; set; }
    }

    /// <summary>进行中搜索的句柄：实时进度流、最终结果任务与中止方法。</summary>
    public sealed class SearchHandle
    {
        /// <summary>引擎实时产出的 info 更新流。</summary>
        public System.Threading.Channels.ChannelReader<AnalysisInfo> Updates { get; set; } = null!;
        /// <summary>等待搜索结束并返回汇总结果的任务。</summary>
        public System.Threading.Tasks.Task<SearchResult> Result { get; set; } = null!;
        /// <summary>中止当前搜索的动作。</summary>
        public Action Stop { get; set; } = null!;
    }

    /// <summary>引擎完成初始化（isready）后回报的运行参数。</summary>
    public sealed class ReadyInfo
    {
        /// <summary>实际启用的构建类型。</summary>
        public BuildName Build { get; set; }
        /// <summary>实际启用的 USI 线程数。</summary>
        public int Threads { get; set; }
        /// <summary>实际启用的置换表大小（MB）。</summary>
        public int HashMB { get; set; }
        /// <summary>已加载的 NNUE 网络文件字节数。</summary>
        public long NetBytes { get; set; }
        /// <summary>NNUE 网络是否来自本地缓存。</summary>
        public bool NetCached { get; set; }
    }

    /// <summary>NNUE 网络文件下载进度。</summary>
    public sealed class NetProgress
    {
        /// <summary>已下载字节数。</summary>
        public long Loaded { get; set; }
        /// <summary>文件总字节数；未知时为 0。</summary>
        public long Total { get; set; }
        /// <summary>是否命中缓存；未知时为 null。</summary>
        public bool? Cached { get; set; }
    }
}
