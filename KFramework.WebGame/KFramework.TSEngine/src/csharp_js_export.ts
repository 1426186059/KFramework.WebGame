// 【依赖 C#】JS 侧调用 C# [JSExport] 的统一接线与程序集导出解析：
//   1. 解析 dotnet 运行时程序集导出（GetAssemblyExports / KFramework.MonoGame 绑定查找）；
//   2. 取框架程序集导出树并注入依赖模块、绑定网络事件与帧回调。

import * as net from './net_websocket.js';
import * as inputOverlay from './input_html_ime.js';
import * as gameUpdate from './game_update.js';
import * as csharpWorkerBridge from './csharp_worker_bridge.js';

/** dotnet 运行时的程序集导出读取函数（来自 dotnet.create() 返回的 getAssemblyExports）。 */
export type GetAssemblyExports = (assemblyName: string) => Promise<unknown>;

/** dotnet 配置的最小形状（只关心主程序集名）。 */
export interface DotnetConfigLike {
    mainAssemblyName?: string;
}

/** 框架程序集名：所有 JSBind_* 绑定都位于 KFramework.MonoGame。 */
export const FRAMEWORK_ASSEMBLY_NAME = 'KFramework.MonoGame';

interface GameHost {
    // 只推帧、<b>不带</b>事件数据：事件由 C# 在本帧的 Update 里调 takeFrameData 回头取（一推一拉）。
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

// KFramework.MonoGame 程序集导出的 JSBind_* 绑定集合。
interface MonoGameExports {
    KFramework?: {
        MonoGame?: {
            JSBind_Net_WebSocket?: NetExport;
            JSBind_GameUpdate?: GameHost;
        };
    };
}

/** 取框架程序集 KFramework.MonoGame 的导出树。 */
export async function getMonoGameExports(getAssemblyExports: GetAssemblyExports): Promise<MonoGameExports | null> {
    const exports = await getAssemblyExports(FRAMEWORK_ASSEMBLY_NAME);
    return (exports as MonoGameExports | null) ?? null;
}

/** 从导出树按框架命名空间路径 KFramework.MonoGame.<bindingName> 取绑定对象。 */
export function getMonoGameBinding(exports: unknown, bindingName: string): unknown {
    const root = exports as { KFramework?: { MonoGame?: Record<string, unknown> } } | null;
    return root?.KFramework?.MonoGame?.[bindingName];
}

// 网络回调的转发目标：存成模块级变量，好让下面的回调写成具名函数（不产生闭包）
let netNs: NetExport | null = null;

function onNetOpen(handle: number): void {
    if (netNs) netNs.OnOpen(handle);
}

function onNetBinaryMessage(handle: number, data: Uint8Array): void {
    if (netNs) netNs.OnBinaryMessage(handle, data);
}

function onNetClose(handle: number, code: number): void {
    if (netNs) netNs.OnClose(handle, code);
}

function onNetError(handle: number, message: string): void {
    if (netNs) netNs.OnError(handle, message);
}

// 帧回调的宿主存成模块级变量：回调必须是【具名函数】，而具名函数不能去捕获局部的 host ——
// 那会构成一个每帧都要重建的闭包（本目录禁止匿名函数与闭包，见 ReadMe）。
let frameHost: GameHost | null = null;

/**
 * 每帧回调：只推帧，不带事件数据。
 * 事件由 C# 在本帧的 Update 里调 takeFrameData 回头取（一推一拉）——
 * 那个方向是 C#→JS，能走 MemoryView 零拷贝，每帧零分配；
 * 若随帧一并送来，JS→C# 的 byte[] 每帧都要新建一个托管数组。
 */
function onFrame(timestampMs: number): void {
    if (frameHost) frameHost.Frame(timestampMs);
}

/** 在单个程序集导出树中查找帧回调 JSBind_GameUpdate。 */
function findGameHost(exports: unknown): GameHost | undefined {
    if (!exports || typeof exports !== 'object') return undefined;

    // 引擎的 JS 绑定统一放在 KFramework.MonoGame 命名空间，类名以 JSBind_ 开头。
    // 帧回调的完整路径是 KFramework.MonoGame.JSBind_GameUpdate。
    const byNamespace = (
        exports as { KFramework?: { MonoGame?: { JSBind_GameUpdate?: GameHost } } }
    ).KFramework?.MonoGame?.JSBind_GameUpdate;
    if (byNamespace) return byNamespace;

    const direct = exports as { JSBind_GameUpdate?: GameHost };
    if (direct.JSBind_GameUpdate) return direct.JSBind_GameUpdate;

    // 兜底：递归下钻整棵导出树找带 Frame 的类型，避免 C# 侧改名后这里静默失效。
    const stack: unknown[] = [exports];
    while (stack.length > 0) {
        const node = stack.pop();
        if (!node || typeof node !== 'object') continue;
        if (typeof (node as GameHost).Frame === 'function') return node as GameHost;
        stack.push(...Object.values(node as Record<string, unknown>));
    }
    return undefined;
}

/**
 * 帧回调 JSBind_GameUpdate.Frame 定义在 KFramework.MonoGame 程序集里，
 * 而 config.mainAssemblyName 是游戏程序集，因此需要在多个程序集中查找。
 */
async function resolveGameHost(
    getAssemblyExports: GetAssemblyExports,
    config: DotnetConfigLike | null | undefined,
): Promise<GameHost | undefined> {
    const candidates: string[] = [];
    const mainName = config?.mainAssemblyName;
    if (typeof mainName === 'string' && mainName.length > 0) candidates.push(mainName);
    if (!candidates.includes(FRAMEWORK_ASSEMBLY_NAME)) candidates.push(FRAMEWORK_ASSEMBLY_NAME);
    if (!candidates.includes('KFramework.MonoGame.dll')) candidates.push('KFramework.MonoGame.dll');

    for (const assemblyName of candidates) {
        try {
            const host = findGameHost(await getAssemblyExports(assemblyName));
            if (host) {
                console.log('[csharp_js_export] 已定位帧回调:', assemblyName);
                return host;
            }
        } catch (error) {
            console.warn('[csharp_js_export] 读取程序集导出失败:', assemblyName, error);
        }
    }
    return undefined;
}

/**
 * 启动时接线 JS → C# 的 [JSExport] 导出：取框架程序集导出树、注入依赖模块、
 * 绑定网络事件回调与每帧回调。
 */
export async function registerCSharpJsExports(
    getAssemblyExports: GetAssemblyExports,
    config: DotnetConfigLike | null | undefined,
): Promise<void> {
    // KFramework.MonoGame 程序集承载所有 JSBind_* 绑定。这里统一取一次导出，再分发给各模块；
    // 网络层经 setHandlers 注册的 [JSExport] 回调把 WebSocket 事件推回 C#。
    // （文本输入覆盖层 input_html_ime 为纯 Pull：C# 主动 show/hide 并每帧 getValue，无需注册回调。）
    const mono = await getMonoGameExports(getAssemblyExports);
    const bind = mono?.KFramework?.MonoGame;

    // 把程序集导出树注入文本输入覆盖层模块，使其能在 JS 侧回调 C# 的 [JSExport]
    //（MirEngine.BrowserInputIme.OnDomValue / OnKeyDown）。host 并非全局变量，必须显式传入，
    // 否则 input_html_ime.js 里 host.exports... 会抛 ReferenceError，导致输入回传失效。
    inputOverlay.init(mono);
    // Worker 主动事件经 [JSExport] JSBind_Worker.OnEvent 回 C#，需注入导出树。
    csharpWorkerBridge.setExports(mono);

    // 网络层：浏览器 WebSocket 事件 → C#（JSBind_Net_WebSocket）
    // C# 那侧的对象存进模块级变量，回调才能用具名函数 —— 用具名函数去捕获局部的 ns
    // 就是一个闭包（本目录禁止匿名函数与闭包，见 ReadMe）。
    const netBinding = bind?.JSBind_Net_WebSocket;
    if (netBinding) {
        netNs = netBinding;
        net.setHandlers({
            onOpen: onNetOpen,
            onBinaryMessage: onNetBinaryMessage,
            onClose: onNetClose,
            onError: onNetError,
        });
    } else {
        console.warn('[csharp_js_export] 网络层导出未找到: JSBind_Net_WebSocket');
    }

    const host = await resolveGameHost(getAssemblyExports, config);
    if (!host) {
        console.error('[csharp_js_export] 找不到 JSBind_GameUpdate 导出，画面不会刷新');
    } else {
        frameHost = host;
        gameUpdate.setFrameCallback(onFrame);
    }
}
