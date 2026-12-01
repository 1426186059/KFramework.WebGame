using System.Text.Json.Serialization;

namespace Web_Mir2.Shared.ExcelTable_OriginMir2.Config
{
    // 2config.skills_condition：技能等级条件表（技能id → 等级 → 条件记录）。condition 原始为字符串（如 "10100"）。
    public class OriginSkillConditionTable
    {
        [JsonPropertyName("skillId")] public int skillId { get; set; } // 技能 id
        [JsonPropertyName("level")] public int level { get; set; } // 技能等级
        [JsonPropertyName("effLevelID")] public int effLevelID { get; set; } // 生效等级 id
        [JsonPropertyName("condition")] public string condition { get; set; } = ""; // 学习条件（10000+等级）
        [JsonPropertyName("rate")] public int rate { get; set; } // 伤害倍率（万分比，10000=1.0 倍）
        [JsonPropertyName("extraHurt")] public int extraHurt { get; set; } // 附加伤害
        [JsonPropertyName("buffers")] public string buffers { get; set; } = ""; // 关联 buff id（多个用 # 分隔）
        [JsonPropertyName("monHurtAdd")] public int monHurtAdd { get; set; } // 对怪增伤（万分比）
        [JsonPropertyName("monHurtAddFix")] public int monHurtAddFix { get; set; } // 对怪伤害加成
        [JsonPropertyName("hurt")] public int hurt { get; set; } // 对人伤害
        [JsonPropertyName("show")] public string show { get; set; } = ""; // 显示文本
        [JsonPropertyName("cdTime")] public int cdTime { get; set; } // 冷却时间
        [JsonPropertyName("mpCost")] public int mpCost { get; set; } // 魔法消耗
        [JsonPropertyName("cost")] public string cost { get; set; } = ""; // 升级消耗（如 "12011#1"）
        [JsonPropertyName("skilled")] public string skilled { get; set; } = ""; // 熟练度需求（字符串，如 "200"/"1000"）
        [JsonPropertyName("pkHurt")] public int pkHurt { get; set; } // 对玩家伤害加成
        [JsonPropertyName("nbvalue")] public int nbvalue { get; set; } // 内功值
        // 原始 2config 的 param 是字符串（如 "15000#15000#..."），不能声明成 int，否则整张 skills_condition 反序列化失败。
        [JsonPropertyName("param")] public string param { get; set; } = ""; // 技能参数
    }
}
