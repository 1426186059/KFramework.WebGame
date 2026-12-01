// 5config.skillEffects：技能特效归属表（176 条）。key=技能id 或 技能id*100+等级，值是特效记录数组。
// 本表是 efftype=0 的一次性施法特效（原始 JS SkillBase.initEffects/playTargetEffects 用），
// buff 常驻特效走 bufferEffects 表（efftype=1），不要混用。
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared.ExcelTable_OriginMir2.Config
{
    public class OriginSkillEffectTable
    {
        [JsonPropertyName("id")] public int id { get; set; } // 记录 id

        [JsonPropertyName("skillid")] public int skillid { get; set; } // 技能 id（配置等级编制：skillId*100+level）

        // 特效 id = 5config.effect 表的主键，不是模型号！用法：effect[id].model 才是 CDN 模型号。
        // 例：火墙 effect=616 → effect[616].model=12006（施法火环闪光，一次性）；
        //     bufferEffects[3143] 的 effect=646 → effect[646].model=12036（地面燃烧火焰，循环）。
        [JsonPropertyName("effect")] public int effect { get; set; }

        [JsonPropertyName("frame")] public int frame { get; set; } // 绑定在角色动画第几帧触发（原始 JS ActionSound 用 o.frame）

        [JsonPropertyName("delaytime")] public int delaytime { get; set; } // 相对施法时刻的延迟毫秒（skillEffects 里通常是 0）

        // type 三路分派（原始 JS initEffects / playTargetEffects）：
        //   0=起手特效：addEffect(effect,null,caster.x,caster.y,...,caster.dir)，画施法者、方向跟随施法者；
        //   1=命中/目标特效：addEffect(effect,target,targetX,targetY-e,...)，画目标；
        //   2=飞行子弹：addSkillBullet(...)，飞抵后触发 type=1 命中。
        // 注意：bufferEffects 表里也有 type=2，但不是子弹，而是 addEntityEffect 挂在实体上的持续特效。区分看 efftype。
        [JsonPropertyName("type")] public int type { get; set; }

        // pos 不是"挂施法者还是挂目标"，只是 addEffect 的 layer 参数（1→5，否则→3）。
        [JsonPropertyName("pos")] public int pos { get; set; }

        // efftype：【决定走哪张表/播法】0=skillEffects 一次性(addEffect loop=1)；1=bufferEffects 循环(addEntityEffect loop=-1)。
        // skillEffects 表里恒为 0；bufferEffects 表里恒为 1。服务端当前 DTO 未声明此字段会落进 ExtraTables。
        [JsonPropertyName("efftype")] public int efftype { get; set; }

        [JsonPropertyName("sound")] public int sound { get; set; } // 音效 id（0=无）
        [JsonPropertyName("x")] public int x { get; set; } // 相对挂载点的 X 像素偏移
        [JsonPropertyName("y")] public int y { get; set; } // 相对挂载点的 Y 像素偏移
        [JsonPropertyName("front")] public int front { get; set; } // >0 时沿施法方向前移（战士刀光用）
        [JsonPropertyName("param")] public int param { get; set; } // 附加参数；=1 时受击重播（playHurtList），魔法盾为 0
    }
}
