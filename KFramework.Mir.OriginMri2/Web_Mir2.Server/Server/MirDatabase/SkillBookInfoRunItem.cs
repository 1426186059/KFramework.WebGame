using Web_Mir2.Shared;
using System;
using System.Collections.Generic;

namespace Server.MirDatabase
{
    /// <summary>
    /// 原始传奇技能书映射（Tools 构建期从 1config.item + 2config.skills_condition 导出，ExcelConfig/SkillBookInfo.json）：
    /// Index=物品 id；SkillId=原始技能 id（对应 OriginSkillTable.id）；
    /// MaxLevel=使用这本书后技能能达到的最高等级（激活书=可训练上限 3，4/5/6/7 级书=4/5/6/7）；
    /// NeedUserLevel/Career/SubType=使用门槛（col24/col52/col21，SubType=64 激活书 / 216 升级书）。
    /// </summary>
    public class SkillBookInfoRunItem
    {
        public SkillBookInfoTable Info { get; set; } = new SkillBookInfoTable();
        public int Index
        {
            get { return Info.Index; }
        }
        public string Name
        {
            get { return Info.Name; }
        }
        public int SkillId
        {
            get { return Info.SkillId; }
        }
        public int MaxLevel
        {
            get { return Info.MaxLevel; }
        }
        /// <summary>SubType=64 是激活书（学完 0 级起步），216 是升级书（直接提到 MaxLevel）。</summary>
        public bool IsActivationBook
        {
            get { return Info.SubType == 64; }
        }
        /// <summary>使用这本书需要的角色等级（col24）。</summary>
        public int NeedUserLevel
        {
            get { return Info.NeedUserLevel; }
        }
        public int Career
        {
            get { return Info.Career; }
        }
        public int SubType
        {
            get { return Info.SubType; }
        }

        public SkillBookInfoRunItem(SkillBookInfoTable info)
        {
            Info = info ?? new SkillBookInfoTable();
        }

        private static Dictionary<int, SkillBookInfoRunItem> _byIndex;

        /// <summary>按物品 id 查表。</summary>
        public static SkillBookInfoRunItem Find(int itemIndex)
        {
            if (_byIndex != null) return _byIndex.TryGetValue(itemIndex, out var info) ? info : null;
            return null;
        }

        public static void BuildIndex(List<SkillBookInfoRunItem> list)
        {
            _byIndex = new Dictionary<int, SkillBookInfoRunItem>();
            if (list == null) return;
            foreach (var info in list)
                if (info != null && info.Index > 0 && !_byIndex.ContainsKey(info.Index))
                    _byIndex[info.Index] = info;
        }
    }
}
