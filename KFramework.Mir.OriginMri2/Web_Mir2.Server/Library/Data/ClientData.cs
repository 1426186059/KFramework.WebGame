using System.Drawing;

public class ClientMagic
{
    public string Name;
    public Spell Spell;
    public byte BaseCost, LevelCost, Icon;
    // 原始传奇技能可升到 7 级（skills_condition 的 skilled 有 1~7 级），协议保留 1~8 级字段。
    public byte Level1, Level2, Level3, Level4, Level5, Level6, Level7, Level8;
    public ushort Need1, Need2, Need3, Need4, Need5, Need6, Need7, Need8;

    public byte Level, MaxLevel, Key, Range;
    public ushort Experience;

    public bool IsTempSpell;
    public long CastTime, Delay;

    // 原始传奇技能图标号（如 "11021"），客户端据此从 CDN 加载 assets/resource/icon/skills/{号}.png
    public string OriginIcon = "";

    // 原始传奇技能面板排序号，对应 5config.skill.index，由服务端 S.NewMagic 下发。
    public int OriginIndex;

    // 原始传奇技能提示正文：skills_condition[id][level].show（Lv1 口径）。
    public string Show = "";

    // 在原始说明后追加的增强提示：当前等级属性加成 / 消耗魔法 / CD时间。
    public string TipStats = "";

    // 原始传奇技能：目标类型（1=敌方，3=自身/增益）、是否需要指向目标、特效 id 列表，由服务端 S.NewMagic 下发。
    // NeedTarget 由 releaseType==1 计算（原始配置里 targetType 对召唤/火符都是1，区分不了；releaseType 才是释放方式）。
    public byte TargetType;
    public bool NeedTarget;
    public int[] EffectIds = new int[0];
    // 原始传奇 5config.skill.commonCd：1=放技能时触发公共CD（所有技能短暂锁定）。
    public byte CommonCd;

    public ClientMagic() { }

    public ClientMagic(BinaryReader reader)
    {
        Name = reader.ReadString();
        Spell = (Spell)reader.ReadInt32();

        BaseCost = reader.ReadByte();
        LevelCost = reader.ReadByte();
        Icon = reader.ReadByte();
        Level1 = reader.ReadByte();
        Level2 = reader.ReadByte();
        Level3 = reader.ReadByte();
        Level4 = reader.ReadByte();
        Level5 = reader.ReadByte();
        Level6 = reader.ReadByte();
        Level7 = reader.ReadByte();
        Level8 = reader.ReadByte();
        Need1 = reader.ReadUInt16();
        Need2 = reader.ReadUInt16();
        Need3 = reader.ReadUInt16();
        Need4 = reader.ReadUInt16();
        Need5 = reader.ReadUInt16();
        Need6 = reader.ReadUInt16();
        Need7 = reader.ReadUInt16();
        Need8 = reader.ReadUInt16();

        Level = reader.ReadByte();
        Key = reader.ReadByte();
        Experience = reader.ReadUInt16();

        Delay = reader.ReadInt64();

        Range = reader.ReadByte();
        CastTime = reader.ReadInt64();

        OriginIcon = reader.ReadString();
        OriginIndex = reader.ReadInt32();
        Show = reader.ReadString();
        TipStats = reader.ReadString();

        TargetType = reader.ReadByte();
        NeedTarget = reader.ReadBoolean();
        int effectCount = reader.ReadInt32();
        EffectIds = new int[effectCount];
        for (int i = 0; i < effectCount; i++) EffectIds[i] = reader.ReadInt32();

        MaxLevel = reader.ReadByte();
        CommonCd = reader.ReadByte();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Name);
        writer.Write((int)Spell);

        writer.Write(BaseCost);
        writer.Write(LevelCost);
        writer.Write(Icon);
        writer.Write(Level1);
        writer.Write(Level2);
        writer.Write(Level3);
        writer.Write(Level4);
        writer.Write(Level5);
        writer.Write(Level6);
        writer.Write(Level7);
        writer.Write(Level8);
        writer.Write(Need1);
        writer.Write(Need2);
        writer.Write(Need3);
        writer.Write(Need4);
        writer.Write(Need5);
        writer.Write(Need6);
        writer.Write(Need7);
        writer.Write(Need8);

