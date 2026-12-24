// 通用 C# Worker 入口（src/csharp_worker_host.ts）：在 module Worker 中启动独立的 .NET WASM 运行时，复用主应用已有的
// _framework/dotnet.js 与本地程序集。上层 C# 不需要写任何 [JSImport]/[JSExport]：
//   - C# 侧用 [ModuleInitializer] 调 JSBind_WorkerHost.Register(eventId, handler) 注册处理器；
//   - 事件经 JSBind_WorkerHost.PostEvent → csharp_worker_host_postEvent 模块（src/csharp_worker_host_postEvent.ts）推回主线程。
// 本脚本只做协议转发：按 eventId 把请求交给框架 KFramework.MonoGame.JSBind_WorkerHost.Invoke(eventId, payload)，
// 并把处理结果（或异常）统一包装成事件推回主线程。
//
// 通信协议见 KFramework.MonoGame/JSBind/JSBind_Worker.cs（主线程侧）：
//   主线程 → Worker：{ eventId, payload }（JSON 字符串）
//   Worker → 主线程：统一为 { type: 'event', eventId, payload }：
//     - 调用应答：name = 请求 eventId，payload = Invoke 返回的 JSON 字符串（异常时为 { ok:false, code, message }）
//     - 主动推送：PostEvent 的 name/payload
//   csharp_worker_bridge 把所有消息统一转 OnEvent → Message。
import { dotnet } from '../_framework/dotnet.js';
const workerGlobal = self;
/** 运行时就绪后的消息分发器；就绪前到达的请求先入队。 */
let dispatch = null;
const pendingRequests = [];
/** 发送事件：统一 { type: 'event', eventId, payload } 结构 JSON.stringify 后 postMessage。 */
function postEvent(eventId, payload) {
    const message = { type: 'event', eventId, payload };
    workerGlobal.postMessage(JSON.stringify(message));
}
/** 处理器异常时的应答载荷：与 C# 侧结果 JSON 约定一致（ok:false + code/message）。 */
function errorPayload(message) {
    return JSON.stringify({ ok: false, code: 'WorkerError', message });
}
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
// 加载 app 程序集（触发其模块初始化器注册 Worker 方法）→ 取框架 JSBind_WorkerHost。
// 不在顶层静态导入 csharp_js_export：Worker 没有 window，而它依赖主线程模块。
const { getAssemblyExports, getConfig } = await dotnet.create();
const mainAssemblyName = getConfig().mainAssemblyName;
if (!mainAssemblyName)
    throw new Error('dotnet config 缺少 mainAssemblyName');
await getAssemblyExports(mainAssemblyName);
const monoExports = (await getAssemblyExports('KFramework.MonoGame'));
const JSBind_WorkerHost = monoExports?.KFramework?.MonoGame?.JSBind_WorkerHost;
dispatch = (msg) => {
    if (!JSBind_WorkerHost || typeof JSBind_WorkerHost.Invoke !== 'function') {
        postEvent(msg.eventId, errorPayload('未找到框架 Worker 入口（JSBind_WorkerHost）'));
        return;
    }
    try {
        postEvent(msg.eventId, JSBind_WorkerHost.Invoke(msg.eventId, msg.payload));
    }
    catch (e) {
        postEvent(msg.eventId, errorPayload(String(e)));
    }
};
for (const msg of pendingRequests.splice(0))
    dispatch(msg);
