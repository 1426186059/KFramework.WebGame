namespace Client.MirScenes.Dialogs
{
    /// <summary>设置页（基础显示开关）：原始传奇 SystemSet_jc / guajiSkinrenderjichu。</summary>
    public sealed partial class SystemSettingDialog
    {
        // 原始传奇 settingDic 数字 key 与中文标签（来自 main10.25341.1.min.js）。
        private static SettingRow[] GetJiChuRows()
        {
            return new SettingRow[]
            {
                new SettingRow { Key = 0, Label = "背景音量 / 特效音量 / 场景缩放", Check = false },
                new SettingRow { Key = 1192, Label = "人名显示", Check = true },
                new SettingRow { Key = 1149, Label = "数字显血", Check = true },
                new SettingRow { Key = 1159, Label = "显示称号", Check = true },
                new SettingRow { Key = 1193, Label = "技能快捷显示", Check = true },
                new SettingRow { Key = 1151, Label = "数字飘血", Check = true },
                new SettingRow { Key = 1194, Label = "免 Shift", Check = true },
                new SettingRow { Key = 1195, Label = "显示血条", Check = true },
                new SettingRow { Key = 1131, Label = "怪物显名", Check = true },
                new SettingRow { Key = 1158, Label = "显示封号", Check = true },
                new SettingRow { Key = 1172, Label = "屏蔽召唤物", Check = true },
                new SettingRow { Key = 1196, Label = "屏蔽透明模式", Check = true },
                new SettingRow { Key = 1171, Label = "高帧率模式", Check = true },
                new SettingRow { Key = 1197, Label = "残血提示", Check = true },
                new SettingRow { Key = 1198, Label = "提示职业", Check = true },
                new SettingRow { Key = 2010, Label = "屏蔽小精灵", Check = true },
                new SettingRow { Key = 2011, Label = "显示斗笠", Check = true },
                new SettingRow { Key = 2018, Label = "自动采集", Check = true },
                new SettingRow { Key = 2022, Label = "显示内功条", Check = true },
            };
        }
    }
}
