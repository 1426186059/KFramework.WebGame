namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// C# 引擎 Worker 协议的事件名常量：请求 eventId（主线程 → Worker，CallAsync ↔ Register）
    /// 与 Worker → 主线程的事件名（PostEvent / 调用应答 ↔ Message）统一在此定义，
    /// 代码中一律引用常量，便于按引用追踪生产与消费两端。
    /// </summary>
    internal static class CSharpEngineWorkerEvents
    {
        // ---- 主线程 → Worker：JSBind_Worker.CallAsync 的 eventId，对应 JSBind_WorkerHost.Register ----
        // 调用应答事件名 = 请求 eventId（Worker 入口把处理器返回值按 name = eventId 推回主线程）。
        public const string FetchNet = "fetchNet";
        public const string Init = "Init";
        public const string Go = "Go";

        // ---- Worker → 主线程：主动推送事件名（JSBind_WorkerHost.PostEvent ↔ Message） ----
        public const string FetchDone = "fetchDone";
        public const string NetProgress = "netProgress";
        public const string Info = "info";

        // ---- 桥接层错误事件：csharp_worker_bridge 在 worker.onerror / Worker 不存在时推送 ----
        public const string WorkerError = "workerError";
    }
}
