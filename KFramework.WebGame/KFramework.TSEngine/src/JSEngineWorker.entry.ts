// 通用 Worker 入口脚本：集中注册所有 Worker 任务处理函数，按 cmd 分发。
// 新增 Worker 任务：写一个形如 (payload, transferOut) => result 的处理函数，在下方 handlers 注册即可。
//
// tsconfig lib 仅含 DOM（无 WebWorker），self 被推断成 Window，其 postMessage 签名与 Worker 不同；
// 这里显式声明 Worker 侧所需的最小接口，避免与 DOM lib 冲突。

import { decodeTexture } from './texture.worker.js';

type TaskHandler = (payload: any, transferOut: Transferable[]) => unknown | Promise<unknown>;

const handlers = new Map<string, TaskHandler>();
handlers.set('decodeTexture', decodeTexture as TaskHandler);

interface WorkerRequest {
    id: number;
    cmd: string;
    payload: any;
}

const workerGlobal = self as unknown as {
    onmessage: ((event: MessageEvent<WorkerRequest>) => void) | null;
    postMessage: (message: unknown, transfer?: Transferable[]) => void;
};

workerGlobal.onmessage = async (event: MessageEvent<WorkerRequest>) => {
    const { id, cmd, payload } = event.data;
    const transferOut: Transferable[] = [];
    try {
        const handler = handlers.get(cmd);
        if (!handler) throw new Error('未知的 Worker 命令：' + cmd);
        const result = await handler(payload, transferOut);
        workerGlobal.postMessage({ id, ok: true, result }, transferOut);
    } catch (e) {
        workerGlobal.postMessage({ id, ok: false, error: String(e) });
    }
};
