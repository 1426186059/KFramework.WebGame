// 原始传奇 0config.level：角色等级表（300 条，level 1~300）。
// 每行是「升到该等级后」的成长数据，供以后做等级收益/经验曲线时直接查表。
// attribute 是三职业基础属性成长串：用 '&' 分成 3 段，顺序为【战士 & 法师 & 道士】，
// 每段内部是 '属性id#值' 用 '|' 分隔；属性 id 含义见 0config.attribute_score（1=hp、4=atk、5=atkmax、
// 6=def、7=defmax、8=hit、9=dodge、36=mp、96=zhunque、97=minjie 等）。
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    public sealed class OriginLevelTable
    {
        [JsonPropertyName("level")] public int level { get; set; } // 目标等级（1~300）
        [JsonPropertyName("upgrade")] public long upgrade { get; set; } // 升级所需值（最高 6000000000，超出 int32，必须用 long）
        [JsonPropertyName("levelParam")] public int levelParam { get; set; } // 等级参数（全表固定 20000）
        [JsonPropertyName("cost")] public string cost { get; set; } = ""; // 升级消耗，形如 '500#1' = 物品500×1
        [JsonPropertyName("value")] public int value { get; set; } // 等级数值（153~7435，随等级递增）
        [JsonPropertyName("limitExp")] public string limitExp { get; set; } = ""; // 越级经验衰减串，形如 '0#10000|160#7500|320#5000|400#2500' = 等级差#经验百分比
        [JsonPropertyName("attribute")] public string attribute { get; set; } = ""; // 三职业属性成长串：'&' 分 3 段（战/法/道），每段 'id#值|id#值'
    }
}
