using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 外部 Web Worker 项目的通用主线程接口。C# 不负责创建 Worker 工程，只约定通信协议；
    /// 可创建/销毁多个 Worker，每个 Worker 用整数句柄区分。
    /// <para>[JSImport] 映射到 KFramework.TSEngine/src/csharp_worker_bridge.ts 编译出的 "csharp_worker_bridge" 模块。</para>
    /// <para>主线程 C# → Worker：{ id, eventId, payload }；响应 { id, ok: true, result } 或 { id, ok: false, error }。</para>
    /// <para>Worker 主动推送：{ type: 'event', name, payload }，由 <see cref="OnEvent"/> 转到 <see cref="Message"/>。</para>
    /// <para>[JSImport] 是 C# 调 JS，[JSExport] 是 JS 调 C#；payload / result 约定为 JSON 字符串。</para>
    /// </summary>
    public static partial class JSBind_Worker
    {
        /// <summary>Worker 主动推送的事件：workerId 为来源 Worker 句柄，name 为事件名，payload 为 JSON 字符串。</summary>
        public static event Action<int, string, string>? Message;

        /// <summary>
        /// 创建一个模块 Worker 并返回其句柄（从 1 开始）；可创建多个 Worker，各自独立。
        /// workerUrl 可为绝对 URL 或相对当前模块解析的路径。
        /// </summary>
        [JSImport("createWorker", "csharp_worker_bridge")]
        public static partial int Create(string workerUrl);

        /// <summary>
        /// 销毁指定句柄的 Worker：终止线程并拒绝该 Worker 全部未完成调用。
        /// </summary>
        [JSImport("destroyWorker", "csharp_worker_bridge")]
        public static partial void Destroy(int workerId);

        /// <summary>
        /// 向指定 Worker 发起一次调用，返回 Worker 的 result 字符串；失败或超时抛出 JSException。
        /// Worker 侧按 eventId 分发，并原样回传 id。
        /// </summary>
        [JSImport("callAsync", "csharp_worker_bridge")]
        public static partial Task<string> CallAsync(int workerId, string eventId, string payload, int timeoutMs = 60000);

        /// <summary>指定句柄的 Worker 是否存活。</summary>
        [JSImport("isReady", "csharp_worker_bridge")]
        public static partial bool IsReady(int workerId);

        /// <summary>供 csharp_worker_bridge 把 Worker 主动事件推回 C#（带来源 Worker 句柄）。</summary>
        [JSExport]
        public static void OnEvent(int workerId, string name, string payload)
        {
            Message?.Invoke(workerId, name, payload);
        }
    }
}
