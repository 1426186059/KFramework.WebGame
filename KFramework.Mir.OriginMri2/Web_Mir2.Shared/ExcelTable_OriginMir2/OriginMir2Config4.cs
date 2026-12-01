// 原始传奇配置分片 4config 的表 DTO（对应 4config10.25341.1.json）。
// 声明的表：npcstore / _task / monster。
// 单表 DTO 定义在 ConfigTable/ 子目录。
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    /// <summary>4config 分片根类（只声明需要的表）。</summary>
    public sealed class OriginMir2Config4
    {
        [JsonPropertyName("npcstore")] public Dictionary<int, Dictionary<int, OriginStoreItemTable>> npcstore { get; set; } = new(); // 商店表（商店id → 商品记录）
        // 4config._task 任务权威表（key = 任务 id），单条 DTO 见 OriginTaskTable
        [JsonPropertyName("_task")] public Dictionary<string, OriginTaskTable> _task { get; set; } = new();
        // 怪物表（4848）：name/model/level/attribute/bossDrop/gather，Mir2MonsterConverter 导出 MonsterInfo.json 的源表。
        [JsonPropertyName("monster")] public Dictionary<string, OriginMonsterTable> monster { get; set; } = new();
    }
}
