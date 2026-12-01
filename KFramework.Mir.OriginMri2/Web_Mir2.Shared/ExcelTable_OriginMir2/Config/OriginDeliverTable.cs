// 3config.deliver 传送点表（id → 传送配置）。
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    public sealed class OriginDeliverTable
    {
        [JsonPropertyName("id")] public int? id { get; set; }
        [JsonPropertyName("toMapId")] public int? toMapId { get; set; }
        [JsonPropertyName("toNpcId")] public int? toNpcId { get; set; }
        [JsonPropertyName("x")] public int? x { get; set; }
        [JsonPropertyName("y")] public int? y { get; set; }
        [JsonPropertyName("showName")] public string? showName { get; set; }
        [JsonPropertyName("showText")] public string? showText { get; set; }
        [JsonPropertyName("condition")] public string? condition { get; set; }
        [JsonPropertyName("cost")] public string? cost { get; set; }
    }
}
