// C# Worker 入口：在 module Worker 里启动独立的 .NET WASM 运行时，直接复用主应用已有的
// _framework/dotnet.js 与本地程序集，从 KFramework.Pikafish.WebClient 取 [JSExport] 回调
// （CSharpEngineWorkerHost，内部直接调用 KFramework.Pikafish.Engine 的纯 C# NNUE 引擎），
// 使主线程（渲染/输入）不被搜索阻塞。不 import jsengine/main.js、不调用 runMain()，
// 避免把游戏主循环与依赖 DOM 的模块拉进 Worker。
//
// 通信协议见 KFramework.MonoGame/JSBind/JSBind_Worker.cs（主线程侧）与 CSharpEngineWorkerHost.cs：
//   主线程 → Worker：{ id, method, payload }
//     fetchNet  Node 侧下载 NNUE 权重（带进度事件），结果字节缓存在 netBytes 供 C# takeNetBytes 拉取
//     Init / Go C# [JSExport]；成功回 { id, ok:true, result }，失败回 { id, ok:false, error }
//   Worker → 主线程：[JSImport("postEvent", "worker_host")] → { type:'event', name, payload }
//     主线程 csharp_worker_bridge 转给 [JSExport] JSBind_Worker.OnEvent → Message 事件。
//
// 时序注意：dotnet 运行时启动需要时间，主线程可能在启动期间就已发来消息；
// 必须先挂 onmessage 并缓存消息，待导出就绪后再统一分发，否则消息会被丢弃。

import { dotnet } from '../_framework/dotnet.js';

// ---- 与主线程通信的消息结构：统一转为 JSON 字符串传递，字段固定 ----
/** 成功响应：{ id, ok: true, result } */
function replyOk(id, result) {
    return { id, ok: true, result };
}
/** 失败响应：{ id, ok: false, error } */
function replyError(id, error) {
    return { id, ok: false, error };
}
/** 主动事件：{ type: 'event', name, payload } */
function eventMessage(name, payload) {
    return { type: 'event', name, payload };
}
/** 发送消息：对象结构统一 JSON.stringify 后再 postMessage。 */
function send(message) {
    self.postMessage(JSON.stringify(message));
}
/** 接收消息：兼容 JSON 字符串与已解析对象。 */
function parseMessage(data) {
    return typeof data === 'string' ? JSON.parse(data) : data;
}

let netBytes = null;
let dispatch = null;
const pending = [];

self.onmessage = (event) => {
    const msg = parseMessage(event.data);
    if (!msg || typeof msg.method !== 'string') return;
    if (dispatch) dispatch(msg);
    else pending.push(msg);
};

function postProgress(loaded, total) {
    send(eventMessage('netProgress', JSON.stringify({ loaded, total })));
}

// 下载 NNUE 权重：流式读取带进度，完成后把字节留在 netBytes 供 C# Init 通过 JSImport 取走。
async function handleFetchNet(msg) {
    try {
        const data = JSON.parse(msg.payload || '{}');
        // netUrl 相对页面根（如 "./engine/pikafish.nnue"）；Worker 内 location 是 custom_js 目录，按 origin 根解析。
        const url = new URL(data.netUrl || '', self.location.origin + '/').href;
        const response = await fetch(url);
        if (!response.ok) throw new Error('HTTP ' + response.status);
        const lengthHeader = Number(response.headers.get('Content-Length') || 0);
        let total = Number.isFinite(lengthHeader) && lengthHeader > 0 ? lengthHeader : 0;
        postProgress(0, total);

        const chunks = [];
        let loaded = 0;
        let lastPost = 0;
        if (response.body && typeof response.body.getReader === 'function') {
            const reader = response.body.getReader();
            for (;;) {
                const { done, value } = await reader.read();
                if (done) break;
                if (value && value.length > 0) {
                    chunks.push(value);
                    loaded += value.length;
                    const now = Date.now();
                    if (now - lastPost >= 100) {
                        lastPost = now;
                        postProgress(loaded, total);
                    }
                }
            }
        } else {
            const buffer = await response.arrayBuffer();
            const all = new Uint8Array(buffer);
            chunks.push(all);
            loaded = all.length;
        }

        const merged = new Uint8Array(loaded);
        let offset = 0;
        for (const chunk of chunks) {
            merged.set(chunk, offset);
            offset += chunk.length;
        }
        if (!total) total = loaded;
        netBytes = merged;
        postProgress(loaded, total);
        send(replyOk(msg.id, JSON.stringify({ loaded, total })));
    } catch (e) {
        send(replyError(msg.id, 'NNUE 下载失败：' + (e && e.message ? e.message : e)));
    }
}

const { setModuleImports, getAssemblyExports, getConfig } = await dotnet.create();
const config = getConfig();

// C# 侧 [JSImport("...", "worker_host")] 的宿主实现。
setModuleImports('worker_host', {
    postEvent(name, payload) {
        send(eventMessage(name, payload));
    },
    takeNetBytes() {
        const bytes = netBytes;
        netBytes = null;
        return bytes ?? new Uint8Array(0);
    },
});

const exports = await getAssemblyExports(config.mainAssemblyName);
const host = exports?.KFramework?.Pikafish?.WebClient?.CSharpEngineWorkerHost;
console.log('[csharp-engine.worker] runtime ready, host exports =', Object.keys(host ?? {}));

dispatch = (msg) => {
    if (msg.method === 'fetchNet') {
        handleFetchNet(msg);
        return;
    }
    const fn = host?.[msg.method];
    if (typeof fn !== 'function') {
        send(replyError(msg.id, '未知 Worker 方法: ' + msg.method));
        return;
    }
    try {
        const result = fn(msg.payload);
        send(replyOk(msg.id, result));
    } catch (e) {
        send(replyError(msg.id, String(e)));
    }
};
for (const msg of pending.splice(0)) dispatch(msg);
