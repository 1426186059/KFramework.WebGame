using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    /// <summary>
    /// Worker 侧 C# 的框架统一入口：主线程调用到达时经 [JSExport] <see cref="OnJSWorkEvent"/> 转成
    /// <see cref="JSWorkEvent"/> 事件；上层 Worker 逻辑订阅该事件按 eventId 分发，
    /// 处理结果与主动事件都用 <see cref="PostEvent"/> 推回主线程，不必自己写 [JSImport] / [JSExport]。
    /// <para>通用 Worker 入口脚本通过 getAssemblyExports('KFramework.MonoGame') 找到本类并调用 OnJSWorkEvent。</para>
    /// <para>[JSImport] 映射到框架 JS 模块 src/csharp_worker_host_postEvent.ts（主线程由 main.ts 经
    /// setModuleImports('csharp_worker_host_postEvent', ...) 注册；Worker 侧由 csharp_worker_host.ts 注册）。</para>
    /// </summary>
    public static partial class JSBind_WorkerHost
    {
        /// <summary>
        /// Worker 收到主线程调用时触发的事件：workerId 为来源 Worker 句柄（来自请求的 workerId），
        /// eventId 为请求 ID，payload 为 JSON 字符串。
        /// </summary>
        public static event Action<int, string, string>? JSWorkEvent;

        /// <summary>供通用 Worker 脚本经 [JSExport] 调用：把主线程调用转成 <see cref="JSWorkEvent"/> 事件。</summary>
        [JSExport]
        private static void OnJSWorkEvent(int workerId, string eventId, string payload)
        {
            JSWorkEvent?.Invoke(workerId, eventId, payload);
        }

        /// <summary>宿主提供的 postEvent 实现（JS 侧转为 JSON 事件发回主线程）。</summary>
        [JSImport("postEvent", "csharp_worker_host_postEvent")]
        public static partial void PostEvent(string eventId, string payload);
    }
}
