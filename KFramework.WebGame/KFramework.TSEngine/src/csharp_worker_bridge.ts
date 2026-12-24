// 【依赖 C#】主线程侧的通用外部 Worker 桥接模块，对应 KFramework.MonoGame.JSBind_Worker 的
// [JSImport("...", "csharp_worker_bridge")]；由 src/csharp_js_import.ts 在 registerCSharpJsImports 里注册。
//
// 本模块不实现 Worker 任务，只负责：创建/销毁/持有多个 Worker、向 Worker 发送请求
// （{ eventId, payload }），以及把 Worker 发回的全部消息（统一为 { type: 'event', eventId, payload }）
// 转给 C# 的 JSBind_Worker.OnEvent（携带来源 Worker 句柄）→ Message 事件。
// Worker 调用的应答也走事件：name = 请求 eventId，payload 为 JSON 结果字符串。
// Worker 入口由通用脚本 src/csharp_worker_host.ts 提供；协议约定见 JSBind_Worker.cs。

import { resolveModuleUrl } from './cusotm_func.js';
import { JSBind_Worker } from './csharp_js_export.js';
import { csharpWorkerHandles, CSharpWorkerHandle } from './js_handle.js';

interface WorkerEvent {
    type: 'event';
    eventId: string;
    payload: string;
}

interface WorkerRequest {
    eventId: string;
    payload: string;
}

/** 桥接层自身错误（Worker onerror / Worker 不存在）统一用该事件名推给 C#。 */
const WORKER_ERROR_EVENT = 'workerError';

function isAbsoluteUrl(specifier: string): boolean {
    return /^[a-zA-Z][a-zA-Z\d+\-.]*:/.test(specifier) || specifier.startsWith('/');
}

/** 创建一个模块 Worker 并返回其句柄 id；可同时创建多个，互不影响。 */
export function createWorker(workerUrl: string): number {
    const url = isAbsoluteUrl(workerUrl) ? workerUrl : resolveModuleUrl(workerUrl);
    const worker = new Worker(url, { type: 'module' });
    const entry: CSharpWorkerHandle = { id: 0, worker };
    entry.id = csharpWorkerHandles.create(entry);
    worker.onmessage = (event) => onWorkerMessage(entry, event);
    worker.onerror = (event) => onWorkerError(entry, event);
    return entry.id;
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
    JSBind_Worker?.OnEvent(entry.id, data.eventId, typeof data.payload === 'string' ? data.payload : '');
}

function errorPayload(message: string): string {
    return JSON.stringify({ ok: false, code: 'WorkerError', message });
}

function onWorkerError(entry: CSharpWorkerHandle, event: ErrorEvent): void {
    JSBind_Worker?.OnEvent(entry.id, WORKER_ERROR_EVENT, errorPayload('Worker 出错：' + event.message));
}

/** C# -> 指定 Worker：发送一次调用（无返回值），处理结果由 Worker 以 name = eventId 的事件推回主线程。 */
export function callAsync(workerId: number, eventId: string, payload: string): void {
    const entry = csharpWorkerHandles.get(workerId);
    if (!entry) {
        JSBind_Worker?.OnEvent(workerId, WORKER_ERROR_EVENT, errorPayload('Worker 不存在或已销毁，请先调用 Create(workerUrl)'));
        return;
    }
    const request: WorkerRequest = { eventId, payload };
    entry.worker.postMessage(JSON.stringify(request));
}