        writer.Write(Level);
        writer.Write(Key);
        writer.Write(Experience);

        writer.Write(Delay);

        writer.Write(Range);
        writer.Write(CastTime);

        writer.Write(OriginIcon ?? string.Empty);
        writer.Write(OriginIndex);
        writer.Write(Show ?? string.Empty);
        writer.Write(TipStats ?? string.Empty);

        writer.Write(TargetType);
        writer.Write(NeedTarget);
        writer.Write(EffectIds.Length);
        for (int i = 0; i < EffectIds.Length; i++) writer.Write(EffectIds[i]);

        writer.Write(MaxLevel);
        writer.Write(CommonCd);
    }

    // 按 0 起的当前技能等级取升到下一级所需的玩家等级 / 熟练度，供技能面板通用显示。
    public byte GetLevelRequirement(int level)
    {
        switch (level)
        {
            case 0: return Level1;
            case 1: return Level2;
            case 2: return Level3;
            case 3: return Level4;
            case 4: return Level5;
            case 5: return Level6;
            case 6: return Level7;
            case 7: return Level8;
            default: return 0;
        }
    }

    public ushort GetNeedExperience(int level)
    {
        switch (level)
        {
            case 0: return Need1;
            case 1: return Need2;
            case 2: return Need3;
            case 3: return Need4;
            case 4: return Need5;
            case 5: return Need6;
            case 6: return Need7;
            case 7: return Need8;
            default: return 0;
        }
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


    public ClientRecipeInfo(BinaryReader reader)
    {
        Gold = reader.ReadUInt32();
        Chance = reader.ReadByte();

        Item = new UserItem(reader);

        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            Tools.Add(new UserItem(reader));
        }

        count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            Ingredients.Add(new UserItem(reader));
        }
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Gold);
        writer.Write(Chance);
        Item.Save(writer);

        writer.Write(Tools.Count);
        foreach (var tool in Tools)
        {
            tool.Save(writer);
        }

        writer.Write(Ingredients.Count);
        foreach (var ingredient in Ingredients)
        {
            ingredient.Save(writer);
        }
    }
}

public class ClientFriend
{
    public int Index;
    public string Name;
    public string Memo = "";
    public bool Blocked;

    public bool Online;

    public ClientFriend() { }

    public ClientFriend(BinaryReader reader)
    {
        Index = reader.ReadInt32();
        Name = reader.ReadString();
        Memo = reader.ReadString();
        Blocked = reader.ReadBoolean();

        Online = reader.ReadBoolean();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Index);
        writer.Write(Name);
        writer.Write(Memo);
        writer.Write(Blocked);

        writer.Write(Online);
    }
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

    public ClientMail(BinaryReader reader)
    {
        MailID = reader.ReadUInt64();
        SenderName = reader.ReadString();
        Message = reader.ReadString();
        Opened = reader.ReadBoolean();
        Locked = reader.ReadBoolean();
        CanReply = reader.ReadBoolean();
        Collected = reader.ReadBoolean();

        DateSent = DateTime.FromBinary(reader.ReadInt64());

        Gold = reader.ReadUInt32();
        int count = reader.ReadInt32();

        for (int i = 0; i < count; i++)
            Items.Add(new UserItem(reader));
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(MailID);
        writer.Write(SenderName);
        writer.Write(Message);
        writer.Write(Opened);
        writer.Write(Locked);
        writer.Write(CanReply);
        writer.Write(Collected);

        writer.Write(DateSent.ToBinary());

        writer.Write(Gold);
        writer.Write(Items.Count);

        for (int i = 0; i < Items.Count; i++)
            Items[i].Save(writer);
    }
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

    public ClientAuction(BinaryReader reader)
    {
        AuctionID = reader.ReadUInt64();
        Item = new UserItem(reader);
        Seller = reader.ReadString();
        Price = reader.ReadUInt32();
        ConsignmentDate = DateTime.FromBinary(reader.ReadInt64());
        ItemType = (MarketItemType)reader.ReadByte();
    }
    public void Save(BinaryWriter writer)
    {
        writer.Write(AuctionID);
        Item.Save(writer);
        writer.Write(Seller);
        writer.Write(Price);
        writer.Write(ConsignmentDate.ToBinary());
        writer.Write((byte)ItemType);
    }
}

