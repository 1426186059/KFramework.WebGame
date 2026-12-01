// 原始传奇配置分片 3config 的根类（对应 3config10.25341.1.json）。
// 只声明需要的表：npc / deliver。
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    public sealed class OriginMir2Config3
    {
        // NPC 表（840）：name/model/depiction/button/function/storeId/scale... Mir2NPCConverter 的生成源。
        [JsonPropertyName("npc")] public Dictionary<string, OriginNPCTable> npc { get; set; } = new();
        [JsonPropertyName("deliver")] public Dictionary<string, OriginDeliverTable> deliver { get; set; } = new();
    }
}
