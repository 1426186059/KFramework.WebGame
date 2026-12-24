// 【依赖 C#】JS 侧调用 C# [JSExport] 的绑定变量与程序集导出加载：
// 启动时 registerCSharpJsExports 读取一次 KFramework.MonoGame 导出树，填入下面导出的绑定变量；
// 其他 JS 模块直接 import 这些变量并调用（ESM live binding，模块导入时无需再做注入）。
/** 框架程序集名：所有 JSBind_* 绑定都位于 KFramework.MonoGame。 */
const FRAMEWORK_ASSEMBLY_NAME = 'KFramework.MonoGame';
// C# 侧 [JSExport] 绑定：registerCSharpJsExports 填充后，其他模块 import 并直接调用。
export let JSBind_Net_WebSocket = null;
export let JSBind_GameUpdate = null;
export let JSBind_Input_IME = null;
export let JSBind_Worker = null;
export let JSBind_WorkerHost = null;
/** 启动时读取一次 KFramework.MonoGame 导出树，填入各 JSBind_* 绑定变量。 */
export async function registerCSharpJsExports(getAssemblyExports) {
    const exports = await getAssemblyExports(FRAMEWORK_ASSEMBLY_NAME);
    const bind = exports?.KFramework?.MonoGame;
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
