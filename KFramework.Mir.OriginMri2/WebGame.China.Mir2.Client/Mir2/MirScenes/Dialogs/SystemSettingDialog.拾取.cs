namespace Client.MirScenes.Dialogs
{
    /// <summary>拾取页（掉落显示/自动拾取）：原始传奇 ShiQuDialog / guajiShiQuSkin。</summary>
    public sealed partial class SystemSettingDialog
    {
        // 原始传奇拾取页没有硬编码 key（遍历 cm.pickup 配置表的 id），本地资源中无该表。
        // 这里用推断 key：货币/装备/道具/药水 各占 2 项（掉落显示 + 自动拾取）。
        private static SettingRow[] GetShiQuRows()
        {
            return new SettingRow[]
            {
                new SettingRow { Key = 3001, Label = "货币 - 掉落显示", Check = true },
                new SettingRow { Key = 3002, Label = "货币 - 自动拾取", Check = true },
                new SettingRow { Key = 3003, Label = "装备 - 掉落显示", Check = true },
                new SettingRow { Key = 3004, Label = "装备 - 自动拾取", Check = true },
                new SettingRow { Key = 3005, Label = "道具 - 掉落显示", Check = true },
                new SettingRow { Key = 3006, Label = "道具 - 自动拾取", Check = true },
                new SettingRow { Key = 3007, Label = "药水 - 掉落显示", Check = true },
                new SettingRow { Key = 3008, Label = "药水 - 自动拾取", Check = true },
            };
        }
    }
}
