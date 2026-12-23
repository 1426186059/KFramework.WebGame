// 【依赖 C#】主线程侧的外部 Worker 桥接模块，对应 KFramework.MonoGame.JSBind_Worker 的
// [JSImport("...", "csharp_worker_bridge")]；由 src/main.ts 在 setModuleImports 阶段注册。
//
// 本模块不实现 Worker 任务，只负责：创建/持有 Worker、按 id 管理请求、把 Promise 结果交给 C#，
// 把 Worker 的 call 消息转给 [JSExport] JSBind_Worker.Invoke，以及把主动事件转给 OnEvent。
// Worker 入口由外部工程提供；协议约定见 JSBind_Worker.cs。

import { resolveModuleUrl } from './cusotm_func.js';

interface Pending {
    resolve: (value: string) => void;
    reject: (reason: Error) => void;
    timeout?: ReturnType<typeof setTimeout>;
}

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

interface WorkerCall {
    type: 'call';
    id: number;
    method: string;
    payload: string;
}

interface WorkerExports {
    KFramework?: {
        MonoGame?: {
            JSBind_Worker?: {
                Invoke: (method: string, payload: string) => string;
                OnEvent: (name: string, payload: string) => void;
            };
        };
    };
}

let _worker: Worker | null = null;
let _seq = 0;
const _pending = new Map<number, Pending>();
let _exports: WorkerExports | null = null;

/** 由 main.ts 注入 KFramework.MonoGame 的导出树，供 Invoke / OnEvent 回调 C#。 */
export function setExports(exports: unknown): void {
    _exports = exports as WorkerExports | null;
}

function isAbsoluteUrl(specifier: string): boolean {
    return /^[a-zA-Z][a-zA-Z\d+\-.]*:/.test(specifier) || specifier.startsWith('/');
}

/** 创建并持有模块 Worker；相对路径走页面 import map 解析，避免指纹化部署下 404。 */
export function init(workerUrl: string): void {
    if (_worker) return;
    const url = isAbsoluteUrl(workerUrl) ? workerUrl : resolveModuleUrl(workerUrl);
    const w = new Worker(url, { type: 'module' });
    w.onmessage = onWorkerMessage;
    w.onerror = onWorkerError;
    _worker = w;
}

function onWorkerMessage(event: MessageEvent<WorkerReply | WorkerEvent | WorkerCall>): void {
    const data = event.data;
    const kind = (data as { type?: string }).type;

    if (kind === 'event') {
        const evt = data as WorkerEvent;
        const onEvent = _exports?.KFramework?.MonoGame?.JSBind_Worker?.OnEvent;
        if (onEvent) onEvent(evt.name, evt.payload);
        return;
    }

    if (kind === 'call') {
        onWorkerCall(data as WorkerCall);
        return;
    }

    const reply = data as WorkerReply;
    const p = _pending.get(reply.id);
    if (!p) return;
    _pending.delete(reply.id);
    if (p.timeout !== undefined) clearTimeout(p.timeout);
    if (reply.ok) p.resolve(reply.result ?? '');
    else p.reject(new Error(reply.error || 'Worker 调用失败'));
}

/** Worker -> 主线程 C#：按 method 调 [JSExport] Invoke，再把结果/异常按响应形状送回 Worker。 */
function onWorkerCall(call: WorkerCall): void {
    const worker = _worker;
    if (!worker) return;

    const invoke = _exports?.KFramework?.MonoGame?.JSBind_Worker?.Invoke;
    if (!invoke) {
        worker.postMessage({ id: call.id, ok: false, error: 'JSBind_Worker.Invoke 未就绪' });
        return;
    }

    try {
        const result = invoke(call.method, call.payload);
        worker.postMessage({ id: call.id, ok: true, result });
    } catch (e) {
        worker.postMessage({ id: call.id, ok: false, error: String(e) });
    }
}

function onWorkerError(event: ErrorEvent): void {
    failAll(new Error('csharp_worker_bridge 出错：' + event.message));
}

function failAll(err: Error): void {
    for (const p of _pending.values()) {
        if (p.timeout !== undefined) clearTimeout(p.timeout);
        p.reject(err);
    }
    _pending.clear();
}

/** C# -> Worker：method 为方法名，payload 约定为 JSON 字符串；resolve 时回传 result 字符串。 */
export function callAsync(method: string, payload: string, timeoutMs = 60000): Promise<string> {
    const worker = _worker;
    if (!worker) return Promise.reject(new Error('csharp_worker_bridge 未初始化，请先调用 Init(workerUrl)'));

    const id = ++_seq;
    return new Promise<string>((resolve, reject) => {
        const pending: Pending = { resolve, reject };
        if (timeoutMs > 0) {
            pending.timeout = setTimeout(() => {
                if (_pending.delete(id)) reject(new Error('Worker 调用超时: ' + method));
            }, timeoutMs);
        }
        _pending.set(id, pending);
        worker.postMessage({ id, method, payload });
    });
}

export function terminate(): void {
    if (!_worker) return;
    _worker.terminate();
    _worker = null;
    failAll(new Error('csharp_worker_bridge 已终止'));
}

export function isReady(): boolean {
    return _worker !== null;
}
