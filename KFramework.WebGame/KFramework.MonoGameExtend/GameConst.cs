using System;

namespace KFramework.MonoGameExtend
{
    public static class GameConst
    {
        public static bool IsMobile =>
            OperatingSystem.IsAndroid() || OperatingSystem.IsIOS();

        public static bool IsDesktop =>
            OperatingSystem.IsMacOS() || OperatingSystem.IsLinux() || OperatingSystem.IsWindows();
    }
}
