using KFramework.MonoGame;
using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 引擎 Worker 的 JS 桥（对应 wwwroot/custom_js/pikafish-bridge.js）。
    /// 采用「一推一拉」：C# 推送命令，并在每帧拉取 Worker 消息，避免依赖 [JSExport] 回调注册。
    /// </summary>
    internal static partial class EngineBridge
    {
        /// <summary>桥接模块是否已通过动态 import 加载成功。</summary>
        private static bool _loaded;

        /// <summary>确保桥接 JS 模块已加载；重复调用直接返回。</summary>
        public static async Task EnsureLoadedAsync()
        {
            if (_loaded) return;
            try
            {
                // 运行时从 /_framework/dotnet.runtime.js 里做动态 import，
                // 相对路径 "./" 会落到 /_framework/，而桥文件在 wwwroot 根，所以要用 "../"。
                await JSHost.ImportAsync("pikafish_bridge", "../custom_js/pikafish-bridge.js");
                _loaded = true;
                PrintTool.Log("[Pikafish] custom_js/pikafish-bridge.js 已加载");
            }
            catch (Exception ex)
            {
                PrintTool.LogError("[Pikafish] 加载 ../custom_js/pikafish-bridge.js 失败", ex.ToString());
                throw;
            }
        }

        /// <summary>同步读取浏览器能力探测结果（WebAssembly / SIMD / 跨源隔离 / 核心数等）的 JSON。</summary>
        public static string GetCapabilitiesJson()
        {
            return JsGetCapabilities();
        }

        /// <summary>创建引擎 Worker 并发送初始化配置 JSON（URL 与构建/网络选项）。</summary>
        public static void Start(string workerUrl, string initJson)
        {
            JsStart(workerUrl, initJson);
        }

        /// <summary>向引擎 Worker 异步投递一条 UCI/USI 命令（不等待回执）。</summary>
        public static void SendCommand(string command)
        {
            JsSendCommand(command);
        }

        /// <summary>取走自上次调用以来累积的全部 Worker 消息（JSON 数组），用于每帧泵送。</summary>
        public static string TakeMessagesJson()
        {
            return JsTakeMessages();
        }

        /// <summary>终止并销毁当前引擎 Worker。</summary>
        public static void Stop()
        {
            JsStop();
        }

        /// <summary>JS 侧 getCapabilities：同步返回能力探测结果的 JSON 字符串。</summary>
        [JSImport("getCapabilities", "pikafish_bridge")]
        private static partial string JsGetCapabilities();

        /// <summary>JS 侧 start：启动 Worker 并下发初始化参数。</summary>
        [JSImport("start", "pikafish_bridge")]
        private static partial void JsStart(string workerUrl, string initJson);

        /// <summary>JS 侧 sendCommand：把命令 postMessage 给 Worker。</summary>
        [JSImport("sendCommand", "pikafish_bridge")]
        private static partial void JsSendCommand(string command);

        /// <summary>JS 侧 takeMessages：取出并清空 Worker 消息缓冲区。</summary>
        [JSImport("takeMessages", "pikafish_bridge")]
        private static partial string JsTakeMessages();

        /// <summary>JS 侧 stop：释放并终止 Worker。</summary>
        [JSImport("stop", "pikafish_bridge")]
        private static partial void JsStop();
    }
}
