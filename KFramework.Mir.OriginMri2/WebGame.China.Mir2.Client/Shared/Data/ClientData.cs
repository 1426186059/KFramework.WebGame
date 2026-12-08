public class ClientMagic
{
    // 只保留玩家运行态：技能身份、等级/快捷键/熟练度、施法时间、服务端拼好的增强提示。
    // 其余静态字段全部从本地 2config/5config 读取。
    // 协议字段代理到底层 PClientMagic（收包零复制）；查表缓存字段保持本地。
    public readonly Web_Mir2.Shared.Protocol.PClientMagic Proto;

    public Spell Spell { get => (Spell)Proto.Spell; set => Proto.Spell = (int)value; }
    public byte Level { get => (byte)Proto.Level; set => Proto.Level = value; }
    public byte MaxLevel { get => (byte)Proto.MaxLevel; set => Proto.MaxLevel = value; }
    public byte Key { get => (byte)Proto.Key; set => Proto.Key = value; }
    public ushort Experience { get => (ushort)Proto.Experience; set => Proto.Experience = value; }
    public long CastTime { get => Proto.CastTime; set => Proto.CastTime = value; }
    public long Delay { get => Proto.Delay; set => Proto.Delay = value; }
    public string TipStats { get => Proto.TipStats; set => Proto.TipStats = value; }

    private static readonly int[] EmptyEffectIds = new int[0];

    private SkillTable _skill;
    private SkillConditionTable _condition;
    private int[] _effectIds;
    private string _show = "";
    private int _cachedSkillId = -1;
    private int _cachedLevel = -1;

    public string Name
    {
        get
        {
            EnsureConfig();
            return _skill == null ? "" : _skill.name;
        }
    }

    public byte BaseCost
    {
        get
        {
            EnsureConfig();
            return _condition == null ? (byte)0 : (byte)Math.Clamp(_condition.mpCost, 0, byte.MaxValue);
        }
    }

    public string OriginIcon
    {
        get
        {
            EnsureConfig();
            return _skill == null ? "" : _skill.icon;
        }
    }

    public int OriginIndex
    {
        get
        {
            EnsureConfig();
            return _skill == null ? 0 : _skill.index;
        }
    }

    /// <summary>协议里可能带 1000000 偏移；自动战斗白名单按原始 5config.skill id 比对。</summary>
    public int OriginSkillId => GetOriginSkillId();

    public string Show
    {
        get
        {
            EnsureConfig();
            return _show;
        }
    }

    /// <summary>原始 5config.skill.isshow != 1 的隐藏技能，原版技能面板不显示也不使用。</summary>
    public bool IsHiddenOriginal
    {
        get
        {
            EnsureConfig();
            return _skill != null && _skill.isshow != 1;
        }
    }

    public byte TargetType
    {
        get
        {
            EnsureConfig();
            return _skill == null ? (byte)0 : (byte)_skill.targetType;
        }
    }

    public bool NeedTarget
    {
        get
        {
            EnsureConfig();
            return _skill != null && _skill.releaseType == 1;
        }
    }

    public int[] EffectIds
    {
        get
        {
            EnsureConfig();
            return _effectIds ?? EmptyEffectIds;
        }
    }

    public byte CommonCd
    {
        get
        {
            EnsureConfig();
            return _skill == null ? (byte)0 : (byte)_skill.commonCd;
        }
    }

    public byte Range
    {
        get
        {
            EnsureConfig();
            return _skill == null ? (byte)0 : (byte)Math.Clamp(_skill.releaseDis, 0, byte.MaxValue);
        }
    }

    /// <summary>原始 5config.skill.isAuto：1=允许自动战斗选用。</summary>
    public bool IsAuto
    {
        get
        {
            EnsureConfig();
            return _skill != null && _skill.isAuto == 1;
        }
    }

    public ClientMagic() : this(new Web_Mir2.Shared.Protocol.PClientMagic()) { }

    public ClientMagic(Web_Mir2.Shared.Protocol.PClientMagic proto)
    {
        Proto = proto ?? new Web_Mir2.Shared.Protocol.PClientMagic();
    }

    public Web_Mir2.Shared.Protocol.PClientMagic ToProto() => Proto;

    // 升级门槛直接读本地 2config.skills_condition，不再走协议下发。
    public byte GetLevelRequirement(int level)
    {
        return (byte)Math.Clamp(ExcelTableMgr.GetSkillNeedLevel(GetOriginSkillId(), level + 1), 0, byte.MaxValue);
    }

    public ushort GetNeedExperience(int level)
    {
        return (ushort)Math.Clamp(ExcelTableMgr.GetSkillNeedExp(GetOriginSkillId(), level + 1), 0, ushort.MaxValue);
    }

    // 缓存当前技能的配置快照：静态表项只查一次，Level 变化时才刷新等级相关项。
    private void EnsureConfig()
    {
        int skillId = GetOriginSkillId();
        int runtimeLevel = (int)Level;
        int configLevel = Math.Max(1, runtimeLevel + 1);

        if (_skill == null || _cachedSkillId != skillId)
        {
            ExcelTableMgr.TryGetSkill(skillId, out _skill);
            _show = ExcelTableMgr.GetSkillShow(skillId);
            _cachedSkillId = skillId;
            _cachedLevel = -1;
        }

        if (_condition == null || _cachedLevel != runtimeLevel)
        {
            ExcelTableMgr.TryGetSkillCondition(skillId, configLevel, out _condition);
            _effectIds = ExcelTableMgr.GetSkillEffectIds(skillId, runtimeLevel);
            _cachedLevel = runtimeLevel;
        }
    }

    // 协议里 1..255 的旧技能 id 加了 1000000 偏移避让，读配置表时还原为原始 id。
    private int GetOriginSkillId()
    {
        int id = (int)Spell;
        if (id >= 1000000 && id < 1000256)
        {
            id -= 1000000;
        }
        return id;
    }

    // 是否已学会：MaxLevel>0 表示技能书/自动学会已解锁。
    public bool IsLearned()
    {
        return MaxLevel > 0;
    }

}

