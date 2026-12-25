// 通用 C# Worker 入口（src/csharp_worker_host.ts）：在 module Worker 中启动独立的 .NET WASM 运行时，复用主应用已有的
// _framework/dotnet.js 与本地程序集。上层 C# 不需要写任何 [JSImport]/[JSExport]：
//   - C# 侧用 [ModuleInitializer] 订阅 JSBind_WorkerHost.JSWorkEvent 按 eventId 分发处理器；
//   - 处理结果与主动事件都由 C# 侧经 JSBind_WorkerHost.PostEvent → csharp_worker_host_postEvent 模块推回主线程。
// 本脚本只做协议转发：按 eventId 把请求交给框架 KFramework.MonoGame.JSBind_WorkerHost.OnJSWorkEvent(workerId, eventId, payload)。
//
// 通信协议见 KFramework.MonoGame/JSBind/JSBind_Worker.cs（主线程侧）：
//   主线程 → Worker：先发 { type: 'init', modules }（各依赖模块的真实 URL），再发 { workerId, eventId, payload }（JSON 字符串）
//   Worker → 主线程：统一为 { type: 'event', eventId, payload }（C# 侧 PostEvent 推送）
//   csharp_worker_bridge 把所有消息统一转 OnJSWorkEvent → JSWorkEvent。
//
// 【Worker realm 拿不到页面的 import map】指纹化部署下页面 import map 把 ./jsengine/xxx.js 映射到
// xxx.<指纹>.js，该映射只对页面 realm 生效。Worker 入口自身不能静态 import 这些模块（明文名会 404），
// 所以主线程（csharp_worker_bridge.ts）用 resolveModuleUrl 预解析出带指纹的真实 URL 随 init 消息发来，
// 这里再动态 import(url)。

// 与 JSEngineWorker.entry.ts 同属 Worker 入口脚本：显式标记为 ES 模块，避免顶层接口污染全局脚本作用域。
export {};

interface WorkerHost {
    OnJSWorkEvent: (workerId: number, eventId: string, payload: string) => void;
}

interface WorkerRequest {
    workerId: number;
    eventId: string;
    payload: string;
}

interface WorkerModuleUrls {
    dotnet: string;
    postEvent: string;
    httpFunc: string;
}

interface WorkerInitMessage {
    type: 'init';
    modules: WorkerModuleUrls;
}

interface DotnetModule {
    dotnet: {
        create(): Promise<{
            setModuleImports: (moduleName: string, moduleExports: object) => void;
            getAssemblyExports: (assemblyName: string) => Promise<unknown>;
            getConfig: () => { mainAssemblyName?: string };
        }>;
    };
}

// tsconfig lib 仅含 DOM（无 WebWorker），显式声明 Worker 侧所需的最小接口，避免与 DOM lib 冲突。
const workerScope = self as unknown as {
    onmessage: ((event: MessageEvent<unknown>) => void) | null;
    postMessage: (message: unknown) => void;
};

let JSBind_WorkerHost: WorkerHost | null = null;
let initPromise: Promise<void> | null = null;

// 顶层立即挂 onmessage：init 消息先到（主线程在 createWorker 内发出），请求消息随后到达。
workerScope.onmessage = (event: MessageEvent<unknown>) => {
    const msg = (typeof event.data === 'string' ? JSON.parse(event.data) : event.data) as
        | WorkerInitMessage
        | WorkerRequest
        | null;
    if (!msg) {
        postWorkerError('Worker 消息解析错误（JSBind_WorkerHost）');
        return;
    }

    if ((msg as WorkerInitMessage).type === 'init') {
        const modules = (msg as WorkerInitMessage).modules;
        if (!initPromise) {
            initPromise = InitWorkerHost(modules).catch((e) => {
                postWorkerError('Worker 初始化失败：' + String(e));
                throw e;
            });
        }
        return;
    }

    const req = msg as WorkerRequest;
    void OnJSWorkEvent(typeof req.workerId === 'number' ? req.workerId : 0, req.eventId, req.payload);
};

async function OnJSWorkEvent(workerId: number, eventId: string, payload: string): Promise<void> {
    try {
        if (!initPromise) throw new Error('Worker 尚未收到初始化消息（init）');
        await initPromise;
        if (!JSBind_WorkerHost) throw new Error('未找到框架 Worker 入口（JSBind_WorkerHost）');
        JSBind_WorkerHost.OnJSWorkEvent(workerId, eventId, payload);
    } catch (e) {
        postWorkerError('Worker 处理请求失败（' + eventId + '）：' + String(e));
    }
}

async function InitWorkerHost(modules: WorkerModuleUrls): Promise<void> {
    // JS Worker 必须拥有独立的 .NET 运行时环境（与主线程的 C# 隔离），
    // 复用主线程已有的 _framework/dotnet.js 与本地程序集；模块 URL 由主线程预解析好。
    const dotnetModule = (await import(modules.dotnet)) as DotnetModule;
    const postEventModule = await import(modules.postEvent);
    const httpFuncModule = await import(modules.httpFunc);

    const { setModuleImports, getAssemblyExports, getConfig } = await dotnetModule.dotnet.create();
    setModuleImports('csharp_worker_host_postEvent', postEventModule);
    setModuleImports('http_func', httpFuncModule);
    const mainAssemblyName = getConfig().mainAssemblyName;
    if (!mainAssemblyName) throw new Error('dotnet config 缺少 mainAssemblyName');
    await getAssemblyExports(mainAssemblyName);
    const monoExports = (await getAssemblyExports('KFramework.MonoGame')) as {
        KFramework?: { MonoGame?: { JSBind_WorkerHost?: WorkerHost } };
    } | null;
    JSBind_WorkerHost = monoExports?.KFramework?.MonoGame?.JSBind_WorkerHost ?? null;
}

/** 向主线程推送 workerError 事件（协议与 C# PostEvent 一致），让上层能拿到真实失败原因。 */
function postWorkerError(message: string): void {
    workerScope.postMessage(JSON.stringify({
        type: 'event',
        eventId: 'workerError',
        payload: JSON.stringify({ message }),
    }));
}
