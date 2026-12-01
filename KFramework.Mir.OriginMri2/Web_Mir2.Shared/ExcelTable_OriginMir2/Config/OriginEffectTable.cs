// 5config.effect：特效表（2336 条）。effectId → model/action/dir/intval/blendmode，AnimExportService 用它给特效模型取名/归类。
// 客户端/服务端都通过 SkillEffectTable.effect 或 bufferEffects 条目的 effect（本表主键）查到这里，再取 model 去 CDN 找帧图集。
using System.Text.Json.Serialization;

namespace Web_Mir2.Shared.ExcelTable_OriginMir2.Config
{
    public class OriginEffectTable
    {
        [JsonPropertyName("id")] public int id { get; set; } // 特效 id（本表主键；被 skillEffects/bufferEffects 的 effect 字段引用）

        // 动画资源模型号 = CDN model/{model}/{1000*model+10*action+dir}.png|json。
        // 例：effect616→model12006（火墙施法火环，一次性）；effect646→model12036（火墙地面火焰，循环）；
        //     effect622→model12012（魔法盾施法闪光）；effect623→model12013（魔法盾常驻盾）。
        [JsonPropertyName("model")] public int model { get; set; }

        [JsonPropertyName("action")] public int action { get; set; } // 动作号；参与 CDN sourceId=1000*model+10*action+dir 计算

        [JsonPropertyName("dir")] public int dir { get; set; } // 固定方向（totaldir=1 时用它）；编号体系 Up=0,Right=2,Down=4,Left=6

        [JsonPropertyName("totaldir")] public int totaldir { get; set; } // 方向总数：1=不区分方向(用 dir)，8=跟随施法者方向

        [JsonPropertyName("intval")] public int intval { get; set; } // 每帧毫秒数（原始 JS setAction 的 clip.interval）

        [JsonPropertyName("blendmode")] public string blendmode { get; set; } = ""; // 混合模式：add=加法混合，normal=普通
    }
}