public class ClientRecipeInfo
{
    public uint Gold;
    public byte Chance;
    public UserItem Item;
    public List<UserItem> Tools = new List<UserItem>();
    public List<UserItem> Ingredients = new List<UserItem>();

    public ClientRecipeInfo() { }
}

public class ClientMail
{
    public ulong MailID;
    public string SenderName;
    public string Message;
    public bool Opened, Locked, CanReply, Collected;

    public DateTime DateSent;

    public uint Gold;
    public List<UserItem> Items = new List<UserItem>();

    public ClientMail() { }
}

public class ClientAuction
{
    public ulong AuctionID;
    public UserItem Item;
    public string Seller = string.Empty;
    public uint Price;
    public DateTime ConsignmentDate = DateTime.MinValue;
    public MarketItemType ItemType;

    public ClientAuction() { }
}

public class ClientMovementInfo
{
    public int Destination;
    public string Title;
    public Point Location;
    public int Icon;

    public ClientMovementInfo() { }
}

// 与服务端 NPCInfoRunItem 同构：静态配置只读转发 NPCInfoTable，运行期数据（ObjectID/Icon）自有。
public class ClientNPCInfoRunItem
{
    public NPCInfoTable Info { get; private set; }

    // 运行期字段（Table 中没有）。
    public uint ObjectID;
    public int Icon;

    public int Index { get { return Info.Index; } }
    public string FileName { get { return Info.FileName; } }
    public string Name { get { return Info.Name; } }
    public int MapIndex { get { return Info.MapIndex; } }
    public Point Location { get { return new Point(Info.Location.X, Info.Location.Y); } }
    public ushort Rate { get { return Info.Rate; } }
    public ushort Image { get { return Info.Image; } }
    public bool ShowOnBigMap { get { return Info.ShowOnBigMap; } }
    public int BigMapIcon { get { return Info.BigMapIcon; } }
    public bool CanTeleportTo { get { return Info.CanTeleportTo; } }

    public ClientNPCInfoRunItem(NPCInfoTable info)
    {
        if (info == null)
        {
            throw new System.InvalidOperationException("ClientNPCInfoRunItem 需要有效的 NPCInfoTable。");
        }
        Info = info;
    }
}

public class ClientMapInfo
{
    public int Width;
    public int Height;
    public int BigMap;
    public string Title;
    public List<ClientMovementInfo> Movements = new List<ClientMovementInfo>();
    public List<ClientNPCInfoRunItem> NPCs = new List<ClientNPCInfoRunItem>();
    public ClientMapInfo() { }

}

// 与服务端 QuestInfoRunItem 同构：静态配置只读转发 QuestInfoTable，
// 派生的对话文本/奖励列表与运行期 NPC ObjectID 自有（Table 无这些字段）。
public class ClientQuestInfoRunItem
{
    public QuestInfoTable Info { get; private set; }

    // 运行期字段（Table 中没有）。
    public uint StartNpcObjectID;
    public uint FinishNpcObjectID;

    // 由 Table 的 tip3/goalinfo/completeinfo/reward 派生，构造时填充。
    public List<string> Description = new List<string>();
    public List<string> TaskDescription = new List<string>();
    public List<string> ReturnDescription = new List<string>();
    public List<string> CompletionDescription = new List<string>();
    public List<string> PlayerTaskTalk = new List<string>();
    public List<QuestItemReward> RewardsFixedItem = new List<QuestItemReward>();
    public List<QuestItemReward> RewardsSelectItem = new List<QuestItemReward>();

    // 运行期会被服务端对话包覆写（GameScene.任务.cs）。
    public string StartNpcName = string.Empty;

