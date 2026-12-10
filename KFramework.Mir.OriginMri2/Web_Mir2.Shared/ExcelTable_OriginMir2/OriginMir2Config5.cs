// 原始传奇配置分片 5config 的表 DTO（对应 5config10.25341.1.json）。
// 风格：属性名 = 原键名，[JsonPropertyName] 绑定，不做语义改名。
// Dictionary 的 key 一律用 string：原始配置存在 "undefined" 等非数字 key，用 int 会导致整表反序列化失败。
// 单表 DTO 定义在 ConfigTable/ 子目录。
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    // ===================== 5config 顶层容器 =====================
    // 声明的表：buff / goals / mapnpc / skill / textstyle / soundnormal / skillEffects / effect / bufferEffects / title / damage / wayGeter。
    public sealed class OriginMir2Config5
    {
        [JsonPropertyName("buff")] public Dictionary<string, OriginBuffTable> buff { get; set; } = new(); // Buff 表（buffId → 配置），魔法盾持续时间等
        [JsonPropertyName("goals")] public Dictionary<string, OriginGoalTable> goals { get; set; } = new(); // 任务目标表（id → 目标）
        [JsonPropertyName("mapnpc")] public Dictionary<string, OriginMapNpcTable> mapnpc { get; set; } = new(); // NPC 摆放表（id → 摆放点）
        [JsonPropertyName("skill")] public Dictionary<string, OriginSkillTable> skill { get; set; } = new(); // 技能表（id → 技能）
        [JsonPropertyName("textstyle")] public Dictionary<string, OriginTextStyleTable> textstyle { get; set; } = new(); // 富文本样式表（id → 样式）
        [JsonPropertyName("soundnormal")] public Dictionary<string, Dictionary<string, OriginSoundNormalTable>> soundnormal { get; set; } = new(); // 地图背景音（4组：group → mapId → 音频记录），MapInfoEditor 用
        [JsonPropertyName("skillEffects")] public Dictionary<string, List<OriginSkillEffectTable>> skillEffects { get; set; } = new(); // 技能特效归属（key=技能id或技能id*100+等级 → 特效记录数组），服务端随技能下发 / 动画导出用
        [JsonPropertyName("effect")] public Dictionary<string, OriginEffectTable> effect { get; set; } = new(); // 特效表（2336）：effectId → model，动画导出取名用
        // buff 持续特效表（26）：key = buff.buffeffect（不是技能 id / effect id）。efftype=1 循环链路。
        // 火墙 buffeffect=3143 → effect646/model12036（地面火焰）；魔法盾 buffeffect=1212101 → effect623/model12013（常驻盾）。
        [JsonPropertyName("bufferEffects")] public Dictionary<string, List<OriginBufferEffectTable>> bufferEffects { get; set; } = new();
        [JsonPropertyName("title")] public Dictionary<string, OriginTitleTable> title { get; set; } = new(); // 称号表（2503）：称号 model 特效取名用
        [JsonPropertyName("wayGeter")] public Dictionary<string, OriginWayGeterTable> wayGeter { get; set; } = new(); // 获取途径表：npc.wayGet 前段 id → 途径名
        [JsonPropertyName("damage")] public Dictionary<string, DamageTable> damage { get; set; } = new(); // 飘血表（客户端 BloodMovie 用，两边 DTO 保持一致）
    }
}
