// 原始传奇 0config.stageeffect：地图场景装饰特效表（1104 条，含灯光/光柱等）。
// 原版 JS：SceneEffectManager.addEffect(eid, null, x*MAP_GRID_WIDTH, y*MAP_GRID_HEIGHT, 3, -1, 0, null, null, null, scale, offsetX, offsetY, rotation)
// layer=3（实体之下），loop=-1（无限循环）。
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared
{
    public sealed class OriginStageEffectTable
    {
        [JsonPropertyName("id")] public int id { get; set; }
        [JsonPropertyName("stageid")] public int stageid { get; set; }   // 地图 id
        [JsonPropertyName("x")] public int x { get; set; }               // 格坐标 X（原版乘 MAP_GRID_WIDTH）
        [JsonPropertyName("y")] public int y { get; set; }               // 格坐标 Y（原版乘 MAP_GRID_HEIGHT）
        [JsonPropertyName("eid")] public int eid { get; set; }           // 5config.effect 的 id
        [JsonPropertyName("rotation")] public int rotation { get; set; }
        [JsonPropertyName("scale")] public int scale { get; set; }
        [JsonPropertyName("alpha")] public int alpha { get; set; }
        [JsonPropertyName("offsetX")] public int offsetX { get; set; }
        [JsonPropertyName("offsetY")] public int offsetY { get; set; }
    }
}
