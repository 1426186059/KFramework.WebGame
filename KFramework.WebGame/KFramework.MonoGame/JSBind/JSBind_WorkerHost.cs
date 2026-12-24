using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    /// <summary>
    /// Worker 侧 C# 的框架统一入口：上层 Worker 逻辑只需用 <see cref="Register"/> 注册
    /// “eventId → (JSON payload → 处理逻辑)” 处理器，处理结果与主动事件都用 <see cref="PostEvent"/> 推回主线程，
    /// 不必自己写 [JSImport] / [JSExport]。
    /// <para>通用 Worker 入口脚本通过 getAssemblyExports('KFramework.MonoGame') 找到本类，
    /// 经 [JSExport] <see cref="Invoke"/> 按 eventId 分发。</para>
    /// <para>[JSImport] 映射到框架 JS 模块 src/csharp_worker_host_postEvent.ts（主线程由 main.ts 经
    /// setModuleImports('csharp_worker_host_postEvent', ...) 注册；Worker 侧由 csharp_worker_host.ts 注册）。</para>
    /// </summary>
    public static partial class JSBind_WorkerHost
    {
        /// <summary>Worker 侧处理器表：注册过的 eventId → 处理器。</summary>
        private static readonly Dictionary<string, Action<string>> _handlers = new(StringComparer.Ordinal);

        /// <summary>注册一个供主线程调用的 Worker 方法；handler 收 JSON 字符串，结果自行用 <see cref="PostEvent"/> 推回主线程。</summary>
        public static void Register(string eventId, Action<string> handler)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(eventId);
            ArgumentNullException.ThrowIfNull(handler);
            _handlers[eventId] = handler;
        }

        /// <summary>注销已注册的 Worker 方法。</summary>
        public static bool Unregister(string eventId)
        {
            return _handlers.Remove(eventId);
        }

        /// <summary>指定 eventId 是否已注册。</summary>
        public static bool Contains(string eventId)
        {
            return _handlers.ContainsKey(eventId);
        }

        /// <summary>
        /// 供通用 Worker 脚本经 [JSExport] 调用：按 eventId 找到已注册处理器并执行。
        /// 未注册时抛异常给 JS 侧（触发 Worker 错误事件）。
        /// </summary>
        [JSExport]
        private static void Invoke(string eventId, string payload)
        {
            if (!_handlers.TryGetValue(eventId, out Action<string>? handler))
                throw new InvalidOperationException($"未注册的 Worker 方法: {eventId}");
            handler(payload);
        }

        /// <summary>宿主提供的 postEvent 实现（JS 侧转为 JSON 事件发回主线程）。</summary>
        [JSImport("postEvent", "csharp_worker_host_postEvent")]
        public static partial void PostEvent(string eventId, string payload);
    }
}
