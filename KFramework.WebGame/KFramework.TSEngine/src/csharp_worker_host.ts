// 通用 C# Worker 入口（src/csharp_worker_host.ts）：在 module Worker 中启动独立的 .NET WASM 运行时，复用主应用已有的
// _framework/dotnet.js 与本地程序集。上层 C# 不需要写任何 [JSImport]/[JSExport]：
//   - C# 侧用 [ModuleInitializer] 调 JSBind_WorkerHost.Register(eventId, handler) 注册处理器；
//   - 事件经 JSBind_WorkerHost.PostEvent → csharp_worker_host_postEvent 模块（src/csharp_worker_host_postEvent.ts）推回主线程。
// 本脚本只做协议转发：按 eventId 把请求交给框架 KFramework.MonoGame.JSBind_WorkerHost.Invoke(eventId, payload)。
//
// 通信协议见 KFramework.MonoGame/JSBind/JSBind_Worker.cs（主线程侧）：
//   主线程 → Worker：{ id, eventId, payload }（JSON 字符串）
//     全部 eventId 交框架 JSBind_WorkerHost.Invoke 分发；回 { id, ok, result/error }（JSON 字符串）。
//   Worker → 主线程：{ type: 'event', name, payload } → csharp_worker_bridge 转 OnEvent → Message。

import { dotnet } from '../_framework/dotnet.js';

interface WorkerHost {
    Invoke: (eventId: string, payload: string) => string;
}

interface WorkerRequest {
    id: number;
    eventId: string;
    payload: string;
}

interface WorkerReply {
    id: number;
    ok: boolean;
    result?: string;
    error?: string;
}

interface WorkerScope {
    onmessage: ((event: MessageEvent<unknown>) => void) | null;
    postMessage: (message: unknown) => void;
}

const workerGlobal = self as unknown as WorkerScope;

/** 运行时就绪后的消息分发器；就绪前到达的请求先入队。 */
let dispatch: ((msg: WorkerRequest) => void) | null = null;
const pendingRequests: WorkerRequest[] = [];

/** 成功响应结构：{ id, ok: true, result }。 */
function replyOk(id: number, result: string): WorkerReply {
    return { id, ok: true, result };
}

/** 失败响应结构：{ id, ok: false, error }。 */
function replyError(id: number, error: string): WorkerReply {
    return { id, ok: false, error };
}

/** 发送消息：对象结构统一 JSON.stringify 后 postMessage。 */
function send(message: WorkerReply): void {
    workerGlobal.postMessage(JSON.stringify(message));
}

/** 接收消息：兼容 JSON 字符串与已解析对象。 */
function parseRequest(data: unknown): WorkerRequest | null {
    const msg = (typeof data === 'string' ? JSON.parse(data) : data) as WorkerRequest | null;
    if (!msg || typeof msg.eventId !== 'string') return null;
    return msg;
}

workerGlobal.onmessage = (event: MessageEvent<unknown>) => {
    const msg = parseRequest(event.data);
    if (!msg) return;
    if (dispatch) dispatch(msg);
    else pendingRequests.push(msg);
};

const { getAssemblyExports, getConfig } = await dotnet.create();
const config = getConfig();

// 加载 app 程序集（触发其模块初始化器注册 Worker 方法）→ 取框架 JSBind_WorkerHost。
// 不在顶层静态导入 csharp_js_export：Worker 没有 window，而它依赖主线程模块。
const mainAssemblyName = config.mainAssemblyName;
if (!mainAssemblyName) throw new Error('dotnet config 缺少 mainAssemblyName');
await getAssemblyExports(mainAssemblyName);
const monoExports = (await getAssemblyExports('KFramework.MonoGame')) as {
    KFramework?: { MonoGame?: { JSBind_WorkerHost?: WorkerHost } };
} | null;
const frameworkHost = monoExports?.KFramework?.MonoGame?.JSBind_WorkerHost;

dispatch = (msg: WorkerRequest): void => {
    if (!frameworkHost || typeof frameworkHost.Invoke !== 'function') {
        send(replyError(msg.id, '未找到框架 Worker 入口（JSBind_WorkerHost）'));
        return;
    }
    try {
        send(replyOk(msg.id, frameworkHost.Invoke(msg.eventId, msg.payload)));
    } catch (e) {
        send(replyError(msg.id, String(e)));
    }
};

for (const msg of pendingRequests.splice(0)) dispatch(msg);
