// 【依赖 C#】JS 侧调用 C# [JSExport] 的绑定变量与程序集导出加载：
// 启动时 registerCSharpJsExports 读取一次 KFramework.MonoGame 导出树，填入下面导出的绑定变量；
// 其他 JS 模块直接 import 这些变量并调用（ESM live binding，模块导入时无需再做注入）。

/** dotnet 运行时的程序集导出读取函数（来自 dotnet.create() 返回的 getAssemblyExports）。 */
export type GetAssemblyExports = (assemblyName: string) => Promise<unknown>;

/** 框架程序集名：所有 JSBind_* 绑定都位于 KFramework.MonoGame。 */
const FRAMEWORK_ASSEMBLY_NAME = 'KFramework.MonoGame';

interface GameHost {
    // 只推帧、不带事件数据：事件由 C# 在本帧的 Update 里调 takeFrameData 回头取（一推一拉）。
    // 取的那个方向是 C#→JS，能走 MemoryView 零拷贝，每帧零分配；
    // 而随帧一并送来是 JS→C# 的 byte[]，每帧都要新建一个托管数组。
    Frame(timestampMs: number): void;
}

interface NetExport {
    OnOpen: (handle: number) => void;
    OnBinaryMessage: (handle: number, data: Uint8Array) => void;
    OnClose: (handle: number, code: number) => void;
    OnError: (handle: number, message: string) => void;
}

interface InputImeExport {
    OnDomValue: (value: string, selStart: number, selEnd: number, composing: boolean) => void;
    OnKeyDown: (key: string, ctrl: boolean, shift: boolean, alt: boolean) => void;
}

interface WorkerExport {
    OnJSWorkEvent: (workerId: number, eventId: string, payload: string) => void;
}

interface WorkerHost {
    OnJSWorkEvent: (workerId: number, eventId: string, payload: string) => void;
}

// KFramework.MonoGame 程序集导出的 JSBind_* 绑定集合。
interface MonoGameExports {
    KFramework?: {
        MonoGame?: {
            JSBind_Net_WebSocket?: NetExport;
            JSBind_GameUpdate?: GameHost;
            JSBind_Input_IME?: InputImeExport;
            JSBind_Worker?: WorkerExport;
            JSBind_WorkerHost?: WorkerHost
        };
    };
}

// C# 侧 [JSExport] 绑定：registerCSharpJsExports 填充后，其他模块 import 并直接调用。
export let JSBind_Net_WebSocket: NetExport | null = null;
export let JSBind_GameUpdate: GameHost | null = null;
export let JSBind_Input_IME: InputImeExport | null = null;
export let JSBind_Worker: WorkerExport | null = null;
export let JSBind_WorkerHost: WorkerHost | null = null;


/** 启动时读取一次 KFramework.MonoGame 导出树，填入各 JSBind_* 绑定变量。 */
export async function registerCSharpJsExports(getAssemblyExports: GetAssemblyExports): Promise<void> {
    const exports = await getAssemblyExports(FRAMEWORK_ASSEMBLY_NAME);
    const bind = (exports as MonoGameExports | null)?.KFramework?.MonoGame;
    if (!bind) {
        console.warn('[csharp_js_export] 未找到 KFramework.MonoGame 导出');
        return;
    }
    JSBind_Net_WebSocket = bind.JSBind_Net_WebSocket ?? null;
    JSBind_GameUpdate = bind.JSBind_GameUpdate ?? null;
    JSBind_Input_IME = bind.JSBind_Input_IME ?? null;
    JSBind_Worker = bind.JSBind_Worker ?? null;
    JSBind_WorkerHost = bind.JSBind_WorkerHost ?? null;
}
