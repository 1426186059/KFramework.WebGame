/// <summary>
/// 客户端技能静态配置（对应本地 MyRes/ExcelConfig/MagicInfo.json，214 条原始传奇技能）。
/// 只保留客户端渲染/普攻选技能需要的字段；完整字段在服务端 ExcelConfig/MagicInfo.json。
/// 注意 Spell 是引擎内部编号（如攻杀剑术=2），OriginId 才是原始传奇 skill id（11021）——
/// 按 OriginId 建索引，因为服务端 S.Magic.Spell 下发的是原始 id。
/// </summary>
public class MagicInfoTable
{
    public string Name { get; set; } = string.Empty;
    public Spell Spell { get; set; }
    public int OriginId { get; set; }
    public int Career { get; set; }
    public int HandlerType { get; set; }
    public int Aoe { get; set; }
    public int TargetType { get; set; }
    public int Action { get; set; }
    public int DelayBase { get; set; }
    public int CommonCd { get; set; }
    public int IsAuto { get; set; }
    /// <summary>1=被动技能（如攻杀剑术 11021）；普攻时按 CD 就绪选用。</summary>
    public int Passive { get; set; }
    public int IsShow { get; set; }
}
