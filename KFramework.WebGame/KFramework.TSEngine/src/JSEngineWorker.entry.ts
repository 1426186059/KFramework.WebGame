// 通用 Worker 入口脚本：集中注册所有 Worker 任务处理函数，按 cmd 分发。
//
// 【Worker realm 拿不到页面的 import map】指纹化部署下（index.html 的 import map 把 ./jsengine/xxx.js
// 明文名映射到 xxx.<指纹>.js），映射只对页面那个 realm 生效。所以这里不能静态 import 任务模块——
// 那些明文名在 Worker 里会 404，Worker 直接加载失败。做法：主线程（JSEngineWorker.ts）用
// import.meta.resolve 解析出带指纹的真实 URL，随 init 消息发过来，本文件再动态 import(url)。
//
// 新增 Worker 任务：任务模块导出 (payload, transferOut) => result 的函数（函数名 = cmd），
// 主线程 init 消息的 modules 里给出 `cmd → 模块 URL`，这里按 cmd 注册。
//
// tsconfig lib 仅含 DOM（无 WebWorker），self 被推断成 Window，其 postMessage 签名与 Worker 不同；
// 这里显式声明 Worker 侧所需的最小接口，避免与 DOM lib 冲突。

type TaskHandler = (payload: any, transferOut: Transferable[]) => unknown | Promise<unknown>;

const handlers = new Map<string, TaskHandler>();

// init 之前到达的任务先 await 这里；动态 import 失败时所有任务都以同一个异常失败，不会静默返回成功。
let ready: Promise<void> = Promise.resolve();

interface WorkerInitMessage {
    type: 'init';
    modules: Record<string, string>;
}

interface WorkerTaskMessage {
    id: number;
    cmd: string;
    payload: any;
}

const workerGlobal = self as unknown as {
    onmessage: ((event: MessageEvent<WorkerInitMessage | WorkerTaskMessage>) => void) | null;
    postMessage: (message: unknown, transfer?: Transferable[]) => void;
};

// 任务消息不带 type，只有 init 带；用类型守卫把两者分开（直接读 message.type 在联合类型上过不了类型检查）。
function isInit(message: WorkerInitMessage | WorkerTaskMessage): message is WorkerInitMessage {
    return (message as WorkerInitMessage).type === 'init';
}

workerGlobal.onmessage = async (event: MessageEvent<WorkerInitMessage | WorkerTaskMessage>) => {
    const message = event.data;

    if (isInit(message)) {
        const modules = message.modules ?? {};
        ready = Promise.all(Object.entries(modules).map(async ([cmd, url]) => {
            const mod = await import(url) as Record<string, TaskHandler>;
            handlers.set(cmd, mod[cmd]);
        })).then(() => undefined);
        return;
    }

    const { id, cmd, payload } = message;
    const transferOut: Transferable[] = [];
    try {
        await ready;
        const handler = handlers.get(cmd);
        if (!handler) throw new Error('未知的 Worker 命令：' + cmd);
        const result = await handler(payload, transferOut);
        workerGlobal.postMessage({ id, ok: true, result }, transferOut);
    } catch (e) {
        workerGlobal.postMessage({ id, ok: false, error: String(e) });
    }
};
