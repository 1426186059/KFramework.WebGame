using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    // 属性信息表：字段照原始传奇 0config.attribute_score；displayName 供客户端属性面板显示，键为属性数值 ID。
    public sealed class StatConfigTable
    {
        [JsonPropertyName("id")] public int Id { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; } = "";
        [JsonPropertyName("description")] public string Description { get; set; } = "";
        [JsonPropertyName("displayName")] public string DisplayName { get; set; } = "";
        [JsonPropertyName("type")] public int Type { get; set; }
        [JsonPropertyName("show")] public int Show { get; set; }
        [JsonPropertyName("display")] public int Display { get; set; }
        [JsonPropertyName("sorting")] public int? Sorting { get; set; }
        [JsonPropertyName("group")] public int? Group { get; set; }
        [JsonPropertyName("color")] public string Color { get; set; } = "";
        [JsonPropertyName("tips")] public string Tips { get; set; } = "";
    }
}
