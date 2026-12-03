// 通用 Worker 调度器（主线程侧）：全局单例 Worker + 按 cmd 路由 + pending Map。
// 任何模块都可用 callWorker(cmd, payload, transfer) 发任务，不必各自 new Worker / 管 id。
// Worker 侧入口见 JSEngineWorker.entry.ts，各任务处理函数集中注册在那里。
//
// 产物 JSEngineWorker.js / JSEngineWorker.entry.js 与 texture.js 同目录，由 SyncJsEngine 复制到 wwwroot/jsengine。

let _worker: Worker | null = null;
let _seq = 0;

interface Pending {
    resolve: (value: unknown) => void;
    reject: (reason: Error) => void;
}

interface WorkerReply {
    id: number;
    ok: boolean;
    result?: unknown;
    error?: string;
}

const _pending = new Map<number, Pending>();

function getWorker(): Worker {
    if (_worker) return _worker;
    // new URL + import.meta.url：浏览器原生 ESM 下相对路径正确解析到同目录入口脚本。
    const w = new Worker(new URL('./JSEngineWorker.entry.js', import.meta.url), { type: 'module' });
    w.onmessage = (event: MessageEvent<WorkerReply>) => {
        const p = _pending.get(event.data.id);
        if (!p) return;
        _pending.delete(event.data.id);
        if (event.data.ok) {
            p.resolve(event.data.result);
        } else {
            p.reject(new Error(event.data.error || 'Worker 任务失败'));
        }
    };
    w.onerror = (event) => {
        const err = new Error('JSEngineWorker 出错：' + event.message);
        for (const p of _pending.values()) p.reject(err);
        _pending.clear();
    };
    _worker = w;
    return w;
}

/**
 * 向 Worker 提交一个任务。
 * @param cmd 任务命令（对应入口脚本注册的处理函数名）
 * @param payload 任务参数（结构化克隆；其中的 ArrayBuffer 若列入 transfer 则零拷贝转移）
 * @param transfer 需要转移所有权的 ArrayBuffer 列表
 */
export function callWorker<TResult>(cmd: string, payload: unknown, transfer?: Transferable[]): Promise<TResult> {
    const id = ++_seq;
    return new Promise<TResult>((resolve, reject) => {
        _pending.set(id, { resolve: resolve as (v: unknown) => void, reject });
        getWorker().postMessage({ id, cmd, payload }, transfer ?? []);
    });
}
