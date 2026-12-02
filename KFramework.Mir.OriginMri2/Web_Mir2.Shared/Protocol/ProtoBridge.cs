// auto-generated proto bridge; do not edit by hand.
using System.Linq;
using Web_Mir2.Shared;
public static class ProtoBridge
{
#if MIR2_CLIENT
    public static uint ColorToUInt(Color c) { return unchecked((uint)c.PackedValue); }
    public static Color ColorFromUInt(uint v) { return Color.FromArgb(v); }
#else
    public static uint ColorToUInt(Color c) { return unchecked((uint)c.ToArgb()); }
    public static Color ColorFromUInt(uint v) { return Color.FromArgb(unchecked((int)v)); }
#endif
    public static Web_Mir2.Shared.Protocol.PStats ToProtoStats(Stats src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PStats();
        foreach (var kv in src.Values) m.Values.Add((int)kv.Key, kv.Value);
        return m;
    }
    public static Stats FromProtoStats(Web_Mir2.Shared.Protocol.PStats m)
    {
        if (m == null) return null;
        var d = new Stats();
        foreach (var kv in m.Values) d[(Web_Mir2.Shared.Stat)kv.Key] = kv.Value;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PAwake ToProtoAwake(Awake src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PAwake();
        m.Type = ((int)src.Type);
        return m;
    }
    public static Awake FromProtoAwake(Web_Mir2.Shared.Protocol.PAwake m)
    {
        if (m == null) return null;
        var d = new Awake();
        d.Type = ((AwakeType)m.Type);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PBaseStat ToProtoBaseStat(BaseStat src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PBaseStat();
        m.FormulaType = ((int)src.FormulaType);
        m.Type = ((int)src.Type);
        m.Base = src.Base;
        m.Gain = src.Gain;
        m.GainRate = src.GainRate;
        m.Max = src.Max;
        return m;
    }
    public static BaseStat FromProtoBaseStat(Web_Mir2.Shared.Protocol.PBaseStat m)
    {
        if (m == null) return null;
        var d = (BaseStat)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(BaseStat));
        d.FormulaType = ((StatFormula)m.FormulaType);
        d.Type = ((Stat)m.Type);
        d.Base = m.Base;
        d.Gain = m.Gain;
        d.GainRate = m.GainRate;
        d.Max = m.Max;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PBaseStats ToProtoBaseStats(BaseStats src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PBaseStats();
        m.Job = ((int)src.Job);
        m.Stats.AddRange(src.Stats.Select(x => ProtoBridge.ToProtoBaseStat(x)).ToList());
        m.Caps = ProtoBridge.ToProtoStats(src.Caps);
        return m;
    }
    public static BaseStats FromProtoBaseStats(Web_Mir2.Shared.Protocol.PBaseStats m)
    {
        if (m == null) return null;
        var d = (BaseStats)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(BaseStats));
        d.Job = ((MirClass)m.Job);
        d.Stats = m.Stats.Select(x => ProtoBridge.FromProtoBaseStat(x)).ToList();
        d.Caps = ProtoBridge.FromProtoStats(m.Caps);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PChatItem ToProtoChatItem(ChatItem src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PChatItem();
        m.UniqueID = src.UniqueID;
        m.Title = src.Title;
        m.Grid = ((int)src.Grid);
        return m;
    }
    public static ChatItem FromProtoChatItem(Web_Mir2.Shared.Protocol.PChatItem m)
    {
        if (m == null) return null;
        var d = new ChatItem();
        d.UniqueID = m.UniqueID;
        d.Title = m.Title;
        d.Grid = ((MirGridType)m.Grid);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PClientAuction ToProtoClientAuction(ClientAuction src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientAuction();
        m.AuctionID = src.AuctionID;
        m.Item = ProtoBridge.ToProtoUserItem(src.Item);
        m.Seller = src.Seller;
        m.Price = src.Price;
        m.ConsignmentDate = src.ConsignmentDate.ToBinary();
        m.ItemType = ((int)src.ItemType);
        return m;
    }
    public static ClientAuction FromProtoClientAuction(Web_Mir2.Shared.Protocol.PClientAuction m)
    {
        if (m == null) return null;
        var d = new ClientAuction();
        d.AuctionID = m.AuctionID;
        d.Item = ProtoBridge.FromProtoUserItem(m.Item);
        d.Seller = m.Seller;
        d.Price = m.Price;
        d.ConsignmentDate = DateTime.FromBinary(m.ConsignmentDate);
        d.ItemType = ((MarketItemType)m.ItemType);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PClientBuff ToProtoClientBuff(ClientBuff src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientBuff();
        m.Type = ((int)src.Type);
        m.Caster = src.Caster;
        m.Visible = src.Visible;
        m.ObjectID = src.ObjectID;
        m.ExpireTime = src.ExpireTime;
        m.Infinite = src.Infinite;
        m.Stats = ProtoBridge.ToProtoStats(src.Stats);
        m.Paused = src.Paused;
        m.Values.AddRange(src.Values.Select(x => x).ToList());
        return m;
    }
    public static ClientBuff FromProtoClientBuff(Web_Mir2.Shared.Protocol.PClientBuff m)
    {
        if (m == null) return null;
        var d = new ClientBuff();
        d.Type = ((BuffType)m.Type);
        d.Caster = m.Caster;
        d.Visible = m.Visible;
        d.ObjectID = m.ObjectID;
        d.ExpireTime = m.ExpireTime;
        d.Infinite = m.Infinite;
        d.Stats = ProtoBridge.FromProtoStats(m.Stats);
        d.Paused = m.Paused;
        d.Values = m.Values.Select(x => x).ToArray();
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PClientFriend ToProtoClientFriend(ClientFriend src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientFriend();
        m.Index = src.Index;
        m.Name = src.Name;
        m.Memo = src.Memo;
        m.Blocked = src.Blocked;
        m.Online = src.Online;
        return m;
    }
    public static ClientFriend FromProtoClientFriend(Web_Mir2.Shared.Protocol.PClientFriend m)
    {
        if (m == null) return null;
        var d = new ClientFriend();
        d.Index = m.Index;
        d.Name = m.Name;
        d.Memo = m.Memo;
        d.Blocked = m.Blocked;
        d.Online = m.Online;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PClientGTMap ToProtoClientGTMap(ClientGTMap src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientGTMap();
        m.Index = src.index;
        m.Name = src.Name;
        m.Owner = src.Owner;
        m.Leader = src.Leader;
        m.Leader2 = src.Leader2;
        m.Price = src.price;
        m.Days = src.days;
        m.Begin = src.begin;
        return m;
    }
    public static ClientGTMap FromProtoClientGTMap(Web_Mir2.Shared.Protocol.PClientGTMap m)
    {
        if (m == null) return null;
        var d = new ClientGTMap();
        d.index = m.Index;
        d.Name = m.Name;
        d.Owner = m.Owner;
        d.Leader = m.Leader;
        d.Leader2 = m.Leader2;
        d.price = m.Price;
        d.days = m.Days;
        d.begin = m.Begin;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PClientIntelligentCreature ToProtoClientIntelligentCreature(ClientIntelligentCreature src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientIntelligentCreature();
        m.PetType = ((int)src.PetType);
        m.Icon = src.Icon;
        m.CustomName = src.CustomName;
        m.Fullness = src.Fullness;
        m.SlotIndex = src.SlotIndex;
        m.Expire = src.Expire.ToBinary();
        m.BlackstoneTime = src.BlackstoneTime;
        m.MaintainFoodTime = src.MaintainFoodTime;
        m.PetMode = ((int)src.petMode);
        m.CreatureRules = ProtoBridge.ToProtoIntelligentCreatureRules(src.CreatureRules);
        m.Filter = ProtoBridge.ToProtoIntelligentCreatureItemFilter(src.Filter);
        return m;
    }
    public static ClientIntelligentCreature FromProtoClientIntelligentCreature(Web_Mir2.Shared.Protocol.PClientIntelligentCreature m)
    {
        if (m == null) return null;
        var d = new ClientIntelligentCreature();
        d.PetType = ((IntelligentCreatureType)m.PetType);
        d.Icon = m.Icon;
        d.CustomName = m.CustomName;
        d.Fullness = m.Fullness;
        d.SlotIndex = m.SlotIndex;
        d.Expire = DateTime.FromBinary(m.Expire);
        d.BlackstoneTime = m.BlackstoneTime;
        d.MaintainFoodTime = m.MaintainFoodTime;
        d.petMode = ((IntelligentCreaturePickupMode)m.PetMode);
        d.CreatureRules = ProtoBridge.FromProtoIntelligentCreatureRules(m.CreatureRules);
        d.Filter = ProtoBridge.FromProtoIntelligentCreatureItemFilter(m.Filter);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PClientMagic ToProtoClientMagic(ClientMagic src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientMagic();
        m.Spell = ((int)src.Spell);
        m.Level = ((int)src.Level);
        m.MaxLevel = ((int)src.MaxLevel);
        m.Key = ((int)src.Key);
        m.Experience = ((int)src.Experience);
        m.CastTime = src.CastTime;
        m.Delay = src.Delay;
        m.TipStats = src.TipStats;
        return m;
    }
    public static ClientMagic FromProtoClientMagic(Web_Mir2.Shared.Protocol.PClientMagic m)
    {
        if (m == null) return null;
        var d = new ClientMagic();
        d.Spell = ((Spell)m.Spell);
        d.Level = ((byte)m.Level);
        d.MaxLevel = ((byte)m.MaxLevel);
        d.Key = ((byte)m.Key);
        d.Experience = ((ushort)m.Experience);
        d.CastTime = m.CastTime;
        d.Delay = m.Delay;
        d.TipStats = m.TipStats;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PClientMail ToProtoClientMail(ClientMail src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientMail();
        m.MailID = src.MailID;
        m.SenderName = src.SenderName;
        m.Message = src.Message;
        m.Opened = src.Opened;
        m.Locked = src.Locked;
        m.CanReply = src.CanReply;
        m.Collected = src.Collected;
        m.DateSent = src.DateSent.ToBinary();
        m.Gold = src.Gold;
        m.Items.AddRange(src.Items.Select(x => ProtoBridge.ToProtoUserItem(x)).ToList());
        return m;
    }
    public static ClientMail FromProtoClientMail(Web_Mir2.Shared.Protocol.PClientMail m)
    {
        if (m == null) return null;
        var d = new ClientMail();
        d.MailID = m.MailID;
        d.SenderName = m.SenderName;
        d.Message = m.Message;
        d.Opened = m.Opened;
        d.Locked = m.Locked;
        d.CanReply = m.CanReply;
        d.Collected = m.Collected;
        d.DateSent = DateTime.FromBinary(m.DateSent);
        d.Gold = m.Gold;
        d.Items = m.Items.Select(x => ProtoBridge.FromProtoUserItem(x)).ToList();
        return d;
    }

#if MIR2_CLIENT
    public static Web_Mir2.Shared.Protocol.PClientMapInfo ToProtoClientMapInfo(ClientMapInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientMapInfo();
        m.Width = src.Width;
        m.Height = src.Height;
        m.BigMap = src.BigMap;
        m.Title = src.Title;
        m.Movements.AddRange(src.Movements.Select(x => ProtoBridge.ToProtoClientMovementInfo(x)).ToList());
        m.NPCs.AddRange(src.NPCs.Select(x => ProtoBridge.ToProtoClientNPCInfoRunItem(x)).ToList());
        return m;
    }
    public static ClientMapInfo FromProtoClientMapInfo(Web_Mir2.Shared.Protocol.PClientMapInfo m)
    {
        if (m == null) return null;
        var d = new ClientMapInfo();
        d.Width = m.Width;
        d.Height = m.Height;
        d.BigMap = m.BigMap;
        d.Title = m.Title;
        d.Movements = m.Movements.Select(x => ProtoBridge.FromProtoClientMovementInfo(x)).ToList();
        d.NPCs = m.NPCs.Select(x => ProtoBridge.FromProtoClientNPCInfoRunItem(x)).ToList();
        return d;
    }
#else
    public static Web_Mir2.Shared.Protocol.PClientMapInfo ToProtoClientMapInfo(ClientMapInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientMapInfo();
        m.Width = src.Width;
        m.Height = src.Height;
        m.BigMap = src.BigMap;
        m.Title = src.Title;
        m.Movements.AddRange(src.Movements.Select(x => ProtoBridge.ToProtoClientMovementInfo(x)).ToList());
        m.NPCs.AddRange(src.NPCs.Select(x => ProtoBridge.ToProtoClientNPCInfo(x)).ToList());
        return m;
    }
    public static ClientMapInfo FromProtoClientMapInfo(Web_Mir2.Shared.Protocol.PClientMapInfo m)
    {
        if (m == null) return null;
        var d = new ClientMapInfo();
        d.Width = m.Width;
        d.Height = m.Height;
        d.BigMap = m.BigMap;
        d.Title = m.Title;
        d.Movements = m.Movements.Select(x => ProtoBridge.FromProtoClientMovementInfo(x)).ToList();
        d.NPCs = m.NPCs.Select(x => ProtoBridge.FromProtoClientNPCInfo(x)).ToList();
        return d;
    }
#endif

    public static Web_Mir2.Shared.Protocol.PClientMovementInfo ToProtoClientMovementInfo(ClientMovementInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientMovementInfo();
        m.Destination = src.Destination;
        m.Title = src.Title;
        m.Location = new Web_Mir2.Shared.Protocol.Point { X = src.Location.X, Y = src.Location.Y };
        m.Icon = src.Icon;
        return m;
    }
    public static ClientMovementInfo FromProtoClientMovementInfo(Web_Mir2.Shared.Protocol.PClientMovementInfo m)
    {
        if (m == null) return null;
        var d = new ClientMovementInfo();
        d.Destination = m.Destination;
        d.Title = m.Title;
        d.Location = new Point(m.Location.X, m.Location.Y);
        d.Icon = m.Icon;
        return d;
    }

#if MIR2_SERVER
    public static Web_Mir2.Shared.Protocol.PClientNPCInfo ToProtoClientNPCInfo(ClientNPCInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientNPCInfo();
        m.ObjectID = src.ObjectID;
        m.Icon = src.Icon;
        m.Index = src.Index;
        m.FileName = src.FileName;
        m.Name = src.Name;
        m.MapIndex = src.MapIndex;
        m.Location = new Web_Mir2.Shared.Protocol.Point { X = src.Location.X, Y = src.Location.Y };
        m.Rate = ((int)src.Rate);
        m.Image = ((int)src.Image);
        m.ShowOnBigMap = src.ShowOnBigMap;
        m.BigMapIcon = src.BigMapIcon;
        m.CanTeleportTo = src.CanTeleportTo;
        return m;
    }
    public static ClientNPCInfo FromProtoClientNPCInfo(Web_Mir2.Shared.Protocol.PClientNPCInfo m)
    {
        if (m == null) return null;
        var d = new ClientNPCInfo();
        d.ObjectID = m.ObjectID;
        d.Icon = m.Icon;
        d.Index = m.Index;
        d.FileName = m.FileName;
        d.Name = m.Name;
        d.MapIndex = m.MapIndex;
        d.Location = new Point(m.Location.X, m.Location.Y);
        d.Rate = ((ushort)m.Rate);
        d.Image = ((ushort)m.Image);
        d.ShowOnBigMap = m.ShowOnBigMap;
        d.BigMapIcon = m.BigMapIcon;
        d.CanTeleportTo = m.CanTeleportTo;
        return d;
    }
#endif

#if MIR2_CLIENT
    public static Web_Mir2.Shared.Protocol.PClientNPCInfo ToProtoClientNPCInfoRunItem(ClientNPCInfoRunItem src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientNPCInfo();
        return m;
    }
    public static ClientNPCInfoRunItem FromProtoClientNPCInfoRunItem(Web_Mir2.Shared.Protocol.PClientNPCInfo m)
    {
        return null; // client builds RunItem from local table via GameScene.GetXxxInfo
    }
#endif

#if MIR2_SERVER
    public static Web_Mir2.Shared.Protocol.PClientQuestInfo ToProtoClientQuestInfo(ClientQuestInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientQuestInfo();
        m.Index = src.Index;
        m.StartNpcObjectID = src.StartNpcObjectID;
        m.Name = src.Name;
        m.Group = src.Group;
        m.Description.AddRange(src.Description.Select(x => x).ToList());
        m.TaskDescription.AddRange(src.TaskDescription.Select(x => x).ToList());
        m.ReturnDescription.AddRange(src.ReturnDescription.Select(x => x).ToList());
        m.CompletionDescription.AddRange(src.CompletionDescription.Select(x => x).ToList());
        m.PlayerTaskTalk.AddRange(src.PlayerTaskTalk.Select(x => x).ToList());
        m.StartNpcName = src.StartNpcName;
        m.MinLevelNeeded = src.MinLevelNeeded;
        m.MaxLevelNeeded = src.MaxLevelNeeded;
        m.QuestNeeded = src.QuestNeeded;
        m.ClassNeeded = ((int)src.ClassNeeded);
        m.Type = ((int)src.Type);
        m.TimeLimitInSeconds = src.TimeLimitInSeconds;
        m.RewardGold = src.RewardGold;
        m.RewardExp = src.RewardExp;
        m.RewardCredit = src.RewardCredit;
        m.RewardsFixedItem.AddRange(src.RewardsFixedItem.Select(x => ProtoBridge.ToProtoQuestItemReward(x)).ToList());
        m.RewardsSelectItem.AddRange(src.RewardsSelectItem.Select(x => ProtoBridge.ToProtoQuestItemReward(x)).ToList());
        m.FinishNpcObjectID = src.FinishNpcObjectID;
        m.StartNpcIndex = src.StartNpcIndex;
        m.FinishNpcIndex = src.FinishNpcIndex;
        return m;
    }
    public static ClientQuestInfo FromProtoClientQuestInfo(Web_Mir2.Shared.Protocol.PClientQuestInfo m)
    {
        if (m == null) return null;
        var d = new ClientQuestInfo();
        d.Index = m.Index;
        d.StartNpcObjectID = m.StartNpcObjectID;
        d.Name = m.Name;
        d.Group = m.Group;
        d.Description = m.Description.Select(x => x).ToList();
        d.TaskDescription = m.TaskDescription.Select(x => x).ToList();
        d.ReturnDescription = m.ReturnDescription.Select(x => x).ToList();
        d.CompletionDescription = m.CompletionDescription.Select(x => x).ToList();
        d.PlayerTaskTalk = m.PlayerTaskTalk.Select(x => x).ToList();
        d.StartNpcName = m.StartNpcName;
        d.MinLevelNeeded = m.MinLevelNeeded;
        d.MaxLevelNeeded = m.MaxLevelNeeded;
        d.QuestNeeded = m.QuestNeeded;
        d.ClassNeeded = ((RequiredClass)m.ClassNeeded);
        d.Type = ((QuestType)m.Type);
        d.TimeLimitInSeconds = m.TimeLimitInSeconds;
        d.RewardGold = m.RewardGold;
        d.RewardExp = m.RewardExp;
        d.RewardCredit = m.RewardCredit;
        d.RewardsFixedItem = m.RewardsFixedItem.Select(x => ProtoBridge.FromProtoQuestItemReward(x)).ToList();
        d.RewardsSelectItem = m.RewardsSelectItem.Select(x => ProtoBridge.FromProtoQuestItemReward(x)).ToList();
        d.FinishNpcObjectID = m.FinishNpcObjectID;
        d.StartNpcIndex = m.StartNpcIndex;
        d.FinishNpcIndex = m.FinishNpcIndex;
        return d;
    }
#endif

#if MIR2_CLIENT
    public static Web_Mir2.Shared.Protocol.PClientQuestInfo ToProtoClientQuestInfoRunItem(ClientQuestInfoRunItem src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientQuestInfo();
        return m;
    }
    public static ClientQuestInfoRunItem FromProtoClientQuestInfoRunItem(Web_Mir2.Shared.Protocol.PClientQuestInfo m)
    {
        return null; // client builds RunItem from local table via GameScene.GetXxxInfo
    }
#endif

#if MIR2_CLIENT
    public static Web_Mir2.Shared.Protocol.PClientQuestProgress ToProtoClientQuestProgress(ClientQuestProgress src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientQuestProgress();
        m.Id = src.Id;
        m.QuestInfoTable = ProtoBridge.ToProtoClientQuestInfoRunItem(src.QuestInfo);
        m.TaskList.AddRange(src.TaskList.Select(x => x).ToList());
        m.Taken = src.Taken;
        m.Completed = src.Completed;
        m.New = src.New;
        m.Targets.AddRange(src.Targets.Select(x => ProtoBridge.ToProtoQuestTaskTarget(x)).ToList());
        m.TaskCompletedCount = src.TaskCompletedCount;
        return m;
    }
    public static ClientQuestProgress FromProtoClientQuestProgress(Web_Mir2.Shared.Protocol.PClientQuestProgress m)
    {
        if (m == null) return null;
        var d = new ClientQuestProgress();
        d.Id = m.Id;
        d.QuestInfo = ProtoBridge.FromProtoClientQuestInfoRunItem(m.QuestInfoTable);
        d.TaskList = m.TaskList.Select(x => x).ToList();
        d.Taken = m.Taken;
        d.Completed = m.Completed;
        d.New = m.New;
        d.Targets = m.Targets.Select(x => ProtoBridge.FromProtoQuestTaskTarget(x)).ToList();
        d.TaskCompletedCount = m.TaskCompletedCount;
        return d;
    }
#else
    public static Web_Mir2.Shared.Protocol.PClientQuestProgress ToProtoClientQuestProgress(ClientQuestProgress src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientQuestProgress();
        m.Id = src.Id;
        m.QuestInfoTable = ProtoBridge.ToProtoClientQuestInfo(src.QuestInfoTable);
        m.TaskList.AddRange(src.TaskList.Select(x => x).ToList());
        m.Taken = src.Taken;
        m.Completed = src.Completed;
        m.New = src.New;
        m.Targets.AddRange(src.Targets.Select(x => ProtoBridge.ToProtoQuestTaskTarget(x)).ToList());
        m.TaskCompletedCount = src.TaskCompletedCount;
        return m;
    }
    public static ClientQuestProgress FromProtoClientQuestProgress(Web_Mir2.Shared.Protocol.PClientQuestProgress m)
    {
        if (m == null) return null;
        var d = new ClientQuestProgress();
        d.Id = m.Id;
        d.QuestInfoTable = ProtoBridge.FromProtoClientQuestInfo(m.QuestInfoTable);
        d.TaskList = m.TaskList.Select(x => x).ToList();
        d.Taken = m.Taken;
        d.Completed = m.Completed;
        d.New = m.New;
        d.Targets = m.Targets.Select(x => ProtoBridge.FromProtoQuestTaskTarget(x)).ToList();
        d.TaskCompletedCount = m.TaskCompletedCount;
        return d;
    }
#endif

    public static Web_Mir2.Shared.Protocol.PClientRecipeInfo ToProtoClientRecipeInfo(ClientRecipeInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PClientRecipeInfo();
        m.Gold = src.Gold;
        m.Chance = ((int)src.Chance);
        m.Item = ProtoBridge.ToProtoUserItem(src.Item);
        m.Tools.AddRange(src.Tools.Select(x => ProtoBridge.ToProtoUserItem(x)).ToList());
        m.Ingredients.AddRange(src.Ingredients.Select(x => ProtoBridge.ToProtoUserItem(x)).ToList());
        return m;
    }
    public static ClientRecipeInfo FromProtoClientRecipeInfo(Web_Mir2.Shared.Protocol.PClientRecipeInfo m)
    {
        if (m == null) return null;
        var d = new ClientRecipeInfo();
        d.Gold = m.Gold;
        d.Chance = ((byte)m.Chance);
        d.Item = ProtoBridge.FromProtoUserItem(m.Item);
        d.Tools = m.Tools.Select(x => ProtoBridge.FromProtoUserItem(x)).ToList();
        d.Ingredients = m.Ingredients.Select(x => ProtoBridge.FromProtoUserItem(x)).ToList();
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PExpireInfo ToProtoExpireInfo(ExpireInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PExpireInfo();
        m.ExpiryDate = src.ExpiryDate.ToBinary();
        return m;
    }
    public static ExpireInfo FromProtoExpireInfo(Web_Mir2.Shared.Protocol.PExpireInfo m)
    {
        if (m == null) return null;
        var d = new ExpireInfo();
        d.ExpiryDate = DateTime.FromBinary(m.ExpiryDate);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PGuildBuff ToProtoGuildBuff(GuildBuff src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PGuildBuff();
        m.Id = src.Id;
        m.Info = ProtoBridge.ToProtoGuildBuffInfo(src.Info);
        m.Active = src.Active;
        m.ActiveTimeRemaining = src.ActiveTimeRemaining;
        return m;
    }
    public static GuildBuff FromProtoGuildBuff(Web_Mir2.Shared.Protocol.PGuildBuff m)
    {
        if (m == null) return null;
        var d = new GuildBuff();
        d.Id = m.Id;
        d.Info = ProtoBridge.FromProtoGuildBuffInfo(m.Info);
        d.Active = m.Active;
        d.ActiveTimeRemaining = m.ActiveTimeRemaining;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PGuildBuffInfo ToProtoGuildBuffInfo(GuildBuffInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PGuildBuffInfo();
        m.Id = src.Id;
        m.Icon = src.Icon;
        m.Name = src.Name;
        m.LevelRequirement = ((int)src.LevelRequirement);
        m.PointsRequirement = ((int)src.PointsRequirement);
        m.TimeLimit = src.TimeLimit;
        m.ActivationCost = src.ActivationCost;
        m.Stats = ProtoBridge.ToProtoStats(src.Stats);
        return m;
    }
    public static GuildBuffInfo FromProtoGuildBuffInfo(Web_Mir2.Shared.Protocol.PGuildBuffInfo m)
    {
        if (m == null) return null;
        var d = new GuildBuffInfo();
        d.Id = m.Id;
        d.Icon = m.Icon;
        d.Name = m.Name;
        d.LevelRequirement = ((byte)m.LevelRequirement);
        d.PointsRequirement = ((byte)m.PointsRequirement);
        d.TimeLimit = m.TimeLimit;
        d.ActivationCost = m.ActivationCost;
        d.Stats = ProtoBridge.FromProtoStats(m.Stats);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PGuildMember ToProtoGuildMember(GuildMember src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PGuildMember();
        m.Name = src.Name;
        m.Id = src.Id;
        m.LastLogin = src.LastLogin.ToBinary();
        m.Hasvoted = src.hasvoted;
        m.Online = src.Online;
        return m;
    }
    public static GuildMember FromProtoGuildMember(Web_Mir2.Shared.Protocol.PGuildMember m)
    {
        if (m == null) return null;
        var d = new GuildMember();
        d.Name = m.Name;
        d.Id = m.Id;
        d.LastLogin = DateTime.FromBinary(m.LastLogin);
        d.hasvoted = m.Hasvoted;
        d.Online = m.Online;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PGuildRank ToProtoGuildRank(GuildRank src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PGuildRank();
        m.Members.AddRange(src.Members.Select(x => ProtoBridge.ToProtoGuildMember(x)).ToList());
        m.Name = src.Name;
        m.Index = src.Index;
        m.Options = ((int)src.Options);
        return m;
    }
    public static GuildRank FromProtoGuildRank(Web_Mir2.Shared.Protocol.PGuildRank m)
    {
        if (m == null) return null;
        var d = new GuildRank();
        d.Members = m.Members.Select(x => ProtoBridge.FromProtoGuildMember(x)).ToList();
        d.Name = m.Name;
        d.Index = m.Index;
        d.Options = ((GuildRankOptions)m.Options);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PGuildStorageItem ToProtoGuildStorageItem(GuildStorageItem src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PGuildStorageItem();
        m.Item = ProtoBridge.ToProtoUserItem(src.Item);
        m.UserId = src.UserId;
        return m;
    }
    public static GuildStorageItem FromProtoGuildStorageItem(Web_Mir2.Shared.Protocol.PGuildStorageItem m)
    {
        if (m == null) return null;
        var d = new GuildStorageItem();
        d.Item = ProtoBridge.FromProtoUserItem(m.Item);
        d.UserId = m.UserId;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PIntelligentCreatureItemFilter ToProtoIntelligentCreatureItemFilter(IntelligentCreatureItemFilter src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PIntelligentCreatureItemFilter();
        m.PetPickupAll = src.PetPickupAll;
        m.PetPickupGold = src.PetPickupGold;
        m.PetPickupWeapons = src.PetPickupWeapons;
        m.PetPickupArmours = src.PetPickupArmours;
        m.PetPickupHelmets = src.PetPickupHelmets;
        m.PetPickupBoots = src.PetPickupBoots;
        m.PetPickupBelts = src.PetPickupBelts;
        m.PetPickupAccessories = src.PetPickupAccessories;
        m.PetPickupOthers = src.PetPickupOthers;
        m.PickupGrade = ((int)src.PickupGrade);
        return m;
    }
    public static IntelligentCreatureItemFilter FromProtoIntelligentCreatureItemFilter(Web_Mir2.Shared.Protocol.PIntelligentCreatureItemFilter m)
    {
        if (m == null) return null;
        var d = new IntelligentCreatureItemFilter();
        d.PetPickupAll = m.PetPickupAll;
        d.PetPickupGold = m.PetPickupGold;
        d.PetPickupWeapons = m.PetPickupWeapons;
        d.PetPickupArmours = m.PetPickupArmours;
        d.PetPickupHelmets = m.PetPickupHelmets;
        d.PetPickupBoots = m.PetPickupBoots;
        d.PetPickupBelts = m.PetPickupBelts;
        d.PetPickupAccessories = m.PetPickupAccessories;
        d.PetPickupOthers = m.PetPickupOthers;
        d.PickupGrade = ((ItemGrade)m.PickupGrade);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PIntelligentCreatureRules ToProtoIntelligentCreatureRules(IntelligentCreatureRules src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PIntelligentCreatureRules();
        m.MinimalFullness = src.MinimalFullness;
        m.MousePickupEnabled = src.MousePickupEnabled;
        m.MousePickupRange = src.MousePickupRange;
        m.AutoPickupEnabled = src.AutoPickupEnabled;
        m.AutoPickupRange = src.AutoPickupRange;
        m.SemiAutoPickupEnabled = src.SemiAutoPickupEnabled;
        m.SemiAutoPickupRange = src.SemiAutoPickupRange;
        m.CanProduceBlackStone = src.CanProduceBlackStone;
        return m;
    }
    public static IntelligentCreatureRules FromProtoIntelligentCreatureRules(Web_Mir2.Shared.Protocol.PIntelligentCreatureRules m)
    {
        if (m == null) return null;
        var d = new IntelligentCreatureRules();
        d.MinimalFullness = m.MinimalFullness;
        d.MousePickupEnabled = m.MousePickupEnabled;
        d.MousePickupRange = m.MousePickupRange;
        d.AutoPickupEnabled = m.AutoPickupEnabled;
        d.AutoPickupRange = m.AutoPickupRange;
        d.SemiAutoPickupEnabled = m.SemiAutoPickupEnabled;
        d.SemiAutoPickupRange = m.SemiAutoPickupRange;
        d.CanProduceBlackStone = m.CanProduceBlackStone;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PItemRentalInformation ToProtoItemRentalInformation(ItemRentalInformation src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PItemRentalInformation();
        m.ItemId = src.ItemId;
        m.ItemName = src.ItemName;
        m.RentingPlayerName = src.RentingPlayerName;
        m.ItemReturnDate = src.ItemReturnDate.ToBinary();
        return m;
    }
    public static ItemRentalInformation FromProtoItemRentalInformation(Web_Mir2.Shared.Protocol.PItemRentalInformation m)
    {
        if (m == null) return null;
        var d = new ItemRentalInformation();
        d.ItemId = m.ItemId;
        d.ItemName = m.ItemName;
        d.RentingPlayerName = m.RentingPlayerName;
        d.ItemReturnDate = DateTime.FromBinary(m.ItemReturnDate);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PNotice ToProtoNotice(Notice src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PNotice();
        m.Title = src.Title;
        m.Message = src.Message;
        m.LastUpdate = src.LastUpdate.ToBinary();
        return m;
    }
    public static Notice FromProtoNotice(Web_Mir2.Shared.Protocol.PNotice m)
    {
        if (m == null) return null;
        var d = new Notice();
        d.Title = m.Title;
        d.Message = m.Message;
        d.LastUpdate = DateTime.FromBinary(m.LastUpdate);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PPacketGameShopItem ToProtoPacketGameShopItem(PacketGameShopItem src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PPacketGameShopItem();
        return m;
    }
    public static PacketGameShopItem FromProtoPacketGameShopItem(Web_Mir2.Shared.Protocol.PPacketGameShopItem m)
    {
        if (m == null) return null;
        var d = new PacketGameShopItem();
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PQuestItemReward ToProtoQuestItemReward(QuestItemReward src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PQuestItemReward();
        return m;
    }
    public static QuestItemReward FromProtoQuestItemReward(Web_Mir2.Shared.Protocol.PQuestItemReward m)
    {
        if (m == null) return null;
        var d = new QuestItemReward();
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PQuestTaskTarget ToProtoQuestTaskTarget(QuestTaskTarget src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PQuestTaskTarget();
        m.Type = ((int)src.Type);
        m.Name = src.Name;
        m.MapIndex = src.MapIndex;
        m.X = src.X;
        m.Y = src.Y;
        m.MonsterIndex = src.MonsterIndex;
        return m;
    }
    public static QuestTaskTarget FromProtoQuestTaskTarget(Web_Mir2.Shared.Protocol.PQuestTaskTarget m)
    {
        if (m == null) return null;
        var d = new QuestTaskTarget();
        d.Type = ((QuestTargetType)m.Type);
        d.Name = m.Name;
        d.MapIndex = m.MapIndex;
        d.X = m.X;
        d.Y = m.Y;
        d.MonsterIndex = m.MonsterIndex;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PRankCharacterInfo ToProtoRankCharacterInfo(RankCharacterInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PRankCharacterInfo();
        m.PlayerId = src.PlayerId;
        m.Name = src.Name;
        m.Class = ((int)src.Class);
        m.Level = src.level;
        m.Experience = src.Experience;
        m.LastUpdated = src.LastUpdated.ToBinary();
        return m;
    }
    public static RankCharacterInfo FromProtoRankCharacterInfo(Web_Mir2.Shared.Protocol.PRankCharacterInfo m)
    {
        if (m == null) return null;
        var d = new RankCharacterInfo();
        d.PlayerId = m.PlayerId;
        d.Name = m.Name;
        d.Class = ((MirClass)m.Class);
        d.level = m.Level;
        d.Experience = m.Experience;
        d.LastUpdated = DateTime.FromBinary(m.LastUpdated);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PRentalInformation ToProtoRentalInformation(RentalInformation src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PRentalInformation();
        m.OwnerName = src.OwnerName;
        m.BindingFlags = ((int)src.BindingFlags);
        m.ExpiryDate = src.ExpiryDate.ToBinary();
        m.RentalLocked = src.RentalLocked;
        return m;
    }
    public static RentalInformation FromProtoRentalInformation(Web_Mir2.Shared.Protocol.PRentalInformation m)
    {
        if (m == null) return null;
        var d = new RentalInformation();
        d.OwnerName = m.OwnerName;
        d.BindingFlags = ((BindMode)m.BindingFlags);
        d.ExpiryDate = DateTime.FromBinary(m.ExpiryDate);
        d.RentalLocked = m.RentalLocked;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PSealedInfo ToProtoSealedInfo(SealedInfo src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PSealedInfo();
        m.ExpiryDate = src.ExpiryDate.ToBinary();
        m.NextSealDate = src.NextSealDate.ToBinary();
        return m;
    }
    public static SealedInfo FromProtoSealedInfo(Web_Mir2.Shared.Protocol.PSealedInfo m)
    {
        if (m == null) return null;
        var d = new SealedInfo();
        d.ExpiryDate = DateTime.FromBinary(m.ExpiryDate);
        d.NextSealDate = DateTime.FromBinary(m.NextSealDate);
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PUserItem ToProtoUserItem(UserItem src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PUserItem();
        m.UniqueID = src.UniqueID;
        m.ItemIndex = src.ItemIndex;
        m.CurrentDura = ((int)src.CurrentDura);
        m.MaxDura = ((int)src.MaxDura);
        m.Count = ((int)src.Count);
        m.RefinedValue = ((int)src.RefinedValue);
        m.RefineAdded = ((int)src.RefineAdded);
        m.RefineSuccessChance = src.RefineSuccessChance;
        m.DuraChanged = src.DuraChanged;
        m.SoulBoundId = src.SoulBoundId;
        m.Identified = src.Identified;
        m.Cursed = src.Cursed;
        m.WeddingRing = src.WeddingRing;
        m.Slots.AddRange(src.Slots.Select(x => ProtoBridge.ToProtoUserItem(x)).ToList());
        m.BuybackExpiryDate = src.BuybackExpiryDate.ToBinary();
        m.ExpireInfo = ProtoBridge.ToProtoExpireInfo(src.ExpireInfo);
        m.RentalInformation = ProtoBridge.ToProtoRentalInformation(src.RentalInformation);
        m.SealedInfo = ProtoBridge.ToProtoSealedInfo(src.SealedInfo);
        m.IsShopItem = src.IsShopItem;
        m.ShopCurrencyType = ((int)src.ShopCurrencyType);
        m.ShopPrice = src.ShopPrice;
        m.Awake = ProtoBridge.ToProtoAwake(src.Awake);
        m.AddedStats = ProtoBridge.ToProtoStats(src.AddedStats);
        return m;
    }
    public static UserItem FromProtoUserItem(Web_Mir2.Shared.Protocol.PUserItem m)
    {
        if (m == null) return null;
        var d = (UserItem)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(UserItem));
        d.UniqueID = m.UniqueID;
        d.ItemIndex = m.ItemIndex;
        d.CurrentDura = ((ushort)m.CurrentDura);
        d.MaxDura = ((ushort)m.MaxDura);
        d.Count = ((ushort)m.Count);
        d.RefinedValue = ((RefinedValue)m.RefinedValue);
        d.RefineAdded = ((byte)m.RefineAdded);
        d.RefineSuccessChance = m.RefineSuccessChance;
        d.DuraChanged = m.DuraChanged;
        d.SoulBoundId = m.SoulBoundId;
        d.Identified = m.Identified;
        d.Cursed = m.Cursed;
        d.WeddingRing = m.WeddingRing;
        d.Slots = m.Slots.Select(x => ProtoBridge.FromProtoUserItem(x)).ToArray();
        d.BuybackExpiryDate = DateTime.FromBinary(m.BuybackExpiryDate);
        d.ExpireInfo = ProtoBridge.FromProtoExpireInfo(m.ExpireInfo);
        d.RentalInformation = ProtoBridge.FromProtoRentalInformation(m.RentalInformation);
        d.SealedInfo = ProtoBridge.FromProtoSealedInfo(m.SealedInfo);
        d.IsShopItem = m.IsShopItem;
        d.ShopCurrencyType = ((byte)m.ShopCurrencyType);
        d.ShopPrice = m.ShopPrice;
        d.Awake = ProtoBridge.FromProtoAwake(m.Awake);
        d.AddedStats = ProtoBridge.FromProtoStats(m.AddedStats);
#if MIR2_CLIENT
        // 客户端 UserItem.Info 是查表字段（ItemInfoTable），GetUninitializedObject 不会填充。
        // 历史上 Info 是计算属性自动查表；proto 迁移后必须在这里主动按 ItemIndex 查表，
        // 否则所有 FromProtoUserItem 生成的 UserItem.Info 都是 null（AddItem/Bind 后读取崩）。
        if (ExcelTableMgr.TryGetItem(d.ItemIndex, out var infoTable)) d.Info = infoTable;
#endif
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PWorldMapIcon ToProtoWorldMapIcon(WorldMapIcon src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PWorldMapIcon();
        m.ImageIndex = src.ImageIndex;
        m.Title = src.Title;
        m.MapIndex = src.MapIndex;
        return m;
    }
    public static WorldMapIcon FromProtoWorldMapIcon(Web_Mir2.Shared.Protocol.PWorldMapIcon m)
    {
        if (m == null) return null;
        var d = new WorldMapIcon();
        d.ImageIndex = m.ImageIndex;
        d.Title = m.Title;
        d.MapIndex = m.MapIndex;
        return d;
    }

    public static Web_Mir2.Shared.Protocol.PWorldMapSetup ToProtoWorldMapSetup(WorldMapSetup src)
    {
        if (src == null) return null;
        var m = new Web_Mir2.Shared.Protocol.PWorldMapSetup();
        m.Enabled = src.Enabled;
        m.Icons.AddRange(src.Icons.Select(x => ProtoBridge.ToProtoWorldMapIcon(x)).ToList());
        return m;
    }
    public static WorldMapSetup FromProtoWorldMapSetup(Web_Mir2.Shared.Protocol.PWorldMapSetup m)
    {
        if (m == null) return null;
        var d = new WorldMapSetup();
        d.Enabled = m.Enabled;
        d.Icons = m.Icons.Select(x => ProtoBridge.FromProtoWorldMapIcon(x)).ToList();
        return d;
    }

}
// ===== 批量原地 Copy：Clear + foreach Add，替代 Select 迭代器（降 GC）=====
public static class ProtoBatch
{
    public static void CopyStats(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PStats> dest, System.Collections.Generic.IEnumerable<Stats> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoStats(item));
    }

    public static void CopyAwake(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PAwake> dest, System.Collections.Generic.IEnumerable<Awake> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoAwake(item));
    }

    public static void CopyBaseStat(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PBaseStat> dest, System.Collections.Generic.IEnumerable<BaseStat> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoBaseStat(item));
    }

    public static void CopyBaseStats(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PBaseStats> dest, System.Collections.Generic.IEnumerable<BaseStats> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoBaseStats(item));
    }

    public static void CopyChatItem(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PChatItem> dest, System.Collections.Generic.IEnumerable<ChatItem> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoChatItem(item));
    }

    public static void CopyClientAuction(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientAuction> dest, System.Collections.Generic.IEnumerable<ClientAuction> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientAuction(item));
    }

    public static void CopyClientBuff(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientBuff> dest, System.Collections.Generic.IEnumerable<ClientBuff> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientBuff(item));
    }

    public static void CopyClientFriend(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientFriend> dest, System.Collections.Generic.IEnumerable<ClientFriend> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientFriend(item));
    }

    public static void CopyClientGTMap(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientGTMap> dest, System.Collections.Generic.IEnumerable<ClientGTMap> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientGTMap(item));
    }

    public static void CopyClientIntelligentCreature(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientIntelligentCreature> dest, System.Collections.Generic.IEnumerable<ClientIntelligentCreature> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientIntelligentCreature(item));
    }

    public static void CopyClientMagic(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientMagic> dest, System.Collections.Generic.IEnumerable<ClientMagic> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientMagic(item));
    }

    public static void CopyClientMail(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientMail> dest, System.Collections.Generic.IEnumerable<ClientMail> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientMail(item));
    }

    public static void CopyClientMovementInfo(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientMovementInfo> dest, System.Collections.Generic.IEnumerable<ClientMovementInfo> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientMovementInfo(item));
    }

    public static void CopyClientQuestProgress(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientQuestProgress> dest, System.Collections.Generic.IEnumerable<ClientQuestProgress> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientQuestProgress(item));
    }

    public static void CopyClientRecipeInfo(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PClientRecipeInfo> dest, System.Collections.Generic.IEnumerable<ClientRecipeInfo> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoClientRecipeInfo(item));
    }

    public static void CopyExpireInfo(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PExpireInfo> dest, System.Collections.Generic.IEnumerable<ExpireInfo> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoExpireInfo(item));
    }

    public static void CopyGuildBuff(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PGuildBuff> dest, System.Collections.Generic.IEnumerable<GuildBuff> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoGuildBuff(item));
    }

    public static void CopyGuildBuffInfo(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PGuildBuffInfo> dest, System.Collections.Generic.IEnumerable<GuildBuffInfo> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoGuildBuffInfo(item));
    }

    public static void CopyGuildMember(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PGuildMember> dest, System.Collections.Generic.IEnumerable<GuildMember> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoGuildMember(item));
    }

    public static void CopyGuildRank(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PGuildRank> dest, System.Collections.Generic.IEnumerable<GuildRank> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoGuildRank(item));
    }

    public static void CopyGuildStorageItem(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PGuildStorageItem> dest, System.Collections.Generic.IEnumerable<GuildStorageItem> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoGuildStorageItem(item));
    }

    public static void CopyIntelligentCreatureItemFilter(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PIntelligentCreatureItemFilter> dest, System.Collections.Generic.IEnumerable<IntelligentCreatureItemFilter> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoIntelligentCreatureItemFilter(item));
    }

    public static void CopyIntelligentCreatureRules(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PIntelligentCreatureRules> dest, System.Collections.Generic.IEnumerable<IntelligentCreatureRules> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoIntelligentCreatureRules(item));
    }

    public static void CopyItemRentalInformation(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PItemRentalInformation> dest, System.Collections.Generic.IEnumerable<ItemRentalInformation> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoItemRentalInformation(item));
    }

    public static void CopyNotice(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PNotice> dest, System.Collections.Generic.IEnumerable<Notice> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoNotice(item));
    }

    public static void CopyQuestItemReward(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PQuestItemReward> dest, System.Collections.Generic.IEnumerable<QuestItemReward> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoQuestItemReward(item));
    }

