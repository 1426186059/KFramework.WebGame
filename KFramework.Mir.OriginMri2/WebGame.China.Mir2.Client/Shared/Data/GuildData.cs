public class GuildRank
{
    public List<GuildMember> Members = new List<GuildMember>();
    public string Name = "";
    public int Index = 0;
    public GuildRankOptions Options = (GuildRankOptions)0;

    public GuildRank() { }
}

public class GuildStorageItem
{
    public UserItem Item;
    public long UserId = 0;
    public GuildStorageItem() { }
}

public class GuildMember
{
    public string Name = "";
    public int Id;
    public object Player;
    public DateTime LastLogin;
    public bool hasvoted;
    public bool Online;

    public GuildMember() { }
}

public class GuildBuffInfo
{
    public int Id;
    public int Icon = 0;
    public string Name = "";
    public byte LevelRequirement;
    public byte PointsRequirement = 1;
    public int TimeLimit;
    public int ActivationCost;

    public readonly Stats Stats = new Stats();

    public GuildBuffInfo() 
    {
        Stats = new Stats();
    }

    public static GuildBuffInfo FromTable(Web_Mir2.Shared.GuildBuffTable table)
    {
        if (table == null) return null;

        var info = new GuildBuffInfo
        {
            Id = table.Id,
            Icon = table.Icon,
            Name = table.Name,
            LevelRequirement = table.LevelRequirement,
            PointsRequirement = table.PointsRequirement,
            TimeLimit = table.TimeLimit,
            ActivationCost = table.ActivationCost,
        };
        info.Stats[Stat.MaxAC] = table.BuffAc;
        info.Stats[Stat.MaxMAC] = table.BuffMac;
        info.Stats[Stat.MaxDC] = table.BuffDc;
        info.Stats[Stat.MaxMC] = table.BuffMc;
        info.Stats[Stat.MaxSC] = table.BuffSc;
        info.Stats[Stat.HP] = table.BuffMaxHp;
        info.Stats[Stat.MP] = table.BuffMaxMp;
        info.Stats[Stat.MineRatePercent] = table.BuffMineRate;
        info.Stats[Stat.GemRatePercent] = table.BuffGemRate;
        info.Stats[Stat.FishRatePercent] = table.BuffFishRate;
        info.Stats[Stat.ExpRatePercent] = table.BuffExpRate;
        info.Stats[Stat.CraftRatePercent] = table.BuffCraftRate;
        info.Stats[Stat.SkillGainMultiplier] = table.BuffSkillRate;
        info.Stats[Stat.HealthRecovery] = table.BuffHpRegen;
        info.Stats[Stat.SpellRecovery] = table.BuffMpRegen;
        info.Stats[Stat.AttackBonus] = table.BuffAttack;
        info.Stats[Stat.ItemDropRatePercent] = table.BuffDropRate;
        info.Stats[Stat.GoldDropRatePercent] = table.BuffGoldRate;
        return info;
    }
    public override string ToString()
    {
        return string.Format("{0}: {1}", Id, Name);
    }

    public string ShowStats()
    {
        string text = string.Empty;

        foreach (var val in Stats.Values)
        {
            var c = val.Value < 0 ? "Decreases" : "Increases";
            StatConfigTable config;
            bool hasConfig = ExcelTableMgr.TryGetStatConfig(val.Key, out config);
            string name = hasConfig && !string.IsNullOrEmpty(config.DisplayName) ? config.DisplayName
                : hasConfig && !string.IsNullOrEmpty(config.Description) ? config.Description
                : val.Key.ToString();
            bool percent = val.Key.ToString().Contains("Percent") || (hasConfig && config.Name != null && config.Name.Contains("Percent"));

            text += $"{c} {name} by: {val.Value}{(percent ? "%" : "")}.\n";
        }

        return text;
    }
}

public class GuildBuff
{
    public int Id;
    public GuildBuffInfo Info;
    public bool Active = false;
    public int ActiveTimeRemaining;

    public bool UsingGuildSkillIcon
    {
        get { return Info != null && Info.Icon < 1000; }
    }

    public GuildBuff() { }

    public GuildBuff(Web_Mir2.Shared.Protocol.PGuildBuff m)
    {
        if (m == null) return;
        Id = m.Id;
        Active = m.Active;
        ActiveTimeRemaining = m.ActiveTimeRemaining;
        // 静态配置从本地 GuildBuff.json 取，协议只带 Id 和运行时状态。
        GuildBuffInfo info;
        if (ExcelTableMgr.TryGetGuildBuff(Id, out info)) Info = info;
    }

}