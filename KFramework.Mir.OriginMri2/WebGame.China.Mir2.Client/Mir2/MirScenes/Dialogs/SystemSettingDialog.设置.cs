using Client.MirControls;
using Client.MirSounds;
using KFramework.MonoGame;
using System;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// 设置页（基础显示开关）一比一还原：原始传奇 SystemSet_jc / guajiSkinrenderjichu。
    /// 坐标全部来自 gameEui.json 的 guajiSkinrenderjichu 控件树（730x445），JS 运行时未覆盖。
    /// </summary>
    public sealed partial class SystemSettingDialog
    {
        // gameEui: _Group1 x=31 y=10，16 个 jbcheck 四列 x=0/171/342/514，四行 y=0/58/116/174。
        private static readonly int[] JiChuCheckKeys =
        {
            1192, 1149, 1159, 1193,   // jbcheck0..3
            1151, 1194, 1195, 1131,   // jbcheck4..7
            1158, 1172, 1196, 1171,   // jbcheck8..11
            1197, 1198, 2010, 2011,   // jbcheck12..15
        };

        private static readonly int[] JiChuCheckX = { 0, 171, 342, 514 };
        private static readonly int[] JiChuCheckY = { 0, 58, 116, 174 };

        // gameEui: slider3 x=25 y=274 w=572（地图缩放 1185）；slider x=25 y=334 w=282（背景音量 1162）；slider1 x=317 y=334 w=282（特效音量 1163）。
        private const int JiChuGroupX = 31;
        private const int JiChuGroupY = 10;

        private void BuildJiChuPanel(MirControl panel)
        {
            // 16 个 SetSelectItem：勾选帧(hide_select/hide_unselect) + 中文标签。
            string[] labels =
            {
                "人名显示", "数字显血", "显示称号", "技能快捷显示",
                "数字飘血", "免 Shift", "显示血条", "怪物显名",
                "显示封号", "屏蔽召唤物", "屏蔽透明模式", "高帧率模式",
                "残血提示", "提示职业", "屏蔽小精灵", "显示斗笠",
            };

            for (int i = 0; i < JiChuCheckKeys.Length; i++)
            {
                int col = i % 4;
                int row = i / 4;
                int key = JiChuCheckKeys[i];
                Point pos = new Point(JiChuGroupX + JiChuCheckX[col], JiChuGroupY + JiChuCheckY[row]);

                var check = new JiChuCheckItem(key, labels[i])
                {
                    Parent = panel,
                    Location = pos,
                };
            }

            // 场景缩放：txt3 x=31 y=253；hsliderBg3 x=31 y=277 w=555；slider3 x=25 y=274 w=572。
            new MirLabel
            {
                Parent = panel,
                Location = new Point(31, 253),
                Size = new Size(200, 20),
                Font = FontConst.F12,
                ForeColour = CommonColor.White,
                Text = "场景缩放",
            };

            var scaleBar = new MirProgressBar
            {
                Parent = panel,
                Location = new Point(31, 277),
                Size = new Size(555, 14),
                AtlasNameKey = "y_common-sheet#set_jdtBg",
                Minimum = 0f,
                Maximum = 100f,
                Value = Settings.GetOriginSettingValue(1185, 52),
            };
            scaleBar.Fill.AtlasNameKey = "y_common-sheet#set_jdt";

            // 背景音量：txt1 x=31 y=314；slider x=25 y=334 w=282。
            new MirLabel
            {
                Parent = panel,
                Location = new Point(31, 314),
                Size = new Size(200, 20),
                Font = FontConst.F12,
                ForeColour = CommonColor.White,
                Text = "背景音量",
            };
            CreateJiChuSlider(panel, new Point(25, 334), 282, 1162, 100, "背景音量");

            // 特效音量：txt2 x=325 y=314；slider1 x=317 y=334 w=282。
            new MirLabel
            {
                Parent = panel,
                Location = new Point(325, 314),
                Size = new Size(200, 20),
                Font = FontConst.F12,
                ForeColour = CommonColor.White,
                Text = "特效音量",
            };
            CreateJiChuSlider(panel, new Point(317, 334), 282, 1163, 100, "特效音量");

            // 底部按钮（gameEui：btn0 x48 y384；btn2 x598 y384；btn5/6/7 x598 y252/296/340）。
            CreateJiChuButton(panel, "礼包码兑换", new Point(48, 384), () => { });
            CreateJiChuButton(panel, "切换角色", new Point(598, 384), () => { });
            CreateJiChuButton(panel, "注销账号", new Point(598, 252), () => { });
            CreateJiChuButton(panel, "用户隐私协议", new Point(598, 296), () => { });
            CreateJiChuButton(panel, "用户注册协议", new Point(598, 340), () => { });
        }

        private void CreateJiChuSlider(MirControl panel, Point pos, int width, int key, int defaultValue, string label)
        {
            var slider = new MirSlider2
            {
                Parent = panel,
                Location = pos,
                Size = new Size(width, 20),
            };
            slider.Value = Settings.GetOriginSettingValue(key, defaultValue);
            slider.ValueChanged += (s, value) => Settings.SetOriginSettingValue(key, value);
        }

        private void CreateJiChuButton(MirControl panel, string text, Point pos, Action onClick)
        {
            // Button23Skin: 106x40，图 com_z_btn_1，按下 com_z_btn_1_1。
            var btn = new MirButton
            {
                Parent = panel,
                Location = pos,
                Size = new Size(106, 40),
                Sound = SoundList.ButtonA,
                AtlasNameKey = "y_common-sheet#com_z_btn_1",
                PressedAtlasFrame = "com_z_btn_1_1",
            };
            btn.Label.Text = text;
            btn.Label.ForeColour = CommonColor.White;
            btn.Label.OutLine = true;
            btn.Click += (o, e) => onClick();
        }

        /// <summary>原始传奇 SetSelectItem：一个勾选图 + 右侧文字（对应 hide_unselect/hide_select）。</summary>
        private sealed class JiChuCheckItem : MirControl
        {
            private readonly int _key;
            private readonly MirImageControl _uncheck;
            private readonly MirImageControl _check;

            public JiChuCheckItem(int key, string label)
            {
                _key = key;
                Size = new Size(160, 30);

                _uncheck = new MirImageControl
                {
                    Parent = this,
                    Location = new Point(0, 2),
                    Size = new Size(22, 22),
                    AtlasNameKey = "y_common-sheet#hide_unselect",
                };
                _uncheck.Click += (o, e) => SetChecked(true);

                _check = new MirImageControl
                {
                    Parent = this,
                    Location = _uncheck.Location,
                    Size = _uncheck.Size,
                    AtlasNameKey = "y_common-sheet#hide_select",
                    Visible = false,
                };
                _check.Click += (o, e) => SetChecked(false);

                new MirLabel
                {
                    Parent = this,
                    Location = new Point(28, 5),
                    Size = new Size(130, 20),
                    Font = FontConst.F12,
                    ForeColour = CommonColor.White,
                    OutLine = true,
                    OutLineColour = CommonColor.Black,
                    Text = label,
                };

                bool on = Settings.GetOriginSettingState(key);
                _uncheck.Visible = !on;
                _check.Visible = on;
            }

            private void SetChecked(bool value)
            {
                Settings.SetOriginSettingState(_key, value);
                _uncheck.Visible = !value;
                _check.Visible = value;
            }
        }

    }
}
