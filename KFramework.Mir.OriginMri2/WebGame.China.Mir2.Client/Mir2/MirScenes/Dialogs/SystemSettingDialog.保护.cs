namespace Client.MirScenes.Dialogs
{
    /// <summary>保护页（自动喝药/回城）：原始传奇 SystemSet_bh / guajiSkinrenderbaohu。</summary>
    public sealed partial class SystemSettingDialog
    {
        private static SettingRow[] GetBaoHuRows()
        {
            return new SettingRow[]
            {
                new SettingRow { Key = 1139, Label = "生命低于 X% 使用普通红药", Check = true, Slider = true, DefaultValue = 70 },
                new SettingRow { Key = 1140, Label = "生命低于 X% 自动使用随机石", Check = true, Slider = true, DefaultValue = 30 },
                new SettingRow { Key = 1170, Label = "生命低于 X% 自动使用回城石", Check = true, Slider = true, DefaultValue = 20 },
                new SettingRow { Key = 1186, Label = "魔法低于 X% 使用普通蓝药", Check = true, Slider = true, DefaultValue = 70 },
                new SettingRow { Key = 1187, Label = "生命低于 X% 使用瞬回药", Check = true, Slider = true, DefaultValue = 40 },
                new SettingRow { Key = 1188, Label = "魔法低于 X% 使用瞬回药", Check = true, Slider = true, DefaultValue = 40 },
                new SettingRow { Key = 1190, Label = "生命低于 X% 使用魔血石", Check = true, Slider = true, DefaultValue = 60 },
                new SettingRow { Key = 1191, Label = "魔法低于 X% 使用魔血石", Check = true, Slider = true, DefaultValue = 60 },
                new SettingRow { Key = 2016, Label = "启用保护设置", Check = true },
            };
        }
    }
}
