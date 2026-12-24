using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 外部 Web Worker 项目的通用主线程接口。C# 不负责创建 Worker 工程，只约定通信协议；
    /// 可创建/销毁多个 Worker，每个 Worker 用整数句柄区分。
    /// <para>[JSImport] 映射到 KFramework.TSEngine/src/csharp_worker_bridge.ts 编译出的 "csharp_worker_bridge" 模块。</para>
    /// <para>主线程 → Worker：{ eventId, payload }（JSON 字符串）。</para>
    /// <para>Worker → 主线程：全部为事件 { type: 'event', eventId, payload }，统一经 <see cref="OnEvent"/> 转到 <see cref="Message"/>；
    /// 调用的应答也走事件：name = 请求 eventId，payload 为 JSON 结果字符串（失败为 { ok:false, code, message }）。</para>
    /// <para>[JSImport] 是 C# 调 JS，[JSExport] 是 JS 调 C#；payload / result 约定为 JSON 字符串。</para>
    /// </summary>
    public static partial class JSBind_Worker
    {
        /// <summary>Worker 推送的事件（含调用应答）：workerId 为来源 Worker 句柄，eventId 为事件名，payload 为 JSON 字符串。</summary>
        public static event Action<int, string, string>? Message;

        /// <summary>
        /// 创建一个模块 Worker 并返回其句柄（从 1 开始）；可创建多个 Worker，各自独立。
        /// workerUrl 可为绝对 URL 或相对当前模块解析的路径。
        /// </summary>
        [JSImport("createWorker", "csharp_worker_bridge")]
        public static partial int Create(string workerUrl);

        /// <summary>
        /// 销毁指定句柄的 Worker：终止线程并从句柄表移除。
        /// </summary>
        [JSImport("destroyWorker", "csharp_worker_bridge")]
        public static partial void Destroy(int workerId);

        /// <summary>
        /// 向指定 Worker 发送一次调用（无返回值、不等待应答）；Worker 处理结果以 name = eventId 的事件经
        /// <see cref="Message"/> 推回，失败体现在事件 payload 的 ok:false。
        /// Worker 侧按 eventId 分发到注册的处理器。
        /// </summary>
        [JSImport("callAsync", "csharp_worker_bridge")]
        public static partial void CallAsync(int workerId, string eventId, string payload);

        /// <summary>指定句柄的 Worker 是否存活。</summary>
        [JSImport("isReady", "csharp_worker_bridge")]
        public static partial bool IsReady(int workerId);

        /// <summary>供 csharp_worker_bridge 把 Worker 事件（含调用应答）推回 C#（带来源 Worker 句柄）。</summary>
        [JSExport]
        private static void OnEvent(int workerId, string eventId, string payload)
        {
            Message?.Invoke(workerId, eventId, payload);
        }
    }
}
