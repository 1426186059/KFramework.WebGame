namespace Client.MirScenes.Dialogs
{
    /// <summary>战斗页（挂机/技能/屏蔽）：原始传奇 SystemSet_zd / guajiSkinrenderzidong。</summary>
    public sealed partial class SystemSettingDialog
    {
        private static SettingRow[] GetZDongRows()
        {
            return new SettingRow[]
            {
                new SettingRow { Key = 1199, Label = "自动走位", Check = true },
                new SettingRow { Key = 1200, Label = "持续攻击", Check = true },
                new SettingRow { Key = 1155, Label = "屏蔽特效", Check = true },
                new SettingRow { Key = 1201, Label = "屏蔽阵法", Check = true },
                new SettingRow { Key = 1153, Label = "屏蔽玩家", Check = true },
                new SettingRow { Key = 1156, Label = "屏蔽怪物", Check = true },
                new SettingRow { Key = 1154, Label = "屏蔽己方玩家", Check = true },
                new SettingRow { Key = 2017, Label = "自动神宠技能", Check = true },
                new SettingRow { Key = 1203, Label = "移动刺杀", Check = true },
                new SettingRow { Key = 1204, Label = "自动烈火", Check = true },
                new SettingRow { Key = 1205, Label = "自动逐日", Check = true },
                new SettingRow { Key = 1206, Label = "隔位刺杀", Check = true },
                new SettingRow { Key = 1207, Label = "智能半月", Check = true },
                new SettingRow { Key = 1208, Label = "自动开天", Check = true },
                new SettingRow { Key = 1209, Label = "智能野蛮", Check = true },
                new SettingRow { Key = 1210, Label = "烈火提示", Check = true },
                new SettingRow { Key = 1211, Label = "逐日提示", Check = true },
                new SettingRow { Key = 1241, Label = "自动十步一杀", Check = true },
                new SettingRow { Key = 1212, Label = "自动开盾", Check = true },
                new SettingRow { Key = 1213, Label = "自动火墙", Check = true },
                new SettingRow { Key = 1214, Label = "单体技能", Check = true },
                new SettingRow { Key = 1215, Label = "群怪技能", Check = true },
                new SettingRow { Key = 1239, Label = "自动狂雷紫电", Check = true },
                new SettingRow { Key = 1242, Label = "技能间隔接平砍", Check = true },
                new SettingRow { Key = 1216, Label = "自动施毒", Check = true },
                new SettingRow { Key = 1217, Label = "自动幽灵盾", Check = true },
                new SettingRow { Key = 1218, Label = "自动神圣战甲术", Check = true },
                new SettingRow { Key = 1219, Label = "生命值低于 X% 时使用", Check = true, Slider = true, DefaultValue = 50 },
                new SettingRow { Key = 1220, Label = "自动召唤", Check = true },
                new SettingRow { Key = 1221, Label = "单体技能", Check = true },
                new SettingRow { Key = 1222, Label = "技能间隔接平砍", Check = true },
                new SettingRow { Key = 1223, Label = "治愈术治疗自己", Check = true },
                new SettingRow { Key = 1224, Label = "自动真气", Check = true },
                new SettingRow { Key = 1240, Label = "自动召唤骨龙", Check = true },
            };
        }
    }
}
