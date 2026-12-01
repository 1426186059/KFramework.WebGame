// 5config.damage：原始传奇战斗飘血表（客户端 BloodMovie 用）。
// 服务端不消费此表，但配置表 DTO 与客户端保持同一套（两边命名空间统一为 ExcelConfig）。
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared.ExcelTable_OriginMir2.Config
{
    public class DamageTable
    {
        [JsonPropertyName("id")] public int id { get; set; }
        [JsonPropertyName("side")] public int side { get; set; }
        [JsonPropertyName("number")] public int number { get; set; } = -1;
        [JsonPropertyName("title")] public int title { get; set; } = -1;
        [JsonPropertyName("offsetX")] public string offsetX { get; set; } = "";
        [JsonPropertyName("offsetY")] public string offsetY { get; set; } = "";
        [JsonPropertyName("scaling")] public int scaling { get; set; } = 100;
        [JsonPropertyName("hierarchy")] public int hierarchy { get; set; }
        [JsonPropertyName("performance")] public int performance { get; set; }
        [JsonPropertyName("opportunity")] public int opportunity { get; set; }
        [JsonPropertyName("random_x_min")] public int random_x_min { get; set; }
        [JsonPropertyName("random_x_max")] public int random_x_max { get; set; }
        [JsonPropertyName("random_y_min")] public int random_y_min { get; set; }
        [JsonPropertyName("random_y_max")] public int random_y_max { get; set; }
        [JsonPropertyName("startarr")] public List<List<string>> startarr { get; set; } = new();
        [JsonPropertyName("stoparr")] public List<List<string>> stoparr { get; set; } = new();
        [JsonPropertyName("endarr")] public List<List<string>> endarr { get; set; } = new();
    }
}
