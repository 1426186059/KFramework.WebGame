// 【依赖 C#】主线程侧的通用外部 Worker 桥接模块，对应 KFramework.MonoGame.JSBind_Worker 的
// [JSImport("...", "csharp_worker_bridge")]；由 src/main.ts 在 setModuleImports 阶段注册。
//
// 本模块不实现 Worker 任务，只负责：创建/销毁/持有多个 Worker、按 id 管理各 Worker 的请求、
// 把 Promise 结果交给 C#，以及把 Worker 主动事件转给 OnEvent（携带来源 Worker 句柄）。
// Worker 入口由外部工程提供；协议约定见 JSBind_Worker.cs。

import { resolveModuleUrl } from './cusotm_func.js';
import { csharpWorkerHandles, CSharpWorkerHandle, CSharpWorkerPending } from './js_handle.js';

interface WorkerReply {
    id: number;
    ok: boolean;
    result?: string;
    error?: string;
}

interface WorkerEvent {
    type: 'event';
    name: string;
    payload: string;
}

interface WorkerRequest {
    id: number;
    method: string;
    payload: string;
}

interface WorkerExports {
    KFramework?: {
        MonoGame?: {
            JSBind_Worker?: {
                OnEvent: (workerId: number, name: string, payload: string) => void;
            };
        };
    };
}

/** KFramework.MonoGame 导出树，用于回调主线程 C# 的 OnEvent。 */
let _exports: WorkerExports | null = null;

/** 由 main.ts 注入 KFramework.MonoGame 的导出树，供 Invoke / OnEvent 回调 C#。 */
export function setExports(exports: unknown): void {
    _exports = exports as WorkerExports | null;
}

function isAbsoluteUrl(specifier: string): boolean {
    return /^[a-zA-Z][a-zA-Z\d+\-.]*:/.test(specifier) || specifier.startsWith('/');
}

/** 创建一个模块 Worker 并返回其句柄 id；可同时创建多个，互不影响。 */
export function createWorker(workerUrl: string): number {
    const url = isAbsoluteUrl(workerUrl) ? workerUrl : resolveModuleUrl(workerUrl);
    const worker = new Worker(url, { type: 'module' });
    const entry: CSharpWorkerHandle = { id: 0, worker, seq: 0, pending: new Map<number, CSharpWorkerPending>() };
    entry.id = csharpWorkerHandles.create(entry);
    worker.onmessage = (event) => onWorkerMessage(entry, event);
    worker.onerror = (event) => onWorkerError(entry, event);
    return entry.id;
}

/** 销毁指定句柄的 Worker：终止线程并拒绝该 Worker 所有未完成调用。 */
export function destroyWorker(workerId: number): void {
    const entry = csharpWorkerHandles.get(workerId);
    if (!entry) return;
    csharpWorkerHandles.delete(workerId);
    entry.worker.terminate();
    failAll(entry, new Error('Worker 已销毁'));
}

/** 指定句柄的 Worker 是否存活。 */
export function isReady(workerId: number): boolean {
    return csharpWorkerHandles.has(workerId);
}

/** 解析 Worker 消息：Worker 侧统一发送 JSON 字符串，兼容已解析对象。 */
function parseWorkerMessage(raw: unknown): WorkerReply | WorkerEvent {
    return (typeof raw === 'string' ? JSON.parse(raw) : raw) as WorkerReply | WorkerEvent;
}

function onWorkerMessage(entry: CSharpWorkerHandle, event: MessageEvent<unknown>): void {
    const data = parseWorkerMessage(event.data);
    const kind = (data as { type?: string }).type;

    if (kind === 'event') {
        const evt = data as WorkerEvent;
        const onEvent = _exports?.KFramework?.MonoGame?.JSBind_Worker?.OnEvent;
        if (onEvent) onEvent(entry.id, evt.name, evt.payload);
        return;
    }

    const reply = data as WorkerReply;
    const p = entry.pending.get(reply.id);
    if (!p) return;
    entry.pending.delete(reply.id);
    if (p.timeout !== undefined) clearTimeout(p.timeout);
    if (reply.ok) p.resolve(reply.result ?? '');
    else p.reject(new Error(reply.error || 'Worker 调用失败'));
}

function onWorkerError(entry: CSharpWorkerHandle, event: ErrorEvent): void {
    failAll(entry, new Error('csharp_worker_bridge 出错：' + event.message));
}

function failAll(entry: CSharpWorkerHandle, err: Error): void {
    for (const p of entry.pending.values()) {
        if (p.timeout !== undefined) clearTimeout(p.timeout);
        p.reject(err);
    }
    entry.pending.clear();
}

/** C# -> 指定 Worker：method 为方法名，payload 约定为 JSON 字符串；resolve 时回传 result 字符串。 */
export function callAsync(workerId: number, method: string, payload: string, timeoutMs = 60000): Promise<string> {
    const entry = csharpWorkerHandles.get(workerId);
    if (!entry) return Promise.reject(new Error('Worker 不存在或已销毁，请先调用 Create(workerUrl)'));

    const id = ++entry.seq;
    return new Promise<string>((resolve, reject) => {
        const pending: CSharpWorkerPending = { resolve, reject };
        if (timeoutMs > 0) {
            pending.timeout = setTimeout(() => {
                if (entry.pending.delete(id)) reject(new Error('Worker 调用超时: ' + method));
            }, timeoutMs);
        }
        entry.pending.set(id, pending);
        const request: WorkerRequest = { id, method, payload };
        entry.worker.postMessage(JSON.stringify(request));
    });
}
