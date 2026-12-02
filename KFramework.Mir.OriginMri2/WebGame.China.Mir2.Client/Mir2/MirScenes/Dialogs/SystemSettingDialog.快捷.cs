using Client.MirControls;
using KFramework.MonoGame;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// 快捷页（快捷键说明）：原始传奇 SystemSet_key / guajiKeySkin。
    /// 列表坐标与列/行间距来自 gameEui.json 的 _TileLayout1（columnWidth=156, horizontalGap=88, rowHeight=30, verticalGap=18），
    /// 行模板来自 guajiKeyItemSkin（156x26）；22 项文案来自原始 JS 的 arr 数组。
    /// </summary>
    public sealed partial class SystemSettingDialog
    {
        private static readonly string[] KuaiJieNames =
        {
            "背       包", "角       色", "技       能", "设       置", "挂       机", "地       图", "商       铺",
            "拍       卖", "合       成", "行       会", "强       星", "组       队", "转       生", "装       扮",
            "排       行", "熔       炉", "社       交", "模式切换", "切换目标", "宠物切换", "关闭界面", "返回创角",
        };

        private static readonly string[] KuaiJieKeys =
        {
            "B", "C", "V", "S", "Z", "M", "O", "P", "I", "F", "L",
            "G", "J", "K", "N", "U", "G", "H", "Y", "A", "Esc", "Alt+X",
        };

        private void BuildKuaiJiePanel(MirControl panel)
        {
            // _TileLayout1: list x=22 y=7 w=650 h=380，3 列，列宽 156，列间距 88，行高 30，行间距 18。
            const int listX = 22;
            const int listY = 7;
            const int columnWidth = 156;
            const int columnStep = 156 + 88;
            const int rowStep = 30 + 18;

            for (int i = 0; i < KuaiJieNames.Length; i++)
            {
                int col = i % 3;
                int row = i / 3;
                int x = listX + col * columnStep;
                int y = listY + row * rowStep;

                var item = new MirControl
                {
                    Parent = panel,
                    Location = new Point(x, y),
                    Size = new Size(columnWidth, 26),
                };

                // guajiKeyItemSkin：set_keybg x=82 w=74 h=26，按键背景。
                new MirImageControl
                {
                    Parent = item,
                    Location = new Point(82, 0),
                    Size = new Size(74, 26),
                    AtlasNameKey = "y_common-sheet#set_keybg",
                    NotControl = true,
                };

                new MirLabel
                {
                    Parent = item,
                    Location = new Point(1, 7),
                    Size = new Size(82, 20),
                    Font = FontConst.F12,
                    ForeColour = CommonColor.White,
                    OutLine = true,
                    OutLineColour = CommonColor.Black,
                    Text = KuaiJieNames[i],
                };

                new MirLabel
                {
                    Parent = item,
                    Location = new Point(89, 7),
                    Size = new Size(60, 20),
                    Font = FontConst.F12,
                    ForeColour = CommonColor.White,
                    OutLine = true,
                    OutLineColour = CommonColor.Black,
                    Text = KuaiJieKeys[i],
                };
            }

            // btn_0 x=570 y=390：快捷键修改。
            CreateButton(panel, "快捷键修改", 570, 390, 106, 40, () => { });
        }
    }
}
