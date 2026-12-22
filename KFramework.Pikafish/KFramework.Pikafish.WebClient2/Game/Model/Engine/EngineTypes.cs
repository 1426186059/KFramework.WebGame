using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2.Game.Model
{
    /// <summary>
    /// 引擎公共数据模型（移植自 pikafish-js/packages/engine/src/types.ts）。
    /// </summary>
    public enum BuildName
    {
        ThreadsSimd,
        SingleSimd,
        SingleNoSimd,
    }

    public enum EngineErrorCode
    {
        UnsupportedEnv,
        BuildUnavailable,
        WorkerError,
        AssetLoadFailed,
        NetSourceInvalid,
        NetLoadFailed,
        NetHashMismatch,
        NetWriteFailed,
        EngineInitFailed,
        EngineCrashed,
        InvalidFen,
        InvalidMove,
        InvalidOption,
        SearchAborted,
        Disposed,
    }

    public sealed class PikafishError : Exception
    {
        public EngineErrorCode Code { get; }

        public PikafishError(string message, EngineErrorCode code) : base(message)
        {
            Code = code;
        }
    }

    public sealed class BuildAssets
    {
        public string Js { get; set; } = string.Empty;
        public string Wasm { get; set; } = string.Empty;
        public string? Label { get; set; }
    }

    public sealed class Capabilities
    {
        public bool WebAssembly { get; set; }
        public bool Simd { get; set; }
        public bool CrossOriginIsolated { get; set; }
        public bool SharedArrayBuffer { get; set; }
        public int? DeviceMemory { get; set; }
        public int HardwareConcurrency { get; set; } = 4;
    }

    public sealed class EngineVariant
    {
        public Dictionary<BuildName, BuildAssets>? Builds { get; set; }
        public string? NetUrl { get; set; }
        public string? NetSha256 { get; set; }
    }

    public sealed class EngineOptions
    {
        public string Build { get; set; } = "auto";
        public Dictionary<BuildName, BuildAssets>? Builds { get; set; }
        public Dictionary<string, EngineVariant>? Variants { get; set; }
        public string Variant { get; set; } = "default";
        public string? JsUrl { get; set; }
        public string? WasmUrl { get; set; }
        public string? NetUrl { get; set; }
        public string? NetSha256 { get; set; }
        public bool CacheNet { get; set; } = true;
        public string? WorkerUrl { get; set; }
        public int? Threads { get; set; }
        public int? HashMB { get; set; }
        public int MultiPV { get; set; } = 1;
        public bool VerifyNet { get; set; } = true;
        public bool Debug { get; set; }
        public Action<AnalysisInfo>? OnInfo { get; set; }
        public Action<string>? OnLine { get; set; }
        public Action<NetProgress>? OnNetProgress { get; set; }
    }

    public sealed class GoParams
    {
        public string Fen { get; set; } = string.Empty;
        public List<string>? Moves { get; set; }
        public int? Depth { get; set; }
        public int? Movetime { get; set; }
        public int? Nodes { get; set; }
        public bool Infinite { get; set; }
        public int? MultiPV { get; set; }
        public List<string>? SearchMoves { get; set; }
        public System.Threading.CancellationToken CancellationToken { get; set; }
    }

    public sealed class ScoreInfo
    {
        public string Type { get; set; } = "cp";
        public int Value { get; set; }
        public string? Bound { get; set; }
    }

    public sealed class AnalysisInfo
    {
        public int? Depth { get; set; }
        public int? Seldepth { get; set; }
        public int? Multipv { get; set; }
        public ScoreInfo? Score { get; set; }
        public int[]? Wdl { get; set; }
        public int? Nodes { get; set; }
        public int? Nps { get; set; }
        public int? Hashfull { get; set; }
        public int? Tbhits { get; set; }
        public int? Time { get; set; }
        public List<string>? Pv { get; set; }
        public string? Currmove { get; set; }
        public int? Currmovenumber { get; set; }
        public string? String { get; set; }
        public string Raw { get; set; } = string.Empty;
    }

    public sealed class SearchResult
    {
        public string Bestmove { get; set; } = string.Empty;
        public string? Ponder { get; set; }
        public List<AnalysisInfo> Info { get; set; } = new List<AnalysisInfo>();
        public AnalysisInfo? LastInfo { get; set; }
        public long ElapsedMs { get; set; }
    }

    public sealed class SearchHandle
    {
        public System.Threading.Channels.ChannelReader<AnalysisInfo> Updates { get; set; } = null!;
        public System.Threading.Tasks.Task<SearchResult> Result { get; set; } = null!;
        public Action Stop { get; set; } = null!;
    }

    public sealed class ReadyInfo
    {
        public BuildName Build { get; set; }
        public int Threads { get; set; }
        public int HashMB { get; set; }
        public long NetBytes { get; set; }
        public bool NetCached { get; set; }
    }

    public sealed class NetProgress
    {
        public long Loaded { get; set; }
        public long Total { get; set; }
        public bool? Cached { get; set; }
    }
}
