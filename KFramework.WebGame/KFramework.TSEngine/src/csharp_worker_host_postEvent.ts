// 【依赖 C#】C# 侧 KFramework.MonoGame.JSBind_WorkerHost 的 [JSImport("postEvent", "csharp_worker_host_postEvent")]
// 宿主实现；由 src/csharp_js_import.ts 在 registerCSharpJsImports 里注册（与其他引擎模块一致）。
//
// 该模块同时供 Worker 内 C# 使用：Worker 是独立 JS 域，不会执行 main.ts，
// 由 csharp_worker_host.ts 在初始化时动态 import 后 setModuleImports('csharp_worker_host_postEvent', ...) 注册
// （模块 URL 由主线程 resolveModuleUrl 预解析，避免指纹化部署下明文路径 404）。
//
// 事件统一按协议 { type: 'event', eventId, payload } 序列化成 JSON 字符串 postMessage 回主线程；
// 主线程 csharp_worker_bridge.ts 再按来源 Worker 句柄转交 KFramework.MonoGame.JSBind_Worker.OnJSWorkEvent。

interface WorkerEvent {
    type: 'event';
    eventId: string;
    payload: string;
}

interface WorkerScope {
    postMessage: (message: unknown) => void;
}

/** 向主线程推送 Worker 事件：eventId 为事件名，payload 为 JSON 字符串。 */
export function postEvent(eventId: string, payload: string): void {
    const message: WorkerEvent = { type: 'event', eventId, payload };
    const scope = self as unknown as WorkerScope;
    scope.postMessage(JSON.stringify(message));
}
