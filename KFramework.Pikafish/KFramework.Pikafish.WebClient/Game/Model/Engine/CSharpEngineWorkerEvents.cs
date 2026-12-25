namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// C# 引擎 Worker 协议的事件名常量：请求 eventId（主线程 → Worker，CallAsync ↔ Register）
    /// 与 Worker → 主线程的事件名（PostEvent ↔ JSWorkEvent）统一在此定义，
    /// 代码中一律引用常量，便于按引用追踪生产与消费两端。
    /// </summary>
    internal static class CSharpEngineWorkerEvents
    {
        // ---- 主线程 → Worker：JSBind_Worker.CallAsync 的 eventId，由 JSBind_WorkerHost.JSWorkEvent 按 eventId 分发 ----
        // Init/Go 处理完以同名事件（Init/Go）推回结果；fetchNet 不推应答事件，校验失败与完成都走 fetchDone。
        public const string FetchNet = "fetchNet";
        public const string Init = "Init";
        public const string Go = "Go";

        // ---- Worker → 主线程：PostEvent 的事件名（JSBind_WorkerHost.PostEvent ↔ JSWorkEvent） ----
        public const string FetchDone = "fetchDone";
        public const string NetProgress = "netProgress";
        public const string Info = "info";

        // ---- 桥接层错误事件：csharp_worker_bridge 在 worker.onerror / Worker 不存在时推送 ----
        public const string WorkerError = "workerError";
    }
}
