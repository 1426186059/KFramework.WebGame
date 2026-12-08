// 浏览器 WASM（AOT/裁剪）构建没有反射元数据，基于反射的 System.Text.Json 会抛
// JsonSerializerIsReflectionDisabled。因此所有 (反)序列化都走【源生成】的 AppJsonContext，
// 并通过 KFramework.MonoGame.JsonTool 这个静态工具类统一入口（传入 JsonTypeInfo<T>，
// 由编译期生成代码完成，不碰反射）。
using System.Text.Json;
using System.Text.Json.Serialization;

[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Default,
    WriteIndented = false,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(Dictionary<string, string>), TypeInfoPropertyName = "LanguageTextDictionary")]
[JsonSerializable(typeof(MapTable))]
[JsonSerializable(typeof(ModelInfoTable))]
[JsonSerializable(typeof(OriginMir2Config2))]
[JsonSerializable(typeof(SkillConditionTable))]
[JsonSerializable(typeof(Dictionary<int, Dictionary<int, SkillConditionTable>>))]
[JsonSerializable(typeof(OriginMir2Config0))]
[JsonSerializable(typeof(OriginStageEffectTable))]
// 5config 分片（effect 表：施法特效；skillEffects：特效时序；soundnormal 表：地图 BGM）。
[JsonSerializable(typeof(EffectTable))]
[JsonSerializable(typeof(SkillEffectTable))]
[JsonSerializable(typeof(List<SkillEffectTable>))]
[JsonSerializable(typeof(Dictionary<string, List<SkillEffectTable>>))]
[JsonSerializable(typeof(SoundNormalTable))]
[JsonSerializable(typeof(Dictionary<string, SoundNormalTable>))]
[JsonSerializable(typeof(Dictionary<string, Dictionary<string, SoundNormalTable>>))]
[JsonSerializable(typeof(TitleTable))]
[JsonSerializable(typeof(Dictionary<int, TitleTable>))]
[JsonSerializable(typeof(SkillTable))]
[JsonSerializable(typeof(Dictionary<int, SkillTable>))]
[JsonSerializable(typeof(OriginMir2Config5))]
// 物品表 ItemInfoTable（顶层数组）：GM 面板、origin 渲染查模型号等需要全量物品时直接反序列化整张表。
// 统一用客户端 ItemInfoTable 类（OriginModel 列也在其中），不再有单独的 ItemTableDTO。
[JsonSerializable(typeof(ItemInfoTable))]
[JsonSerializable(typeof(List<ItemInfoTable>), TypeInfoPropertyName = "ItemInfoTableList")]
// 怪物表 MonsterInfoTable（顶层数组）：MonsterObject 取怪物专属音效等配置。
[JsonSerializable(typeof(MonsterInfoTable))]
[JsonSerializable(typeof(List<MonsterInfoTable>), TypeInfoPropertyName = "MonsterInfoList")]
[JsonSerializable(typeof(Stats))]
[JsonSerializable(typeof(SortedDictionary<Stat, int>))]
// 行会配置表：GuildBase 的 creationCosts 是 Dictionary<int,int>（物品索引 -> 数量，1 = 金币）。
[JsonSerializable(typeof(GuildBaseTable))]
[JsonSerializable(typeof(Dictionary<int, int>))]
[JsonSerializable(typeof(GuildLevelTable))]
[JsonSerializable(typeof(List<GuildLevelTable>), TypeInfoPropertyName = "GuildLevelTableList")]
[JsonSerializable(typeof(GuildBuffTable))]
[JsonSerializable(typeof(List<GuildBuffTable>), TypeInfoPropertyName = "GuildBuffTableList")]
// 属性信息表：字段照原始传奇 attribute_score，id 用咱们的 Stat 数值。
[JsonSerializable(typeof(StatConfigTable))]
[JsonSerializable(typeof(Dictionary<int, StatConfigTable>), TypeInfoPropertyName = "StatConfigDictionary")]
// 任务表 / NPC 表：服务端改为只下发配置 ID，客户端从本地 JSON 重建 ClientQuestInfoRunItem / ClientNPCInfoRunItem。
[JsonSerializable(typeof(QuestInfoTable))]
[JsonSerializable(typeof(List<QuestInfoTable>), TypeInfoPropertyName = "QuestInfoTableList")]
[JsonSerializable(typeof(QuestOriginReward))]
[JsonSerializable(typeof(List<QuestOriginReward>))]
[JsonSerializable(typeof(QuestOriginKill))]
[JsonSerializable(typeof(QuestOriginSkillGoal))]
[JsonSerializable(typeof(List<QuestOriginSkillGoal>))]
[JsonSerializable(typeof(QuestOriginAlternate))]
[JsonSerializable(typeof(NPCInfoTable))]
[JsonSerializable(typeof(List<NPCInfoTable>), TypeInfoPropertyName = "NPCInfoTableList")]
[JsonSerializable(typeof(NPCOriginSettings))]
[JsonSerializable(typeof(List<NPCPlacement>))]
[JsonSerializable(typeof(ExcelTableVector2Int))]
[JsonSerializable(typeof(MonsterDropSettingTable))]
[JsonSerializable(typeof(List<MonsterDropSettingTable>))]
[JsonSerializable(typeof(List<object>))]

// 图集 JSON 核心数据：普通图集 / MovieClip 图集及其嵌套类型与 frames 的两种集合形态。
[JsonSerializable(typeof(EgretAtlasJson))]
[JsonSerializable(typeof(EgretMovieClipJson))]
[JsonSerializable(typeof(EgretRectJson))]
[JsonSerializable(typeof(EgretMovieClipTimelineJson))]
[JsonSerializable(typeof(EgretMovieClipFrameJson))]
[JsonSerializable(typeof(EgretMovieClipLabelJson))]
[JsonSerializable(typeof(EgretMovieClipEventJson))]
[JsonSerializable(typeof(Dictionary<string, EgretRectJson>))]
[JsonSerializable(typeof(List<EgretRectJson>))]
// 资源总索引 manifest（allmanifest{ver}.json）：根即字典 { key: { v, s } }。
[JsonSerializable(typeof(Dictionary<string, ManifestEntryJson>), TypeInfoPropertyName = "ManifestEntryDictionary")]
// 白鹭资源清单 default.res.json：{ resources:[...], groups:[...] }。
[JsonSerializable(typeof(DefaultResJson))]
internal sealed partial class AppJsonContext : JsonSerializerContext
{
}
