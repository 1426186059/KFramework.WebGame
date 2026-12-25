using KFramework.MonoGame;
using KFramework.MonoGameExtend;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>全局字体常量：界面统一从这里取字体，不要在各 Panel 内临时调 UiTheme.Font。</summary>
    internal static class GameFonts
    {
        public static readonly IFont Body = UiTheme.Font(12f, UiTheme.BodyFont);
        public static readonly IFont Small = UiTheme.Font(11.5f, UiTheme.BodyFont);
        public static readonly IFont Tiny = UiTheme.Font(10.5f, UiTheme.BodyFont);
        public static readonly IFont Body13 = UiTheme.Font(13f, UiTheme.BodyFont);
        public static readonly IFont Body13Bold = UiTheme.Font(13f, UiTheme.BodyFont, bold: true);
        public static readonly IFont Body15 = UiTheme.Font(15f, UiTheme.BodyFont);
        public static readonly IFont Button = UiTheme.Font(15f, UiTheme.BodyFont, bold: true);
        public static readonly IFont Chip = UiTheme.Font(14f, UiTheme.BodyFont, bold: true);

        public static readonly IFont Heading = UiTheme.Font(15f, UiTheme.DisplayFont, bold: true);
        public static readonly IFont StartHeading = UiTheme.Font(16f, UiTheme.DisplayFont, bold: true);
        public static readonly IFont Subtitle = UiTheme.Font(16f, UiTheme.DisplayFont);
        public static readonly IFont Display = UiTheme.Font(22f, UiTheme.DisplayFont, bold: true);
        public static readonly IFont StartDisplay = UiTheme.Font(24f, UiTheme.DisplayFont, bold: true);
        public static readonly IFont Seal = UiTheme.Font(27f, UiTheme.DisplayFont, bold: true);
        public static readonly IFont Eval = UiTheme.Font(27f, UiTheme.DisplayFont);
        public static readonly IFont StartSeal = UiTheme.Font(26f, UiTheme.DisplayFont, bold: true);
        public static readonly IFont ResultTitle = UiTheme.Font(42f, UiTheme.DisplayFont, bold: true);
        public static readonly IFont ResultSeal = UiTheme.Font(38f, UiTheme.DisplayFont, bold: true);
        public static readonly IFont IntroTitle = UiTheme.Font(46f, UiTheme.DisplayFont, bold: true);
    }
}