public class ClientMovementInfo
{
    public int Destination;
    public string Title;
    public Point Location;
    public int Icon;

    public ClientMovementInfo() { }

    public ClientMovementInfo(BinaryReader reader)
    {
        Destination = reader.ReadInt32();
        Title = reader.ReadString();
        Location = new Point(reader.ReadInt32(), reader.ReadInt32());
        Icon = reader.ReadInt32();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Destination);
        writer.Write(Title);
        writer.Write(Location.X);
        writer.Write(Location.Y);
        writer.Write(Icon);
    }
}

public class ClientNPCInfo
{
    public uint ObjectID;
    public int Icon;
    // For NPC tooltips and linking
    public int Index;
    public string FileName = string.Empty;
    public string Name = string.Empty;
    public int MapIndex;
    public Point Location;
    public ushort Rate;
    public ushort Image;
    public bool ShowOnBigMap;
    public int BigMapIcon;
    public bool CanTeleportTo;

    public ClientNPCInfo() { }

    public ClientNPCInfo(BinaryReader reader)
    {
        Index = reader.ReadInt32();
        FileName = reader.ReadString();
        Name = reader.ReadString();
        MapIndex = reader.ReadInt32();
        Location = new Point(reader.ReadInt32(), reader.ReadInt32());
        Image = reader.ReadUInt16();
        Rate = reader.ReadUInt16();
        ShowOnBigMap = reader.ReadBoolean();
        BigMapIcon = reader.ReadInt32();
        ObjectID = reader.ReadUInt32();
        Icon = reader.ReadInt32();
        CanTeleportTo = reader.ReadBoolean();

        if (Icon == 0 && BigMapIcon != 0)
            Icon = BigMapIcon;
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Index);
        writer.Write(FileName ?? string.Empty);
        writer.Write(Name ?? string.Empty);
        writer.Write(MapIndex);
        writer.Write(Location.X);
        writer.Write(Location.Y);
        writer.Write(Image);
        writer.Write(Rate);
        writer.Write(ShowOnBigMap);
        writer.Write(BigMapIcon);
        writer.Write(ObjectID);
        writer.Write(Icon);
        writer.Write(CanTeleportTo);
    }
}

public class ClientMapInfo
{
    public int Width;
    public int Height;
    public int BigMap;
    public string Title;
    public List<ClientMovementInfo> Movements = new List<ClientMovementInfo>();
    public List<ClientNPCInfo> NPCs = new List<ClientNPCInfo>();

    public ClientMapInfo() { }

    public ClientMapInfo(BinaryReader reader)
    {
        Title = reader.ReadString();
        Width = reader.ReadInt32();
        Height = reader.ReadInt32();
        BigMap = reader.ReadInt32();
        var count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            Movements.Add(new ClientMovementInfo(reader));
        count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            NPCs.Add(new ClientNPCInfo(reader));
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Title);
        writer.Write(Width);
        writer.Write(Height);
        writer.Write(BigMap);
        writer.Write(Movements.Count);
        for (int i = 0; i < Movements.Count; i++)
            Movements[i].Save(writer);
        writer.Write(NPCs.Count);
        for (int i = 0; i < NPCs.Count; i++)
            NPCs[i].Save(writer);
    }
}

public class ClientQuestInfo
{
    public int Index;

    public uint StartNpcObjectID;

    public string Name, Group;
    public List<string> Description = new List<string>();
    public List<string> TaskDescription = new List<string>();
    public List<string> ReturnDescription = new List<string>();
    public List<string> CompletionDescription = new List<string>();
    public List<string> PlayerTaskTalk = new List<string>();
    public string StartNpcName = string.Empty;

    public int MinLevelNeeded, MaxLevelNeeded;
    public int QuestNeeded;
    public RequiredClass ClassNeeded;

    // 原始传奇（页游）任务类型：TaskType / taskgroupid，见 QuestType 枚举。
    public QuestType Type;

    public int TimeLimitInSeconds = 0;

