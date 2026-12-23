using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 外部 Web Worker 项目的主线程接口。C# 不负责创建 Worker 工程，只约定通信协议。
    /// <para>[JSImport] 映射到 KFramework.TSEngine/src/csharp_worker_bridge.ts 编译出的 "csharp_worker_bridge" 模块。</para>
    /// <para>主线程 C# → Worker：{ id, method, payload }；响应 { id, ok: true, result } 或 { id, ok: false, error }。</para>
    /// <para>Worker → 主线程 C#：{ type: 'call', id, method, payload } 经 <see cref="Invoke"/> 调已注册方法，结果按同一响应形状回传。</para>
    /// <para>Worker 主动推送：{ type: 'event', name, payload }，由 <see cref="OnEvent"/> 转到 <see cref="Message"/>。</para>
    /// <para>[JSImport] 是 C# 调 JS，[JSExport] 是 JS 调 C#；payload / result 约定为 JSON 字符串。</para>
    /// </summary>
    public static partial class JSBind_Worker
    {
        /// <summary>主线程 C# 暴露给 Worker 的方法表；只有注册过的 method 才能被 <see cref="Invoke"/> 调到。</summary>
        private static readonly Dictionary<string, Func<string, string>> _handlers = new(StringComparer.Ordinal);

        /// <summary>Worker 主动推送的事件：name 为事件名，payload 为 JSON 字符串。</summary>
        public static event Action<string, string>? Message;

        /// <summary>
        /// 创建并持有模块 Worker。workerUrl 可为绝对 URL；相对路径由主线程走 import map 解析，
        /// 因此外部 Worker 入口需能被页面 import map 或 resolveModuleUrl 找到。
        /// </summary>
        [JSImport("init", "csharp_worker_bridge")]
        public static partial void Init(string workerUrl);

        /// <summary>
        /// 向 Worker 发起一次调用，返回 Worker 的 result 字符串；失败或超时抛出 JSException。
        /// Worker 侧按 method 分发，并原样回传 id。
        /// </summary>
        [JSImport("callAsync", "csharp_worker_bridge")]
        public static partial Task<string> CallAsync(string method, string payload, int timeoutMs = 60000);

        /// <summary>终止 Worker 并拒绝所有未完成请求。</summary>
        [JSImport("terminate", "csharp_worker_bridge")]
        public static partial void Terminate();

        /// <summary>Worker 是否已创建。</summary>
        [JSImport("isReady", "csharp_worker_bridge")]
        public static partial bool IsReady();

        /// <summary>注册一个可供 Worker 调用的 C# 方法；handler 收 JSON 字符串、返回 JSON 字符串。</summary>
        public static void Register(string method, Func<string, string> handler)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(method);
            ArgumentNullException.ThrowIfNull(handler);
            _handlers[method] = handler;
        }

        /// <summary>注销已注册的方法。</summary>
        public static bool Unregister(string method)
        {
            return _handlers.Remove(method);
        }

        /// <summary>
        /// 供 csharp_worker_bridge 把 Worker 的 call 消息调到主线程 C# 方法。
        /// 先从 <see cref="_handlers"/> 按 method 查找，再同步执行；异常由 JS 侧转成 error 回传 Worker。
        /// </summary>
        [JSExport]
        public static string Invoke(string method, string payload)
        {
            if (!_handlers.TryGetValue(method, out Func<string, string>? handler))
                throw new InvalidOperationException($"未注册的 Worker 调用: {method}");
            return handler(payload);
        }

        /// <summary>供 csharp_worker_bridge 把 Worker 主动事件推回 C#。</summary>
        [JSExport]
        public static void OnEvent(string name, string payload)
        {
            Message?.Invoke(name, payload);
        }
    }
}
