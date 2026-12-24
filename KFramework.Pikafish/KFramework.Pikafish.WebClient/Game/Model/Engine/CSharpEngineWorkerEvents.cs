namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// C# 引擎 Worker 协议的事件 ID 常量：请求 eventId（主线程 → Worker，CallAsync ↔ Register）
    /// 与主动推送事件名（Worker → 主线程，PostEvent ↔ Message）统一在此定义，
    /// 代码中一律引用常量，便于按引用追踪生产与消费两端。
    /// </summary>
    internal static class CSharpEngineWorkerEvents
    {
        // ---- 主线程 → Worker：JSBind_Worker.CallAsync 的 eventId，对应 JSBind_WorkerHost.Register ----
        public const string FetchNet = "fetchNet";
        public const string Init = "Init";
        public const string Go = "Go";

        // ---- Worker → 主线程：JSBind_WorkerHost.PostEvent 的事件名，对应 JSBind_Worker.Message ----
        public const string FetchDone = "fetchDone";
        public const string NetProgress = "netProgress";
        public const string Info = "info";
    }
}
