// 宿主工程专用 shim：仅保留依赖 Client 业务层的类型。
// 公共 WinForms shim（TextBox / BorderStyle / SystemInformation / Cursor /
// Timer / Application 等）已统一由通用库 MirEngine.Browser 提供
// （注：WinForms 版 TextRenderer shim 已移除，文本度量/绘制改走引擎 KFramework.MonoGame.TextRenderer）
// （见 MirEngine.Browser/MirEngine/Shims/Forms/），本工程不得再定义同名类型。
// 文本排版统一使用引擎的 TextStyle / TextAnchor，原先的 TextFormatFlags shim 已移除。
namespace MirEngine
{
    using System;
    using WebGame.Mir2.MonoGame.Client;

    public static class Control
    {
        public static Keys ModifierKeys
        {
            get
            {
                if (CMain.Ctrl) return Keys.ControlLeft;
                if (CMain.Shift) return Keys.ShiftLeft;
                if (CMain.Alt) return Keys.AltLeft;
                return Keys.None;
            }
        }
    }
}
