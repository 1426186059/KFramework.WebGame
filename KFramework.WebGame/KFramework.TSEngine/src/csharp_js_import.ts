// 【依赖 C#】C# 侧 [JSImport("函数名", "模块名")] 所需的 JS 模块统一注册。
// main.ts 在 dotnet.create() 之后调用 registerCSharpJsImports(setModuleImports) 完成一次性接线；
// 模块名必须与 C# 中 [JSImport] 的模块名一致，且导出函数名不带点号
//（.NET 会把点号当嵌套路径解析）。

import * as gl from './render_webgl20.js';
import * as webgpu from './render_webgpu.js';
import * as canvas2d from './render_canvas2d.js';
import * as html5Canvas from './html_canvas.js';
import * as htmlWindow from './html_window.js';
import * as audio from './audio.js';
import * as text from './text.js';
import * as texture from './texture.js';
import * as engineSetting from './JSEngineSetting.js';
import * as cachestorage from './storage_cachestorage.js';
import * as httpFunc from './http_func.js';
import * as indexeddb from './storage_indexeddb.js';
import * as inputKeyboard from './input_keyboard.js';
import * as inputMouse from './input_mouse.js';
import * as inputTouch from './input_touch.js';
import * as net from './net_websocket.js';
import * as inputOverlay from './input_html_ime.js';
import * as cursor from './cursor.js';
import * as localstorage from './storage_local.js';
import * as gameUpdate from './game_update.js';
import * as gameFrameData from './game_frame_take_js_data.js';
import * as csharpWorkerBridge from './csharp_worker_bridge.js';
import * as csharpWorkerHostPostEvent from './csharp_worker_host_postEvent.js';

/** dotnet.create() 返回的 setModuleImports 函数。 */
export type SetModuleImports = (moduleName: string, moduleExports: object) => void;

/** 注册 C# [JSImport] 使用的全部 JS 模块。 */
export function registerCSharpJsImports(setModuleImports: SetModuleImports): void {
    setModuleImports('render_webgl20', gl);
    setModuleImports('render_webgpu', webgpu);
    setModuleImports('render_canvas2d', canvas2d);
    setModuleImports('canvas', html5Canvas);
    setModuleImports('window', htmlWindow);
    setModuleImports('audio', audio);
    setModuleImports('text', text);
    setModuleImports('texture', texture);
    setModuleImports('JSEngineSetting', engineSetting);
    setModuleImports('cachestorage', cachestorage);
    setModuleImports('http_func', httpFunc);
    setModuleImports('indexeddb', indexeddb);
    setModuleImports('input_keyboard', inputKeyboard);
    setModuleImports('input_mouse', inputMouse);
    setModuleImports('input_touch', inputTouch);
    setModuleImports('net_websocket', net);
    setModuleImports('input_html_ime', inputOverlay);
    setModuleImports('cursor', cursor);
    setModuleImports('localstorage', localstorage);
    setModuleImports('game_update', gameUpdate);
    // 每帧统一事件入口：C# 每帧只调它一次，取回键盘/鼠标/触摸/系统事件（取代三者各自 poll）。
    setModuleImports('game_frame_take_js_data', gameFrameData);
    // 外部 Worker 工程的主线程桥接：协议见 KFramework.MonoGame.JSBind_Worker。
    setModuleImports('csharp_worker_bridge', csharpWorkerBridge);
    // Worker 侧 C# 推送事件的宿主实现：C# 的 JSBind_WorkerHost 用 [JSImport(..., "csharp_worker_host_postEvent")] 绑定。
    setModuleImports('csharp_worker_host_postEvent', csharpWorkerHostPostEvent);
}
