using Client.MirControls;
using KFramework.MonoGame;
using System;

namespace Client.MirScenes.Dialogs
{
    /// <summary>
    /// 战斗页（挂机/技能/屏蔽）：原始传奇 SystemSet_zd / guajiSkinrenderzidong。
    /// 坐标来自 gameEui.json 的 guajiSkinrenderzidong 控件树（730x445），文案来自原始 JS 的 showSystem()。
    /// 综合区 7 个通用开关 + 战士/法师/道士三套技能开关，职业标签点击循环切换（本地 Settings 记住）。
    /// </summary>
    public sealed partial class SystemSettingDialog
    {
        private const int ZdCareerKey = 4001;
        private static readonly string[] ZdCareerNames = { "战士", "法师", "道士" };

        private readonly MirControl[] _zdGroups = new MirControl[3];
        private MirLabel _zdCareerLabel;

        // 综合区开关（_Group1 x=31 y=48，子项相对坐标）。
        private static readonly int[] ZdCommonKeys = { 1199, 1200, 1155, 1201, 1153, 1156, 1154, 2017 };
        private static readonly string[] ZdCommonLabels =
        {
            "自动走位", "持续攻击", "屏蔽特效", "屏蔽阵法", "屏蔽玩家", "屏蔽怪物", "屏蔽己方玩家", "自动神宠技能",
        };
        private static readonly int[] ZdCommonX = { 0, 171, 342, 514, 0, 171, 342, 514 };
        private static readonly int[] ZdCommonY = { 0, 0, 0, 0, 58, 58, 58, 58 };

        // 战士技能（zsGroup）。
        private static readonly int[] ZsKeys = { 1203, 1204, 1205, 1206, 1207, 1208, 1209, 1210, 1211, 1241 };
        private static readonly string[] ZsLabels =
        {
            "移动刺杀", "自动烈火", "自动逐日", "隔位刺杀", "智能半月", "自动开天", "智能野蛮", "烈火提示", "逐日提示", "自动十步一杀",
        };
        private static readonly int[] ZsX = { 0, 171, 342, 514, 0, 171, 342, 514, 0, 171 };
        private static readonly int[] ZsY = { 0, 0, 0, 0, 58, 58, 58, 58, 116, 116 };

        // 法师技能（fsGroup）。
        private static readonly int[] FsKeys = { 1212, 1213, 1214, 1215, 1239, 1242 };
        private static readonly string[] FsLabels = { "自动开盾", "自动火墙", "单体技能", "群怪技能", "自动狂雷紫电", "技能间隔接平砍" };
        private static readonly int[] FsX = { 0, 171, 342, 0, 342, 342 };
        private static readonly int[] FsY = { 0, 0, 0, 58, 58, 116 };

        // 道士技能（dsGroup）。
        private static readonly int[] DsKeys = { 1216, 1217, 1218, 1219, 1220, 1221, 1222, 1223, 1224, 1240 };
        private static readonly string[] DsLabels =
        {
            "自动施毒", "自动幽灵盾", "自动神圣战甲术", "生命值低于X%时使用", "自动召唤", "单体技能", "技能间隔接平砍", "治愈术治疗自己", "自动真气", "自动召唤骨龙",
        };
        private static readonly int[] DsX = { 0, 171, 342, 0, 342, 0, 342, 514, 0, 171 };
        private static readonly int[] DsY = { 0, 0, 0, 58, 58, 116, 116, 116, 174, 174 };

        private void BuildZDongPanel(MirControl panel)
        {
            CreateTitle(panel, "综合", 17, 15);

            // 综合区 _Group1 x=31 y=48：8 个通用开关（含 JS 的 jbcheck7 自动神宠技能）。
            var common = new MirControl
            {
                Parent = panel,
                Location = new Point(31, 48),
                Size = new Size(683, 95),
            };
            for (int i = 0; i < ZdCommonKeys.Length; i++)
            {
                CreateCheck(common, ZdCommonKeys[i], ZdCommonLabels[i], ZdCommonX[i], ZdCommonY[i], 160);
            }

            // txt_career x=17 y=163：点击循环切换 战士/法师/道士。
            _zdCareerLabel = new MirLabel
            {
                Parent = panel,
                Location = new Point(17, 163),
                Size = new Size(120, 26),
                Font = FontConst.F14Bold,
                ForeColour = CommonColor.White,
                OutLine = true,
                OutLineColour = CommonColor.Black,
                Text = ZdCareerNames[0],
            };
            _zdCareerLabel.Click += (o, e) =>
            {
                int next = (Settings.GetOriginSettingValue(ZdCareerKey, 0) + 1) % ZdCareerNames.Length;
                Settings.SetOriginSettingValue(ZdCareerKey, next);
                ApplyZdCareer();
            };

            // 三个职业组都在 x=31 y=198，互斥显示。
            _zdGroups[0] = BuildZdSkillGroup(panel, ZsKeys, ZsLabels, ZsX, ZsY, -1);
            _zdGroups[1] = BuildZdSkillGroup(panel, FsKeys, FsLabels, FsX, FsY, -1);
            _zdGroups[2] = BuildZdSkillGroup(panel, DsKeys, DsLabels, DsX, DsY, 3); // 道士第4项带数值滑条

            ApplyZdCareer();
        }

        private MirControl BuildZdSkillGroup(MirControl panel, int[] keys, string[] labels, int[] xs, int[] ys, int valueIndex)
        {
            var group = new MirControl
            {
                Parent = panel,
                Location = new Point(31, 198),
                Size = new Size(684, 190),
            };
            for (int i = 0; i < keys.Length; i++)
            {
                string label = labels[i];
                CreateCheck(group, keys[i], label, xs[i], ys[i], 165);

                // showValue 项（如道士"生命值低于X%时使用"）：附加一个数值滑条。
                if (i == valueIndex)
                {
                    var valueLabel = CreateText(group, string.Empty, xs[i] + 168, ys[i] + 5, 40);
                    CreateSlider(group, keys[i], xs[i] + 105, ys[i] + 5, 60, 50,
                                 value => valueLabel.Text = value.ToString());
                    valueLabel.Text = Settings.GetOriginSettingValue(keys[i], 50).ToString();
                }
            }
            return group;
        }

        private void ApplyZdCareer()
        {
            int career = Settings.GetOriginSettingValue(ZdCareerKey, 0);
            if (career < 0 || career >= ZdCareerNames.Length)
            {
                career = 0;
            }

            if (_zdCareerLabel != null)
            {
                _zdCareerLabel.Text = ZdCareerNames[career];
            }
            for (int i = 0; i < _zdGroups.Length; i++)
            {
                if (_zdGroups[i] != null)
                {
                    _zdGroups[i].Visible = i == career;
                }
            }
        }
    }
}
