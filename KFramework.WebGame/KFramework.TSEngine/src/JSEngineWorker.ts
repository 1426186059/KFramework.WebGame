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

// 模块 URL 解析：静态资源指纹化部署下，明文模块名只有页面 index.html 的 import map 认识（映射到
// xxx.<指纹>.js）。new URL 不走 import map，会拼出明文名 → 404；import.meta.resolve 走页面 import map，
// 能拿到带指纹的真实 URL。不支持 import.meta.resolve 的浏览器退回 new URL（未指纹化的部署仍可用）。
function resolveModuleUrl(specifier: string): string {
    const meta = import.meta as ImportMeta & { resolve?: (specifier: string) => string };
    if (typeof meta.resolve === 'function') return meta.resolve(specifier);
    return new URL(specifier, import.meta.url).href;
}

// Worker 能拿到的模块 URL 只有它自己的入口（由主线程解析后传给 Worker 构造函数）；
// 入口依赖的任务模块在 Worker 那个 realm 里解析不了，所以在这里一并解析好，随 init 消息发过去。
const WORKER_MODULES = { decodeTexture: './texture.worker.js' } as const;

function getWorker(): Worker {
    if (_worker) return _worker;
    const w = new Worker(resolveModuleUrl('./JSEngineWorker.entry.js'), { type: 'module' });
    // 消息按顺序投递：init 一定先于任何任务到达，入口收到 init 就同步挂上 ready。
    const modules: Record<string, string> = {};
    for (const [cmd, specifier] of Object.entries(WORKER_MODULES)) {
        modules[cmd] = resolveModuleUrl(specifier);
    }
    w.postMessage({ type: 'init', modules });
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
