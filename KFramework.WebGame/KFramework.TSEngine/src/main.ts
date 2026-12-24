// 【依赖 C#】引擎的浏览器启动器：
//   1. 创建 .NET WASM 运行时；
//   2. 经 csharp_js_import.ts 注册 C# [JSImport] 使用的全部 JS 模块；
//   3. 经 csharp_js_export.ts 接线 JS → C# 的 [JSExport] 导出（网络事件、帧回调等）；
// 它是 TypeScript 源码，编译产物由 tsconfig 直接输出到 jsengine/，
// 因此 _framework 需要用 ../ 回退一级。

import { dotnet } from '../_framework/dotnet.js';
import { registerCSharpJsImports } from './csharp_js_import.js';
import { registerCSharpJsExports } from './csharp_js_export.js';


async function AsyncMain(): Promise<void> {
    const { setModuleImports, getAssemblyExports, getConfig, runMain } = await dotnet
        .withApplicationArguments('start')
        .create();

    // 注册 C# [JSImport] 使用的全部 JS 模块。
    registerCSharpJsImports(setModuleImports);
    // 接线 JS → C# 的 [JSExport] 导出：框架导出树注入、网络事件、帧回调。
    await registerCSharpJsExports(getAssemblyExports, getConfig());

    document.getElementById('boot')?.remove();
    await runMain();
}

await AsyncMain();
