// 5config.wayGeter 获取途径表（id → 途径）：npc.wayGet 的 "#" 前段是该表 id，用于显示途径名。
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    public sealed class OriginWayGeterTable
    {
        [JsonPropertyName("id")] public int id { get; set; }
        [JsonPropertyName("name")] public string name { get; set; } = "";
        [JsonPropertyName("item")] public int item { get; set; }
        [JsonPropertyName("iconLink")] public string iconLink { get; set; } = "";
        [JsonPropertyName("storeId")] public string storeId { get; set; } = "";
    }
}