    public int Index { get { return Info.Index; } }
    public string Name { get { return Info.Name; } }
    public string Group { get { return Info.Group; } }
    public int StartNpcIndex { get { return Info.fnpc; } }
    public int FinishNpcIndex { get { return Info.tnpc > 0 ? Info.tnpc : Info.fnpc; } }
    public int MinLevelNeeded { get { return Info.RequiredMinLevel; } }
    public int MaxLevelNeeded { get { return Info.RequiredMaxLevel; } }
    public int QuestNeeded { get { return Info.RequiredQuest; } }
    public RequiredClass ClassNeeded { get { return Info.RequiredClass; } }
    public QuestType Type { get { return Info.Type; } }
    public int TimeLimitInSeconds { get { return Info.TimeLimitInSeconds; } }
    public uint RewardGold { get { return Info.GoldReward; } }
    public uint RewardExp { get { return Info.ExpReward; } }
    public uint RewardCredit { get { return Info.CreditReward; } }

    public bool SameFinishNPC
    {
        get
        {
            if (StartNpcIndex > 0 && FinishNpcIndex > 0)
            {
                return StartNpcIndex == FinishNpcIndex;
            }
            return StartNpcObjectID == FinishNpcObjectID;
        }
    }

    public ClientQuestInfoRunItem(QuestInfoTable info)
    {
        if (info == null)
        {
            throw new System.InvalidOperationException("ClientQuestInfoRunItem 需要有效的 QuestInfoTable。");
        }
        Info = info;
    }

    public QuestIcon GetQuestIcon(bool taken = false, bool completed = false)
    {
        QuestIcon icon = QuestIcon.None;

        switch (Type)
        {
            case QuestType.Main:
                if (completed)
                    icon = QuestIcon.QuestionGreen;
                else if (taken)
                    icon = QuestIcon.QuestionWhite;
                else
                    icon = QuestIcon.ExclamationGreen;
                break;
            case QuestType.WdLogin:
            case QuestType.Xuanshang:
            case QuestType.Xuanshang101:
            case QuestType.Xuanshang102:
            case QuestType.Xuanshang103:
            case QuestType.Xuanshang104:
            case QuestType.Xuanshang105:
            case QuestType.Xuanshang106:
            case QuestType.Xuanshang107:
            case QuestType.Xuanshang108:
            case QuestType.Xuanshang109:
            case QuestType.Xuanshang110:
            case QuestType.Xuanshang120:
            case QuestType.Xuanshang201:
                if (completed)
                    icon = QuestIcon.QuestionBlue;
                else if (taken)
                    icon = QuestIcon.QuestionWhite;
                else
                    icon = QuestIcon.ExclamationBlue;
                break;
            default:
                if (completed)
                    icon = QuestIcon.QuestionYellow;
                else if (taken)
                    icon = QuestIcon.QuestionWhite;
                else
                    icon = QuestIcon.ExclamationYellow;
                break;
        }

        return icon;
    }
}

public enum QuestTargetType : byte
{
    Monster = 0,
    NPC = 1,
}

public class QuestTaskTarget
{
    public QuestTargetType Type;
    public string Name = string.Empty;
    public uint MapIndex;
    public int X;
    public int Y;
    public uint MonsterIndex;   // 怪物类目标：怪物索引，传送时用于定位活体怪物落在旁边

    public QuestTaskTarget() { }
}

public class ClientBuff // 客户端 Buff 运行态数据
{
    private readonly Web_Mir2.Shared.Protocol.PClientBuff Proto; // 底层 proto 对象（标量字段代理）

    public BuffType Type { get => (BuffType)Proto.Type; set => Proto.Type = (int)value; } // Buff 类型
    public string Caster { get => Proto.Caster; set => Proto.Caster = value; } // 施法者名称
    public bool Visible { get => Proto.Visible; set => Proto.Visible = value; } // 是否可见
    public uint ObjectID { get => Proto.ObjectID; set => Proto.ObjectID = value; } // 来源对象 ID
    public long ExpireTime { get => Proto.ExpireTime; set => Proto.ExpireTime = value; } // 到期时间戳
    public bool Infinite { get => Proto.Infinite; set => Proto.Infinite = value; } // 是否永久持续
    public bool Paused { get => Proto.Paused; set => Proto.Paused = value; } // 是否暂停计时

    public readonly Stats Stats = new Stats(); // Buff 属性加成
    public readonly int[] Values; // Buff 附加参数

    public ClientBuff()
    {
        //现阶段,客户端只用到1个参数,所以直接写死为1,后续如果需要用到多个参数,再改成List<int>
        Values = new int[1];
    }

    public ClientBuff(Web_Mir2.Shared.Protocol.PClientBuff proto)
    {
        PrintTool.Assert(proto != null, "ClientBuff 构造时 proto 不能为 null。");
        Proto = proto;
        Stats.FromProto(Proto.Stats);
        Values = new int[Proto.Values.Count];
        for (int i = 0; i < Proto.Values.Count; i++)
        {
            Values[i] = Proto.Values[i];
        }
    }

}
