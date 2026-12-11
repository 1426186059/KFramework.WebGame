// 原始传奇配置分片 0config 的表 DTO（对应 0config10.25341.1.json）。
// 声明的表：conditions / global / level / map / attribute_score / stageeffect。
// 单表 DTO 定义在 ConfigTable/ 子目录。
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    /// <summary>0config 分片根类（只声明需要的表）。
    /// key 用 string：原始配置里存在 "undefined" 等非数字 key，用 int 会让整表反序列化失败。</summary>
    public sealed class OriginMir2Config0
    {
        [JsonPropertyName("conditions")] public Dictionary<string, OriginConditionTable> conditions { get; set; } = new(); // 条件表（id → 条件）
        [JsonPropertyName("global")] public Dictionary<string, OriginGlobalTable> global { get; set; } = new(); // 全局配置表（id → 值）
        [JsonPropertyName("level")] public Dictionary<string, OriginLevelTable> level { get; set; } = new(); // 角色等级表（300）：每级属性成长 / 升级消耗 / 经验曲线，attribute 为战&法&道三段
        [JsonPropertyName("map")] public Dictionary<string, OriginMapTable> map { get; set; } = new(); // 地图表（991）：任务目标地图名 / 地图像素尺寸（Mir2QuestConverter、MapInfoEditor）
        [JsonPropertyName("attribute_score")] public Dictionary<string, OriginAttributeScoreTable> attribute_score { get; set; } = new(); // 属性名表（150）：物品 col40 属性串解析（Mir2ItemConverter）
        [JsonPropertyName("stageeffect")] public Dictionary<string, OriginStageEffectTable> stageeffect { get; set; } = new(); // 地图场景特效表（1104）：灯光/光柱等按地图 id 布置，客户端 MapControl 加载
    }
}
