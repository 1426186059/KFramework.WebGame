using System;
using System.Collections.Generic;

namespace Web_Mir2.Shared
{
    /// <summary>
    /// 原始传奇技能书映射（.ai/gen_skillbook_info.py 从 1config.item + 2config.skills_condition 导出，
    /// ExcelConfig/SkillBookInfo.json）：
    /// Index=物品 id；SkillId=原始技能 id（对应 OriginSkillTable.id）；
    /// MaxLevel=使用这本书后技能能达到的最高等级（0 起，就是技能面板显示的等级）；
    /// NeedUserLevel/Career/SubType=使用门槛（col24/col52/col21，SubType=64 激活书 / 216 升级书）。
    /// </summary>
    public sealed class SkillBookInfoTable
    {
        public int Index { get; set; }
        public string Name { get; set; } = string.Empty;
        public int SkillId { get; set; }
        public int MaxLevel { get; set; }
        public int NeedUserLevel { get; set; }
        public int Career { get; set; }
        public int SubType { get; set; }
    }
}
