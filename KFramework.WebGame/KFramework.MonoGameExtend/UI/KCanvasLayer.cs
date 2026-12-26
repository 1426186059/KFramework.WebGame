namespace KFramework.MonoGameExtend
{
    public enum KCanvasLayer
    {
        /// <summary>1. 背景层：场景底图、全屏背景、氛围遮罩</summary>
        Background = 0,

        /// <summary>2. 主界面层：HUD、主菜单、常驻信息（血条/小地图/货币）</summary>
        Main = 100,

        /// <summary>4. 弹窗层：确认框、提示框、二次确认、奖励弹窗</summary>
        Popup = 200,

        /// <summary>5. 引导/特效层：新手引导、高亮遮罩、飘字、全屏特效</summary>
        Guide = 300,

        /// <summary>6. 顶层：Loading、断线重连、系统公告、调试信息、Toast</summary>
        Top = 400
    }
}