    public uint RewardGold;
    public uint RewardExp;
    public uint RewardCredit;
    public List<QuestItemReward> RewardsFixedItem = new List<QuestItemReward>();
    public List<QuestItemReward> RewardsSelectItem = new List<QuestItemReward>();

    public uint FinishNpcObjectID;

    // 原始传奇任务按策划表 NPC 索引绑定；ObjectID 是单地图摆放实例，换图/多实例时会过期。
    public int StartNpcIndex;
    public int FinishNpcIndex;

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

    public ClientQuestInfo() { }

    public ClientQuestInfo(BinaryReader reader)
    {
        Index = reader.ReadInt32();
        StartNpcObjectID = reader.ReadUInt32();
        StartNpcIndex = reader.ReadInt32();
        FinishNpcIndex = reader.ReadInt32();
        Name = reader.ReadString();
        Group = reader.ReadString();

        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            Description.Add(reader.ReadString());

        count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            TaskDescription.Add(reader.ReadString());

        count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            ReturnDescription.Add(reader.ReadString());

        count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            CompletionDescription.Add(reader.ReadString());

        count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
            PlayerTaskTalk.Add(reader.ReadString());

        StartNpcName = reader.ReadString();

        MinLevelNeeded = reader.ReadInt32();
        MaxLevelNeeded = reader.ReadInt32();
        QuestNeeded = reader.ReadInt32();
        ClassNeeded = (RequiredClass)reader.ReadByte();
        Type = (QuestType)reader.ReadByte();
        TimeLimitInSeconds = reader.ReadInt32();
        RewardGold = reader.ReadUInt32();
        RewardExp = reader.ReadUInt32();
        RewardCredit = reader.ReadUInt32();


        count = reader.ReadInt32();

        for (int i = 0; i < count; i++)
            RewardsFixedItem.Add(new QuestItemReward(reader));

        count = reader.ReadInt32();

        for (int i = 0; i < count; i++)
            RewardsSelectItem.Add(new QuestItemReward(reader));

        FinishNpcObjectID = reader.ReadUInt32();
    }
    public void Save(BinaryWriter writer)
    {
        writer.Write(Index);
        writer.Write(StartNpcObjectID);
        writer.Write(StartNpcIndex);
        writer.Write(FinishNpcIndex);
        writer.Write(Name);
        writer.Write(Group);

        writer.Write(Description.Count);
        for (int i = 0; i < Description.Count; i++)
            writer.Write(Description[i]);

        writer.Write(TaskDescription.Count);
        for (int i = 0; i < TaskDescription.Count; i++)
            writer.Write(TaskDescription[i]);

        writer.Write(ReturnDescription.Count);
        for (int i = 0; i < ReturnDescription.Count; i++)
            writer.Write(ReturnDescription[i]);

        writer.Write(CompletionDescription.Count);
        for (int i = 0; i < CompletionDescription.Count; i++)
            writer.Write(CompletionDescription[i]);

        writer.Write(PlayerTaskTalk.Count);
        for (int i = 0; i < PlayerTaskTalk.Count; i++)
            writer.Write(PlayerTaskTalk[i]);

        writer.Write(StartNpcName);

        writer.Write(MinLevelNeeded);
        writer.Write(MaxLevelNeeded);
        writer.Write(QuestNeeded);
        writer.Write((byte)ClassNeeded);
        writer.Write((byte)Type);
        writer.Write(TimeLimitInSeconds);
        writer.Write(RewardGold);
        writer.Write(RewardExp);
        writer.Write(RewardCredit);

        writer.Write(RewardsFixedItem.Count);

        for (int i = 0; i < RewardsFixedItem.Count; i++)
            RewardsFixedItem[i].Save(writer);

        writer.Write(RewardsSelectItem.Count);

        for (int i = 0; i < RewardsSelectItem.Count; i++)
            RewardsSelectItem[i].Save(writer);

        writer.Write(FinishNpcObjectID);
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

public class ClientQuestProgress
{
    public int Id;

    public ClientQuestInfo QuestInfoTable;

    public List<string> TaskList = new List<string>();

    public bool Taken;
    public bool Completed;
    public bool New;

    // 任务追踪栏“点击传送”用：每个任务行对应的目标（怪物/NPC）+ 地图坐标。
    public List<QuestTaskTarget> Targets = new List<QuestTaskTarget>();

    /// <summary>已完成子任务数（击杀/收集/标记），客户端据此检测“逐任务完成”以播放特效。</summary>
    public int TaskCompletedCount;

    public QuestIcon Icon
    {
        get
        {
            return QuestInfoTable.GetQuestIcon(Taken, Completed);
        }
    }

    public ClientQuestProgress() { }

    public ClientQuestProgress(BinaryReader reader)
    {
        Id = reader.ReadInt32();

        int count = reader.ReadInt32();

        for (int i = 0; i < count; i++)
            TaskList.Add(reader.ReadString());

        Taken = reader.ReadBoolean();
        Completed = reader.ReadBoolean();
        New = reader.ReadBoolean();

        int targetCount = reader.ReadInt32();
        for (int i = 0; i < targetCount; i++)
            Targets.Add(new QuestTaskTarget(reader));

        TaskCompletedCount = reader.ReadInt32();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Id);

        writer.Write(TaskList.Count);

        for (int i = 0; i < TaskList.Count; i++)
            writer.Write(TaskList[i]);

        writer.Write(Taken);
        writer.Write(Completed);
        writer.Write(New);

        writer.Write(Targets.Count);
        for (int i = 0; i < Targets.Count; i++)
            Targets[i].Save(writer);

        writer.Write(TaskCompletedCount);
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
    public QuestTaskTarget(BinaryReader reader) { Read(reader); }

    public void Read(BinaryReader reader)
    {
        Type = (QuestTargetType)reader.ReadByte();
        Name = reader.ReadString();
        MapIndex = reader.ReadUInt32();
        X = reader.ReadInt32();
        Y = reader.ReadInt32();
        MonsterIndex = reader.ReadUInt32();
    }
    public void Save(BinaryWriter writer)
    {
        writer.Write((byte)Type);
        writer.Write(Name);
        writer.Write(MapIndex);
        writer.Write(X);
        writer.Write(Y);
        writer.Write(MonsterIndex);
    }
}

    public class ClientBuff
{
    public BuffType Type;
    public string Caster;
    public bool Visible;
    public uint ObjectID;
    public long ExpireTime;
    public bool Infinite;
    public Stats Stats;
    public bool Paused;

    public int[] Values;

    public ClientBuff()
    {
        Stats = new Stats();
    }

    public ClientBuff(BinaryReader reader)
    {
        Caster = null;

        Type = (BuffType)reader.ReadInt32();
        Visible = reader.ReadBoolean();
        ObjectID = reader.ReadUInt32();
        ExpireTime = reader.ReadInt64();
        Infinite = reader.ReadBoolean();
        Paused = reader.ReadBoolean();

        Stats = new Stats(reader);

        int count = reader.ReadInt32();

        Values = new int[count];

        for (int i = 0; i < count; i++)
        {
            Values[i] = reader.ReadInt32();
        }
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write((int)Type);
        writer.Write(Visible);
        writer.Write(ObjectID);
        writer.Write(ExpireTime);
        writer.Write(Infinite);
        writer.Write(Paused);

        Stats.Save(writer);

        writer.Write(Values.Length);
        for (int i = 0; i < Values.Length; i++)
        {
            writer.Write(Values[i]);
        }
    }
}

public class ClientHeroInformation
{
    public int Index;
    public string Name;
    public ushort Level;
    public MirClass Class;
    public MirGender Gender;

    public ClientHeroInformation() { }

    public ClientHeroInformation(BinaryReader reader)
    {
        Index = reader.ReadInt32();
        Name = reader.ReadString();
        Level = reader.ReadUInt16();
        Class = (MirClass)reader.ReadByte();
        Gender = (MirGender)reader.ReadByte();
    }

    public void Save(BinaryWriter writer)
    {
        writer.Write(Index);
        writer.Write(Name);
        writer.Write(Level);
        writer.Write((byte)Class);
        writer.Write((byte)Gender);
    }

    public override string ToString()
    {
        string text = Name;
        text += Environment.NewLine + $"Level {Level} {Enum.GetName(typeof(MirGender), Gender).ToLower()} {Enum.GetName(typeof(MirClass), Class).ToLower()}";
        return text;
    }
}