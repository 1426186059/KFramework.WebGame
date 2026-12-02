using Client.MirControls;
using KFramework.MonoGame;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// 保护页（自动喝药/回城）：原始传奇 SystemSet_bh / guajiSkinrenderbaohu。
    /// 坐标全部来自 gameEui.json 的 guajiSkinrenderbaohu 控件树（730x445），文案来自原始 JS 的 showSystem()。
    /// sliTxt 文本带动态数值（"生命低于X%, xxx"），随对应滑块变化。
    /// </summary>
    public sealed partial class SystemSettingDialog
    {
        private void BuildBaoHuPanel(MirControl panel)
        {
            CreateTitle(panel, "保护设置", 16, 10);

            // 第一行（保护设置区）：回城石 / 随机石。
            CreateBaoHuRow(panel, 1170, "生命低于X%, 自动使用回城石", 53, 43, 304, 59, 38, 64, 70);
            CreateBaoHuRow(panel, 1140, "生命低于X%, 自动使用随机石", 419, 43, 670, 59, 404, 64, 30);
            CreateLine(panel, -1, 107, 730);

            // 恢复设置区：红药 / 蓝药 / 瞬回药 / 魔血石，共 3 行 6 项。
            CreateTitle(panel, "恢复设置", 16, 121);
            CreateBaoHuRow(panel, 1139, "生命低于X%, 使用普通红药", 53, 153, 304, 168, 38, 173, 70);
            CreateBaoHuRow(panel, 1186, "魔法低于X%, 使用普通蓝药", 419, 153, 670, 168, 404, 173, 70);
            CreateBaoHuRow(panel, 1187, "生命低于X%, 使用瞬回药", 53, 228, 304, 245, 38, 249, 40);
            CreateBaoHuRow(panel, 1188, "魔法低于X%, 使用瞬回药", 419, 228, 670, 245, 404, 249, 40);
            CreateBaoHuRow(panel, 1190, "生命低于X%, 使用魔血石", 53, 303, 304, 321, 38, 324, 60);
            CreateBaoHuRow(panel, 1191, "魔法低于X%, 使用魔血石", 419, 303, 670, 321, 404, 324, 60);
            CreateLine(panel, 1, 367, 730);

            CreateTitle(panel, "备注", 16, 381);
            CreateText(panel, "背包中成捆的药水在使用药水时会自动解开", 17, 407, 600);
        }

        /// <summary>保护页一行：动态 sliTxt 文字 + 右侧勾选框 + HSliderSkin3 滑条。</summary>
        private void CreateBaoHuRow(MirControl panel, int key, string template,
                                    int textX, int textY, int checkX, int checkY,
                                    int sliderX, int sliderY, int defaultValue)
        {
            var label = CreateText(panel, string.Empty, textX, textY, 250);
            CreateCheck(panel, key, string.Empty, checkX, checkY, 22);
            CreateSlider(panel, key, sliderX, sliderY, 257, defaultValue,
                         value => label.Text = template.Replace("X", value.ToString()));
            label.Text = template.Replace("X", Settings.GetOriginSettingValue(key, defaultValue).ToString());
        }
    }
}
