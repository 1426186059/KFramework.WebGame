using System.Runtime.InteropServices.JavaScript;

namespace KFramework.MonoGame
{
    /// <summary>
    /// 引擎全局设置的 JSInterop 绑定，映射到 KFramework.TSEngine/src/JSEngineSetting.ts 模块。
    /// 由 <see cref="KFramework.MonoGame.Setting.JSEngineSetting.Apply"/> 在启动时调用，把设置写入 TS 全局。
    /// </summary>
    public static partial class JSBind_JSEngineSetting
    {
        [JSImport("setSettings", "JSEngineSetting")]
        internal static partial void SetSettings(int flags, int method);
    }
}
