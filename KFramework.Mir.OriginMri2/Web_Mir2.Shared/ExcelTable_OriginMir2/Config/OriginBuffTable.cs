// 5config.buff：Buff 表，key = buff id。
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared.ExcelTable_OriginMir2.Config
{
    public class OriginBuffTable
    {
        [JsonPropertyName("id")] public int id { get; set; } // Buff 配置 id
        [JsonPropertyName("name")] public string name { get; set; } = ""; // 配置内部名
        [JsonPropertyName("trigger")] public int trigger { get; set; } // 触发方式
        [JsonPropertyName("bufferType")] public int bufferType { get; set; } // Buff 类型编号
        [JsonPropertyName("priority")] public int priority { get; set; } // 叠加/覆盖优先级
        [JsonPropertyName("probability")] public int probability { get; set; } // 触发概率（10000=100%）
        [JsonPropertyName("show")] public string show { get; set; } = ""; // 显示方式
        [JsonPropertyName("buffGroup")] public int buffGroup { get; set; } // Buff 分组
        [JsonPropertyName("totalTime")] public int totalTime { get; set; } // 持续时间（毫秒）
        [JsonPropertyName("cdTime")] public int cdTime { get; set; } // 冷却时间（毫秒）
        [JsonPropertyName("icon")] public string icon { get; set; } = ""; // 图标资源标识
        [JsonPropertyName("buffName")] public string buffName { get; set; } = ""; // 玩家可见名称
        [JsonPropertyName("txt")] public string txt { get; set; } = ""; // 玩家可见描述
        // 指向 bufferEffects 表的键（不是 effect id！也不是模型号）。
        // 用法：cm.bufferEffects[buffeffect] → 里面每条的 effect 才是 5config.effect 表主键 → effect.model 才是 CDN 模型号。
        // 火墙 buff 90020301..31407 的 buffeffect=3143 → bufferEffects[3143] → effect646 → model12036（地面火焰）；
        // 魔法盾 buff 90020201..204 的 buffeffect=1212101 → bufferEffects[1212101] → effect623 → model12013（常驻盾）。
        [JsonPropertyName("buffeffect")] public int buffeffect { get; set; }
        [JsonPropertyName("isshow")] public int isshow { get; set; } // 是否显示图标（1=显示）
        [JsonPropertyName("sort")] public int sort { get; set; } // 图标排序
        [JsonPropertyName("txt1")] public string txt1 { get; set; } = ""; // 附加描述文本
        [JsonPropertyName("piaozi")] public int piaozi { get; set; } // 飘字显示值
        [JsonPropertyName("nbvalue")] public int nbvalue { get; set; } // 数值参数
        [JsonPropertyName("parameter")] public string parameter { get; set; } = ""; // 扩展参数串
        [JsonPropertyName("extraParam")] public string extraParam { get; set; } = ""; // 额外参数串（属性加成等）
        [JsonPropertyName("cdShow")] public int cdShow { get; set; } // 是否显示冷却
        [JsonPropertyName("iconEffect")] public string iconEffect { get; set; } = ""; // 图标特效资源
    }
}
