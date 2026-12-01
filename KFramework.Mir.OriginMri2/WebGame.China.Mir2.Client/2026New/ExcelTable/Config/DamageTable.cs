// 5config.damage 单条记录（原始传奇战斗飘血）——客户端专属表，服务端配置表文件夹未建此 DTO。
// 原始表里 startarr/stoparr/endarr 是 List<List<string>>（如 [["0","-20","600"]]），
// offsetX/offsetY 也是字符串数字，这里按原始类型映射，查询时再转 int。
// 注意：三组数组的索引是受击方向，不是职业：0=默认，1=攻击者在右，2=攻击者在左。
using System.Collections.Generic;
using System.Text.Json.Serialization;

public class DamageTable
{
    [JsonPropertyName("id")]
    public int id { get; set; }

    [JsonPropertyName("side")]
    public int side { get; set; }

    [JsonPropertyName("number")]
    public int number { get; set; } = -1;

    [JsonPropertyName("title")]
    public int title { get; set; } = -1;

    [JsonPropertyName("offsetX")]
    public string offsetX { get; set; } = "";

    [JsonPropertyName("offsetY")]
    public string offsetY { get; set; } = "";

    [JsonPropertyName("scaling")]
    public int scaling { get; set; } = 100;

    [JsonPropertyName("hierarchy")]
    public int hierarchy { get; set; }

    [JsonPropertyName("performance")]
    public int performance { get; set; }

    [JsonPropertyName("opportunity")]
    public int opportunity { get; set; }

    [JsonPropertyName("random_x_min")]
    public int random_x_min { get; set; }

    [JsonPropertyName("random_x_max")]
    public int random_x_max { get; set; }

    [JsonPropertyName("random_y_min")]
    public int random_y_min { get; set; }

    [JsonPropertyName("random_y_max")]
    public int random_y_max { get; set; }

    [JsonPropertyName("startarr")]
    public List<List<string>> startarr { get; set; } = new();

    [JsonPropertyName("stoparr")]
    public List<List<string>> stoparr { get; set; } = new();

    [JsonPropertyName("endarr")]
    public List<List<string>> endarr { get; set; } = new();
}
