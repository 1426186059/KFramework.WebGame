using Client.MirGraphics;

namespace MirEngine
{
    // MirEngine.Forms 所需的最小集合（WinForms 版 TextRenderer shim 已移除，
    // 文本度量/绘制统一改用引擎 KFramework.MonoGame.TextRenderer，见 2026New/GlobalUsings.cs 的别名）
    // TextBox 适配层已删除：MirTextBox 直接持有 KFramework.MonoGame.TextBox，
    // 由 2026New/GlobalUsings.cs 的 global using TextBox 别名指向引擎实现。

    // 文本排版统一使用引擎的三元组（TextAnchor / HorizontalWrapMode / VerticalWrapMode），
    // 经引擎 TextStyle 传递；原先的 TextFormatFlags shim 已移除。

    public static class Application
    {
        public static string ProductVersion => "1.0.0.0";
    }

    public static class SystemInformation
    {
        public static int DoubleClickTime => 500;
        public static int MouseWheelScrollDelta => 120;
    }
}