    public static void CopyQuestTaskTarget(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PQuestTaskTarget> dest, System.Collections.Generic.IEnumerable<QuestTaskTarget> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoQuestTaskTarget(item));
    }

    public static void CopyRankCharacterInfo(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PRankCharacterInfo> dest, System.Collections.Generic.IEnumerable<RankCharacterInfo> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoRankCharacterInfo(item));
    }

    public static void CopyRentalInformation(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PRentalInformation> dest, System.Collections.Generic.IEnumerable<RentalInformation> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoRentalInformation(item));
    }

    public static void CopySealedInfo(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PSealedInfo> dest, System.Collections.Generic.IEnumerable<SealedInfo> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoSealedInfo(item));
    }

    public static void CopyUserItem(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PUserItem> dest, System.Collections.Generic.IEnumerable<UserItem> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoUserItem(item));
    }

    public static void CopyWorldMapIcon(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PWorldMapIcon> dest, System.Collections.Generic.IEnumerable<WorldMapIcon> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoWorldMapIcon(item));
    }

    public static void CopyWorldMapSetup(Google.Protobuf.Collections.RepeatedField<Web_Mir2.Shared.Protocol.PWorldMapSetup> dest, System.Collections.Generic.IEnumerable<WorldMapSetup> src)
    {
        if (dest == null || src == null) return;
        dest.Clear();
        foreach (var item in src) dest.Add(ProtoBridge.ToProtoWorldMapSetup(item));
    }


    // 零分配枚举源：替代 Select 迭代器。struct 枚举器不产生堆分配（ToProto 产生的对象除外）。
    public static FromEnumerable<TSrc, TDest> From<TSrc, TDest>(System.Collections.Generic.IEnumerable<TSrc> src, System.Func<TSrc, TDest> conv)
        => new FromEnumerable<TSrc, TDest>(src, conv);

    public readonly struct FromEnumerable<TSrc, TDest> : System.Collections.Generic.IEnumerable<TDest>
    {
        private readonly System.Collections.Generic.IEnumerable<TSrc> _src;
        private readonly System.Func<TSrc, TDest> _conv;
        public FromEnumerable(System.Collections.Generic.IEnumerable<TSrc> src, System.Func<TSrc, TDest> conv) { _src = src; _conv = conv; }
        public Enumerator GetEnumerator() => new Enumerator(_src == null ? null : _src.GetEnumerator(), _conv);
        System.Collections.Generic.IEnumerator<TDest> System.Collections.Generic.IEnumerable<TDest>.GetEnumerator() => GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        public struct Enumerator : System.Collections.Generic.IEnumerator<TDest>
        {
            private readonly System.Collections.Generic.IEnumerator<TSrc> _e;
            private readonly System.Func<TSrc, TDest> _conv;
            public Enumerator(System.Collections.Generic.IEnumerator<TSrc> e, System.Func<TSrc, TDest> conv) { _e = e; _conv = conv; Current = default(TDest); }
            public TDest Current { get; private set; }
            object System.Collections.IEnumerator.Current => Current;
            public bool MoveNext()
            {
                if (_e == null || !_e.MoveNext()) return false;
                Current = _conv(_e.Current);
                return true;
            }
            public void Reset() { if (_e != null) _e.Reset(); }
            public void Dispose() { if (_e != null) _e.Dispose(); }
        }
    }

    // 带过滤的零分配枚举源：替代 Where(...).Select(...).ToList()
    public static FilterEnumerable<TSrc, TDest> FromFilter<TSrc, TDest>(System.Collections.Generic.IEnumerable<TSrc> src, System.Func<TSrc, bool> filter, System.Func<TSrc, TDest> conv)
        => new FilterEnumerable<TSrc, TDest>(src, filter, conv);

    public readonly struct FilterEnumerable<TSrc, TDest> : System.Collections.Generic.IEnumerable<TDest>
    {
        private readonly System.Collections.Generic.IEnumerable<TSrc> _src;
        private readonly System.Func<TSrc, bool> _filter;
        private readonly System.Func<TSrc, TDest> _conv;
        public FilterEnumerable(System.Collections.Generic.IEnumerable<TSrc> src, System.Func<TSrc, bool> filter, System.Func<TSrc, TDest> conv) { _src = src; _filter = filter; _conv = conv; }
        public Enumerator GetEnumerator() => new Enumerator(_src == null ? null : _src.GetEnumerator(), _filter, _conv);
        System.Collections.Generic.IEnumerator<TDest> System.Collections.Generic.IEnumerable<TDest>.GetEnumerator() => GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        public struct Enumerator : System.Collections.Generic.IEnumerator<TDest>
        {
            private readonly System.Collections.Generic.IEnumerator<TSrc> _e;
            private readonly System.Func<TSrc, bool> _filter;
            private readonly System.Func<TSrc, TDest> _conv;
            public Enumerator(System.Collections.Generic.IEnumerator<TSrc> e, System.Func<TSrc, bool> filter, System.Func<TSrc, TDest> conv) { _e = e; _filter = filter; _conv = conv; Current = default(TDest); }
            public TDest Current { get; private set; }
            object System.Collections.IEnumerator.Current => Current;
            public bool MoveNext()
            {
                while (_e != null && _e.MoveNext())
                {
                    if (_filter != null && !_filter(_e.Current)) continue;
                    Current = _conv(_e.Current);
                    return true;
                }
                return false;
            }
            public void Reset() { if (_e != null) _e.Reset(); }
            public void Dispose() { if (_e != null) _e.Dispose(); }
        }
    }
}
