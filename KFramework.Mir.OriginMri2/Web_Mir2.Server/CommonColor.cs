/// <summary>
/// 富文本 &lt;color=...&gt; 标签用的 Hex 字符串常量，服务端下发提示消息时使用。
/// 与客户端 2026New/CommonColor.Custom.cs 保持一致，避免两端各自硬编码颜色名。
/// </summary>
public static class CommonColor
{
    /// <summary>白色 #FFFFFF：普通正文文字。</summary>
    public const string WhiteHex = "#FFFFFF";
    /// <summary>亮绿 #32CD32：强调文字（获得 / 恭喜 / 学会）。</summary>
    public const string LimeGreenHex = "#32CD32";
    /// <summary>红色 #FF0000：危险 / 警告文字。</summary>
    public const string RedHex = "#FF0000";
}
