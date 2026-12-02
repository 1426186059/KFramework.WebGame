namespace Client.MirScenes.Dialogs
{
    /// <summary>快捷页（快捷键说明）：原始传奇 SystemSet_key / guajiKeySkin。</summary>
    public sealed partial class SystemSettingDialog
    {
        private static SettingRow[] GetKuaiJieRows()
        {
            return new SettingRow[]
            {
                new SettingRow { Key = 0, Label = "背包 B/F10   角色 C/F9   技能 V/F11   设置 S/F12", Check = false },
                new SettingRow { Key = 0, Label = "挂机 Z   地图 M   商铺 O   拍卖 P   合成 I", Check = false },
                new SettingRow { Key = 0, Label = "行会 F   强星 L   组队 G   转生 J   装扮 K", Check = false },
                new SettingRow { Key = 0, Label = "排行 N   熔炉 U   社交 G   模式切换 H", Check = false },
                new SettingRow { Key = 0, Label = "切换目标 Y   宠物切换 A   关闭界面 Esc", Check = false },
                new SettingRow { Key = 0, Label = "返回创角 Alt+X", Check = false },
            };
        }
    }
}
