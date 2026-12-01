using Web_Mir2.Shared;
using System;
using System.Collections.Generic;

namespace Server.MirDatabase
{
    /// <summary>
    /// 原始传奇技能书映射（Tools 构建期从 1config.item 导出，ExcelConfig/SkillBookInfo.json）：
    /// Index=物品 id；SkillId=原始技能 id（对应 OriginSkillTable.id）；
    /// TargetLevel=原版目标等级（1=1级书激活，4/5/6/7=升级书）；
    /// NeedLevel/Career/SubType=使用门槛（col24/col52/col21）。
    /// </summary>
    public class SkillBookInfoRunItem
    {
        public SkillBookInfoTable Info { get; set; } = new SkillBookInfoTable();
        public int Index
        {
            get { return Info.Index; }
            set { Info.Index = value; }
        }
        public string Name
        {
            get { return Info.Name; }
            set { Info.Name = value; }
        }
        public int SkillId
        {
            get { return Info.SkillId; }
            set { Info.SkillId = value; }
        }
        public int TargetLevel
        {
            get { return Info.TargetLevel; }
            set { Info.TargetLevel = value; }
        }
        public int NeedLevel
        {
            get { return Info.NeedLevel; }
            set { Info.NeedLevel = value; }
        }
        public int Career
        {
            get { return Info.Career; }
            set { Info.Career = value; }
        }
        public int SubType
        {
            get { return Info.SubType; }
            set { Info.SubType = value; }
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
