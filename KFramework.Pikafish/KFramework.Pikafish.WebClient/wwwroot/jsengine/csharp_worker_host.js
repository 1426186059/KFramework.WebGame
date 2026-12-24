// 通用 C# Worker 入口（src/csharp_worker_host.ts）：在 module Worker 中启动独立的 .NET WASM 运行时，复用主应用已有的
// _framework/dotnet.js 与本地程序集。上层 C# 不需要写任何 [JSImport]/[JSExport]：
//   - C# 侧用 [ModuleInitializer] 调 JSBind_WorkerHost.Register(eventId, handler) 注册处理器；
//   - 处理结果与主动事件都由 C# 侧经 JSBind_WorkerHost.PostEvent → csharp_worker_host_postEvent 模块推回主线程。
// 本脚本只做协议转发：按 eventId 把请求交给框架 KFramework.MonoGame.JSBind_WorkerHost.Invoke(eventId, payload)。
//
// 通信协议见 KFramework.MonoGame/JSBind/JSBind_Worker.cs（主线程侧）：
//   主线程 → Worker：{ eventId, payload }（JSON 字符串）
//   Worker → 主线程：统一为 { type: 'event', eventId, payload }（C# 侧 PostEvent 推送）
//   csharp_worker_bridge 把所有消息统一转 OnEvent → Message。
import { dotnet } from '../_framework/dotnet.js';
import { postEvent } from './csharp_worker_host_postEvent.js';
const workerGlobal = self;
/** 运行时就绪后的消息分发器；就绪前到达的请求先入队。 */
let dispatch = null;
const pendingRequests = [];
/** 接收消息：兼容 JSON 字符串与已解析对象。 */
function parseRequest(data) {
    const msg = (typeof data === 'string' ? JSON.parse(data) : data);
    if (!msg || typeof msg.eventId !== 'string')
        return null;
    return { eventId: msg.eventId, payload: typeof msg.payload === 'string' ? msg.payload : '' };
}
workerGlobal.onmessage = (event) => {
    const msg = parseRequest(event.data);
    if (!msg)
        return;
    if (dispatch)
        dispatch(msg);
    else
        pendingRequests.push(msg);
};
// 注册 Worker 内 C# [JSImport] 用到的 postEvent 模块 → 加载 app 程序集（触发模块初始化器注册 Worker 方法）→ 取框架 JSBind_WorkerHost。
// 不在顶层静态导入 csharp_js_export：Worker 没有 window，而它依赖主线程模块。
const { setModuleImports, getAssemblyExports, getConfig } = await dotnet.create();
setModuleImports('csharp_worker_host_postEvent', { postEvent });
const mainAssemblyName = getConfig().mainAssemblyName;
if (!mainAssemblyName)
    throw new Error('dotnet config 缺少 mainAssemblyName');
await getAssemblyExports(mainAssemblyName);
const monoExports = (await getAssemblyExports('KFramework.MonoGame'));
const JSBind_WorkerHost = monoExports?.KFramework?.MonoGame?.JSBind_WorkerHost;
dispatch = (msg) => {
    if (!JSBind_WorkerHost)
        throw new Error('未找到框架 Worker 入口（JSBind_WorkerHost）');
    JSBind_WorkerHost.Invoke(msg.eventId, msg.payload);
};
for (const msg of pendingRequests.splice(0))
    dispatch(msg);
