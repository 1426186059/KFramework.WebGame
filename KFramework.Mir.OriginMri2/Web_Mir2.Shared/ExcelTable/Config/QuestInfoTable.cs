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
}
