using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    // 行会基础表：服务器和客户端都从 ExcelConfig/GuildBase.json 读取。
    public sealed class GuildBaseTable
    {
        [JsonPropertyName("minimumLevel")] public byte MinimumLevel { get; set; }
        [JsonPropertyName("expRate")] public float ExpRate { get; set; }
        [JsonPropertyName("pointPerLevel")] public byte PointPerLevel { get; set; }
        [JsonPropertyName("warTime")] public long WarTime { get; set; }
        [JsonPropertyName("warCost")] public uint WarCost { get; set; }
        [JsonPropertyName("newbieGuildBuffEnabled")] public bool NewbieGuildBuffEnabled { get; set; }
        [JsonPropertyName("newbieGuildExpBuff")] public int NewbieGuildExpBuff { get; set; }
        // 创建公会所需的多个物品条件，例如沃玛号角 + 100 万金币（itemName 为空表示金币）。
        [JsonPropertyName("creationCosts")] public List<CreationCost> CreationCosts { get; set; } = new List<CreationCost>();

        // 创建公会消耗项：itemName 为空表示金币，否则为物品名。
        public sealed class CreationCost
        {
            [JsonPropertyName("itemName")] public string ItemName { get; set; } = "";
            [JsonPropertyName("amount")] public uint Amount { get; set; }
        }
    }

    // 行会等级表：下标即行会等级，从 ExcelConfig/GuildLevel.json 读取。
    public sealed class GuildLevelTable
    {
        [JsonPropertyName("level")] public int Level { get; set; }
        [JsonPropertyName("experience")] public long Experience { get; set; }
        [JsonPropertyName("memberCap")] public int MemberCap { get; set; }
    }

    // 行会 Buff 配置表：服务器和客户端都从 ExcelConfig/GuildBuff.json 读取。
    public sealed class GuildBuffTable
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("icon")] public int Icon { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("levelRequirement")] public byte LevelRequirement { get; set; }
        [JsonPropertyName("pointsRequirement")] public byte PointsRequirement { get; set; } = 1;
        [JsonPropertyName("timeLimit")] public int TimeLimit { get; set; }
        [JsonPropertyName("activationCost")] public int ActivationCost { get; set; }

        [JsonPropertyName("buffAc")] public int BuffAc { get; set; }
        [JsonPropertyName("buffMac")] public int BuffMac { get; set; }
        [JsonPropertyName("buffDc")] public int BuffDc { get; set; }
        [JsonPropertyName("buffMc")] public int BuffMc { get; set; }
        [JsonPropertyName("buffSc")] public int BuffSc { get; set; }
        [JsonPropertyName("buffMaxHp")] public int BuffMaxHp { get; set; }
        [JsonPropertyName("buffMaxMp")] public int BuffMaxMp { get; set; }
        [JsonPropertyName("buffMineRate")] public int BuffMineRate { get; set; }
        [JsonPropertyName("buffGemRate")] public int BuffGemRate { get; set; }
        [JsonPropertyName("buffFishRate")] public int BuffFishRate { get; set; }
        [JsonPropertyName("buffExpRate")] public int BuffExpRate { get; set; }
        [JsonPropertyName("buffCraftRate")] public int BuffCraftRate { get; set; }
        [JsonPropertyName("buffSkillRate")] public int BuffSkillRate { get; set; }
        [JsonPropertyName("buffHpRegen")] public int BuffHpRegen { get; set; }
        [JsonPropertyName("buffMpRegen")] public int BuffMpRegen { get; set; }
        [JsonPropertyName("buffAttack")] public int BuffAttack { get; set; }
        [JsonPropertyName("buffDropRate")] public int BuffDropRate { get; set; }
        [JsonPropertyName("buffGoldRate")] public int BuffGoldRate { get; set; }
    }
}
