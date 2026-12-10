using System.Collections.Generic;

namespace Web_Mir2.Shared
{
    // 静态配置 DTO：只保存 QuestInfo.json 里的原始列，不保存任何运行期解析结果或 NPC 绑定。
    // 运行期数据全部在 QuestInfoRunItem（QuestInfoRunItem.cs）。

    public sealed class QuestOriginReward
    {
        public int ItemIndex { get; set; }
        public uint Count { get; set; }
        public string ItemName { get; set; } = "";
        public bool ItemResolved { get; set; }
    }

    public sealed class QuestOriginKill
    {
        public int MonsterIndex { get; set; }
        public int Count { get; set; }
        public string MonsterName { get; set; } = "";
        public bool MonsterResolved { get; set; }
    }

    public sealed class QuestOriginSkillGoal
    {
        public int Career { get; set; }
        public int BookId { get; set; }
        public string SkillName { get; set; } = "";
        public int GoalId { get; set; }
    }

    public sealed class QuestOriginAlternate
    {
        public string Name { get; set; } = "";
        public string Tip3 { get; set; } = "";
        public string RewardText { get; set; } = "";
        public string CompleteInfo { get; set; } = "";
        public string Rewards { get; set; } = "";
        public int StartNpcId { get; set; }
        public int FinishNpcId { get; set; }
    }

    public sealed class QuestInfoTable
    {
        public int Index { get; set; }

        public string source { get; set; } = "";
        public int originTaskId { get; set; }
        public int fnpc { get; set; }
        public int tnpc { get; set; }
        public string fnpcName { get; set; } = "";
        public string tnpcName { get; set; } = "";
        public int next { get; set; }
        public int requiredQuestId { get; set; }
        public int state { get; set; }
        public int taskgroupid { get; set; }
        public string condition { get; set; } = "";
        public string conditionText { get; set; } = "";
        public string rewards { get; set; } = "";
        public string reward { get; set; } = "";
        public string tip3 { get; set; } = "";
        public string completeinfo { get; set; } = "";
        public int goalid { get; set; }
        public int goaltype { get; set; }
        public int goalcount { get; set; }
        public int goalmapid { get; set; }
        public int goalx { get; set; }
        public int goaly { get; set; }
        public string goalinfo { get; set; } = "";
        public string goalparams { get; set; } = "";
        public bool goalmultitarget { get; set; }
        public string trackingGoalRich { get; set; } = "";
        public string trackingCompleteRich { get; set; } = "";
        public List<QuestOriginKill> originKillRefs { get; set; } = new List<QuestOriginKill>();
        public List<QuestOriginSkillGoal> skillGoals { get; set; } = new List<QuestOriginSkillGoal>();
        public QuestOriginAlternate alternate { get; set; }

        public string Name { get; set; } = string.Empty;
        public string Group { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public string GotoMessage { get; set; } = string.Empty;
        public string KillMessage { get; set; } = string.Empty;
        public string ItemMessage { get; set; } = string.Empty;
        public string FlagMessage { get; set; } = string.Empty;

        public int RequiredMinLevel { get; set; }
        public int RequiredMaxLevel { get; set; }
        public int RequiredQuest { get; set; }
        public RequiredClass RequiredClass { get; set; } = RequiredClass.None;
        public QuestType Type { get; set; }
        public int TimeLimitInSeconds { get; set; }

        // 任务奖励数值：QuestInfo.json 里本来就有这三列，之前静态 DTO 漏声明导致反序列化被丢弃，
        // 运行期 ExpReward 永远是 0 → 领奖时 GainExp(0) 直接 return，经验不到账也不弹左侧提示。
        public uint GoldReward { get; set; }
        public uint ExpReward { get; set; }
        public uint CreditReward { get; set; }

        public List<OriginBoxRewardTable> OriginRewards { get; set; } = new List<OriginBoxRewardTable>();

        public override string ToString()
        {
            return string.Format("{0}:   {1}", Index, Name);
        }
    }

    /// <summary>「学习技能」支线（goaltype=516）的目标文本按职业本地化。
    /// 配置表里 goalinfo / trackingGoalRich / TaskDescription 写死的是战士技能名（"升到25级学习 刺杀剑术"），
    /// 各职业真正的目标技能在 skillGoals 里（Career：1 战 / 2 法 / 3 道，对应 MirClass 的值 + 1）。
    /// 两端显示前都要过这里，否则道士/法师会看到战士的技能名。</summary>
    public static class QuestSkillGoalText
    {
        /// <summary>去掉 SkillName 的等级前缀："升到25级 刺杀剑术" → "刺杀剑术"（无前缀原样返回）。</summary>
        public static string StripLevelPrefix(string skillName)
        {
            if (string.IsNullOrEmpty(skillName)) return skillName;
            if (!skillName.StartsWith("升到", System.StringComparison.Ordinal)) return skillName;
            int i = skillName.IndexOf('级');
            if (i < 0 || i + 1 >= skillName.Length) return skillName;
            return skillName.Substring(i + 1).Trim();
        }

        /// <summary>把文本里的战士技能名替换成本职业技能名。skillGoals 为空（非学习技能任务）时原样返回。</summary>
        public static string Localize(List<QuestOriginSkillGoal> skillGoals, string text, int career)
        {
            if (skillGoals == null || skillGoals.Count == 0 || string.IsNullOrEmpty(text)) return text;

            QuestOriginSkillGoal warrior = null;
            QuestOriginSkillGoal mine = null;
            for (int i = 0; i < skillGoals.Count; i++)
            {
                QuestOriginSkillGoal g = skillGoals[i];
                if (g == null) continue;
                if (g.Career == 1) warrior = g;
                if (g.Career == career) mine = g;
            }

            if (warrior == null || mine == null) return text;

            string from = StripLevelPrefix(warrior.SkillName);
            string to = StripLevelPrefix(mine.SkillName);
            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || from == to) return text;

            return text.Replace(from, to);
        }
    }
}
