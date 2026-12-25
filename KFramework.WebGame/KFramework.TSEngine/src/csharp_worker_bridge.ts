// 【依赖 C#】主线程侧的通用外部 Worker 桥接模块，对应 KFramework.MonoGame.JSBind_Worker 的
// [JSImport("...", "csharp_worker_bridge")]；由 src/csharp_js_import.ts 在 registerCSharpJsImports 里注册。
//
// 本模块不实现 Worker 任务，只负责：创建/销毁/持有多个 Worker、向 Worker 发送请求
// （{ workerId, eventId, payload }），以及把 Worker 发回的全部消息（统一为 { type: 'event', eventId, payload }）
// 转给 C# 的 JSBind_Worker.OnJSWorkEvent（携带来源 Worker 句柄）→ JSWorkEvent 事件。
// Worker 处理结果也由 Worker 侧 C# 用 PostEvent 推回（事件名由业务约定）。
// Worker 入口由通用脚本 src/csharp_worker_host.ts 提供；协议约定见 JSBind_Worker.cs。

import { error, resolveModuleUrl } from './cusotm_func.js';
import { JSBind_Worker } from './csharp_js_export.js';
import { csharpWorkerHandles, CSharpWorkerHandle } from './js_handle.js';

interface WorkerEvent {
    type: 'event';
    eventId: string;
    payload: string;
}

interface WorkerRequest {
    workerId: number;
    eventId: string;
    payload: string;
}

/** Worker 入口脚本：固定为与桥接模块同目录的 csharp_worker_host.js。 */
const WORKER_SCRIPT_URL = './csharp_worker_host.js';

/** Worker 运行时/加载错误事件名，主线程经此把错误细节推给 C#。 */
const WORKER_ERROR_EVENT = 'workerError';

/**
 * Worker 入口内需要动态加载的依赖模块：Worker realm 拿不到页面 import map，
 * 明文相对路径在指纹化发布版会 404，故由主线程用 resolveModuleUrl 预解析成带指纹的真实 URL，
 * 随 init 消息发给 Worker 再动态 import。
 */
const WORKER_MODULES = {
    dotnet: '../_framework/dotnet.js',
    postEvent: './csharp_worker_host_postEvent.js',
    httpFunc: './http_func.js',
} as const;

interface WorkerInitMessage {
    type: 'init';
    modules: Record<keyof typeof WORKER_MODULES, string>;
}

/** 创建一个模块 Worker 并返回其句柄 id；可同时创建多个，互不影响。 */
export function createWorker(): number {
    const worker = new Worker(resolveModuleUrl(WORKER_SCRIPT_URL), { type: 'module' });
    const entry: CSharpWorkerHandle = { id: 0, worker };
    entry.id = csharpWorkerHandles.create(entry);
    worker.onmessage = (event) => onWorkerMessage(entry, event);
    worker.onerror = (event) => onWorkerError(entry, event);

    // 必须在任何请求之前发出：Worker 收到 init 后才知道去哪动态加载 dotnet / postEvent / http_func。
    const modules = {} as Record<keyof typeof WORKER_MODULES, string>;
    for (const key of Object.keys(WORKER_MODULES) as (keyof typeof WORKER_MODULES)[]) {
        modules[key] = resolveModuleUrl(WORKER_MODULES[key]);
    }
    const init: WorkerInitMessage = { type: 'init', modules };
    worker.postMessage(JSON.stringify(init));
    return entry.id;
}

/** Worker 脚本加载/执行失败（例如模块 404）：把错误作为 workerError 事件推给 C#。 */
function onWorkerError(entry: CSharpWorkerHandle, event: ErrorEvent): void {
    event.preventDefault();
    const location = event.filename ? '（' + event.filename + ':' + event.lineno + ':' + event.colno + '）' : '';
    const message = event.message
        ? event.message + location
        : 'Worker 脚本加载或执行失败（可能是模块 404 或语法错误）' + location;

    JSBind_Worker?.OnJSWorkEvent(entry.id, WORKER_ERROR_EVENT, JSON.stringify({ message }));
    error('csharp_worker_bridge Worker 出错：' + message);
}

/** 销毁指定句柄的 Worker：终止线程并从句柄表移除。 */
export function destroyWorker(workerId: number): void {
    const entry = csharpWorkerHandles.get(workerId);
    if (!entry) return;
    csharpWorkerHandles.delete(workerId);
    entry.worker.terminate();
}

/** 指定句柄的 Worker 是否存活。 */
export function isReady(workerId: number): boolean {
    return csharpWorkerHandles.has(workerId);
}

/** 解析 Worker 消息（Worker 侧统一发送 JSON 字符串）：只接受事件，兼容已解析对象。 */
function onWorkerMessage(entry: CSharpWorkerHandle, event: MessageEvent<unknown>): void {
    const data = (typeof event.data === 'string' ? JSON.parse(event.data) : event.data) as Partial<WorkerEvent> | null;
    if (!data || data.type !== 'event' || typeof data.eventId !== 'string') return;
    const payload = typeof data.payload === 'string' ? data.payload : '';
    JSBind_Worker?.OnJSWorkEvent(entry.id, data.eventId, payload);
    if (data.eventId === WORKER_ERROR_EVENT) error('csharp_worker_bridge Worker 上报错误：' + payload);
}

/** C# -> 指定 Worker：发送一次调用（无返回值），处理结果由 Worker 以同 eventId 的事件推回主线程。 */
export function callAsync(workerId: number, eventId: string, payload: string): void {
    const entry = csharpWorkerHandles.get(workerId);
    if (!entry) {
        error('csharp_worker_bridge 出错：Worker 不存在或已销毁，请先调用 Create()');
        return;
    }
    const request: WorkerRequest = { workerId, eventId, payload };
    entry.worker.postMessage(JSON.stringify(request));
}
