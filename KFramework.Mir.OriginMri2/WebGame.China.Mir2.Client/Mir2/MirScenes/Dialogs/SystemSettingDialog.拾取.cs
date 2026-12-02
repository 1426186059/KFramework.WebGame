using Client.MirControls;
using KFramework.MonoGame;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// 拾取页（掉落显示/自动拾取）：原始传奇 ShiQuDialog / guajiShiQuSkin。
    /// 表头坐标来自 gameEui.json 的 guajiShiQuSkin，行模板来自 guajiShiQuRenderSkin（730x45）。
    /// 12 个类型与 typeName 来自原始 5config.pickup 表；每行两个开关（掉落显示/自动拾取）存本地 Settings。
    /// </summary>
    public sealed partial class SystemSettingDialog
    {
        private const int ShiQuShowKeyBase = 50000;   // 掉落显示（state1）
        private const int ShiQuPickKeyBase = 60000;   // 自动拾取（state）

        private static readonly string[] ShiQuTypeNames =
        {
            "基础装备", "沃玛装备", "祖玛装备", "赤月装备", "特殊装备", "雷霆装备",
            "战神装备", "药品", "货币", "材料", "六魄材料", "1阶荒古装备",
        };

        private void BuildShiQuPanel(MirControl panel)
        {
            CreateText(panel, "类型", 57, 9, 100);
            CreateText(panel, "掉落显示", 222, 9, 100);
            CreateText(panel, "自动拾取", 442, 9, 100);
            CreateText(panel, "详细信息", 624, 9, 100);
            CreateLine(panel, -1, 31, 730);

            var list = new MirScrollView2
            {
                Parent = panel,
                Location = new Point(0, 33),
                Size = new Size(730, 410),
            };
            list.SetDataSource(ShiQuTypeNames.Length, 45, CreateShiQuRow, BindShiQuRow);
        }

        private MirControl CreateShiQuRow()
        {
            return new ShiQuRowView();
        }

        private void BindShiQuRow(MirControl view, int index)
        {
            ((ShiQuRowView)view).Bind(ShiQuTypeNames[index], ShiQuShowKeyBase + index, ShiQuPickKeyBase + index);
        }

        /// <summary>拾取页一行：类型名 + 掉落显示勾选 + 自动拾取勾选 + “查看”。</summary>
        private sealed class ShiQuRowView : MirControl
        {
            private readonly MirLabel _name;
            private readonly ShiQuCheck _show;
            private readonly ShiQuCheck _pick;

            public ShiQuRowView()
            {
                Size = new Size(730, 45);

                _name = new MirLabel
                {
                    Parent = this,
                    Location = new Point(20, 12),
                    Size = new Size(200, 20),
                    Font = FontConst.F12,
                    ForeColour = CommonColor.White,
                    OutLine = true,
                    OutLineColour = CommonColor.Black,
                };

                _show = new ShiQuCheck { Parent = this, Location = new Point(242, 11) };
                _pick = new ShiQuCheck { Parent = this, Location = new Point(461, 11) };

                new MirLabel
                {
                    Parent = this,
                    Location = new Point(625, 12),
                    Size = new Size(80, 20),
                    Font = FontConst.F12,
                    ForeColour = CommonColor.White,
                    OutLine = true,
                    OutLineColour = CommonColor.Black,
                    Text = "查看",
                };

                CreateLine(this, -1, 43, 730);
            }

            public void Bind(string name, int showKey, int pickKey)
            {
                _name.Text = name;
                _show.Bind(showKey);
                _pick.Bind(pickKey);
            }
        }

        /// <summary>拾取页两态勾选：hide_unselect / hide_select 互斥。</summary>
        private sealed class ShiQuCheck : MirControl
        {
            private readonly MirImageControl _uncheck;
            private readonly MirImageControl _check;
            private int _key;

            public ShiQuCheck()
            {
                Size = new Size(22, 22);

                _uncheck = new MirImageControl
                {
                    Parent = this,
                    Location = new Point(0, 0),
                    Size = new Size(22, 22),
                    AtlasNameKey = "y_common-sheet#hide_unselect",
                };
                _uncheck.Click += (o, e) => SetChecked(true);

                _check = new MirImageControl
                {
                    Parent = this,
                    Location = new Point(0, 0),
                    Size = new Size(22, 22),
                    AtlasNameKey = "y_common-sheet#hide_select",
                    Visible = false,
                };
                _check.Click += (o, e) => SetChecked(false);
            }

            public void Bind(int key)
            {
                _key = key;
                bool on = Settings.GetOriginSettingState(key);
                _uncheck.Visible = !on;
                _check.Visible = on;
            }

            private void SetChecked(bool value)
            {
                if (_key <= 0)
                {
                    return;
                }

                Settings.SetOriginSettingState(_key, value);
                _uncheck.Visible = !value;
                _check.Visible = value;
            }
        }
    }
}
