// 通用 C# Worker 入口（src/csharp_worker_host.ts）：在 module Worker 中启动独立的 .NET WASM 运行时，复用主应用已有的
// _framework/dotnet.js 与本地程序集。上层 C# 不需要写任何 [JSImport]/[JSExport]：
//   - C# 侧用 [ModuleInitializer] 订阅 JSBind_WorkerHost.JSWorkEvent 按 eventId 分发处理器；
//   - 处理结果与主动事件都由 C# 侧经 JSBind_WorkerHost.PostEvent → csharp_worker_host_postEvent 模块推回主线程。
// 本脚本只做协议转发：按 eventId 把请求交给框架 KFramework.MonoGame.JSBind_WorkerHost.OnJSWorkEvent(workerId, eventId, payload)。
//
// 通信协议见 KFramework.MonoGame/JSBind/JSBind_Worker.cs（主线程侧）：
//   主线程 → Worker：{ workerId, eventId, payload }（JSON 字符串）
//   Worker → 主线程：统一为 { type: 'event', eventId, payload }（C# 侧 PostEvent 推送）
//   csharp_worker_bridge 把所有消息统一转 OnJSWorkEvent → JSWorkEvent。

import { dotnet } from '../_framework/dotnet.js';
import { postEvent } from './csharp_worker_host_postEvent.js';

interface WorkerHost {
    OnJSWorkEvent: (workerId: number, eventId: string, payload: string) => void;
}

interface WorkerRequest {
    workerId: number;
    eventId: string;
    payload: string;
}

let JSBind_WorkerHost: WorkerHost | null = null;

self.onmessage = (event: MessageEvent<unknown>) => {
    const msg = (typeof event.data === 'string' ? JSON.parse(event.data) : event.data) as WorkerRequest | null;
    if (!msg) throw new Error('Worker 消息解析错误（JSBind_WorkerHost）');
    OnJSWorkEvent(typeof msg.workerId === 'number' ? msg.workerId : 0, msg.eventId, msg.payload);
};

async function OnJSWorkEvent(workerId: number, eventId: string, payload: string) {
    if (!JSBind_WorkerHost) {
        await InitWorkerHost();
    }

    if (!JSBind_WorkerHost) throw new Error('未找到框架 Worker 入口（JSBind_WorkerHost）');
    JSBind_WorkerHost.OnJSWorkEvent(workerId, eventId, payload);
}

async function InitWorkerHost(): Promise<void> {
    // 注册 Worker 内 C# [JSImport] 用到的 postEvent 模块 → 加载 app 程序集（触发模块初始化器注册 Worker 方法）→ 取框架 JSBind_WorkerHost。
    // 不在顶层静态导入 csharp_js_export：Worker 没有 window，而它依赖主线程模块。
    const { setModuleImports, getAssemblyExports, getConfig } = await dotnet.create();
    setModuleImports('csharp_worker_host_postEvent', { postEvent });
    const mainAssemblyName = getConfig().mainAssemblyName;
    if (!mainAssemblyName) throw new Error('dotnet config 缺少 mainAssemblyName');
    await getAssemblyExports(mainAssemblyName);
    const monoExports = (await getAssemblyExports('KFramework.MonoGame')) as {
        KFramework?: { MonoGame?: { JSBind_WorkerHost?: WorkerHost } };
    } | null;
    JSBind_WorkerHost = await monoExports?.KFramework?.MonoGame?.JSBind_WorkerHost ?? null;
}