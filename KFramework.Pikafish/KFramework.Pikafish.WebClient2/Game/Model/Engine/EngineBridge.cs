using KFramework.MonoGame;
using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

namespace KFramework.Pikafish.WebClient2.Game.Model
{
    /// <summary>
    /// 引擎 Worker 的 JS 桥（对应 wwwroot/custom_js/pikafish-bridge.js）。
    /// 采用「一推一拉」：C# 推送命令，并在每帧拉取 Worker 消息，避免依赖 [JSExport] 回调注册。
    /// </summary>
    internal static partial class EngineBridge
    {
        private static bool _loaded;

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

        public static string GetCapabilitiesJson()
        {
            return JsGetCapabilities();
        }

        public static void Start(string workerUrl, string initJson)
        {
            JsStart(workerUrl, initJson);
        }

        public static void SendCommand(string command)
        {
            JsSendCommand(command);
        }

        public static string TakeMessagesJson()
        {
            return JsTakeMessages();
        }

        public static void Stop()
        {
            JsStop();
        }

        [JSImport("getCapabilities", "pikafish_bridge")]
        private static partial string JsGetCapabilities();

        [JSImport("start", "pikafish_bridge")]
        private static partial void JsStart(string workerUrl, string initJson);

        [JSImport("sendCommand", "pikafish_bridge")]
        private static partial void JsSendCommand(string command);

        [JSImport("takeMessages", "pikafish_bridge")]
        private static partial string JsTakeMessages();

        [JSImport("stop", "pikafish_bridge")]
        private static partial void JsStop();
    }
}
