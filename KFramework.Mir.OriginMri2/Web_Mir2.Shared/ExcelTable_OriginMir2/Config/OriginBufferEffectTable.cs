// 5config.bufferEffects：buff 持续特效表（26 条）。key = buff.buffeffect（不是技能 id，也不是 effect id）。
// 这是 efftype=1 的特效链路：原始 JS ARpgBuffManager.addBuff 用 cm.bufferEffects[buff.buffeffect]
// 挂 addEntityEffect(effect,x,y,-1,pos,delaytime)，第5参 -1=无限循环，removeBuff 时销毁；
// 与 efftype=0 的 skillEffects（施法一次性）是两条独立链路。
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared.ExcelTable_OriginMir2.Config
{
    public class OriginBufferEffectTable
    {
        [JsonPropertyName("id")] public int id { get; set; } // 记录 id

        [JsonPropertyName("skillid")] public int skillid { get; set; } // buffeffect 值（如 3143 火墙 / 1212101 魔法盾）

        // 特效 id = 5config.effect 表主键，不是模型号：effect[id].model 才是 CDN 资源。
        // 火墙：effect646 → model12036（地面燃烧火焰）；魔法盾：effect623 → model12013（常驻盾）。
        [JsonPropertyName("effect")] public int effect { get; set; }

        // 特效表现类型：bufferEffects 表里恒为 1（buff 常驻循环）。
        [JsonPropertyName("efftype")] public int efftype { get; set; }

        // type：本表里 1=挂实体的持续特效、2=挂实体的场景型持续特效（不是子弹！）。
        // 火墙 bufferEffects[3143] 是 type2 effect646；魔法盾 bufferEffects[1212101] 是 type1 effect623。
        [JsonPropertyName("type")] public int type { get; set; }

        // 相对 buff 挂载时刻的延迟毫秒：原版 addEntityEffect 用 delaytime + 当前时间作 startTime。
        [JsonPropertyName("delaytime")] public int delaytime { get; set; }

        [JsonPropertyName("pos")] public int pos { get; set; } // 层级参数：1→5，否则→3
        [JsonPropertyName("x")] public int x { get; set; } // 相对挂载点的 X 像素偏移
        [JsonPropertyName("y")] public int y { get; set; } // 相对挂载点的 Y 像素偏移
        [JsonPropertyName("front")] public int front { get; set; } // >0 时前置
        [JsonPropertyName("param")] public int param { get; set; } // 附加参数
        [JsonPropertyName("sound")] public int sound { get; set; } // 音效 id（0=无）
    }
}
