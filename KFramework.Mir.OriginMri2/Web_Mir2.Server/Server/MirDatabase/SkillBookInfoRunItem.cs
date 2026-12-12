using Web_Mir2.Shared;
using System;
using System.Collections.Generic;

namespace Server.MirDatabase
{
    /// <summary>
    /// 原始传奇技能书映射：运行时直接从 1config.item + 2config.skills_condition 派生，不再有 SkillBookInfo.json。
    /// 判定口径与原始传奇 JS 一致：col42 描述含“激活技能”、col22="技能id" 或 "技能id#目标等级"。
    ///   Index=物品 id（col0）；SkillId=col22 的技能 id（对应 OriginSkillTable.id）；
    ///   MaxLevel=使用这本书后技能能达到的最高等级（runtime Level，0 起）：
    ///     激活书(col21=64) = 纯靠熟练度能练到的上限（skills_condition 第一个带 '&amp;技能书' 的档位 - 1）；
    ///     4/5/6/7 级书(col21=216) = col22 的目标等级 - 1；
    ///   NeedUserLevel=col24，Career=col52，SubType=col21。
    /// </summary>
    public class SkillBookInfoRunItem
    {
        public int Index { get; private set; }
        public string Name { get; private set; } = "";
        public int SkillId { get; private set; }

        /// <summary>使用这本书后技能能达到的最高等级（runtime Level，0 起）。</summary>
        public int MaxLevel { get; private set; }

        /// <summary>原版 log 里使用技能书时的等级门槛是 col24。</summary>
        public int NeedUserLevel { get; private set; }
        public int Career { get; private set; }

        /// <summary>col21：64 是激活书（学完 0 级起步），216 是升级书（直接提到 MaxLevel）。</summary>
        public int SubType { get; private set; }

        public bool IsActivationBook
        {
            get { return SubType == 64; }
        }

        private static Dictionary<int, SkillBookInfoRunItem> _byIndex;

        /// <summary>按物品 id 查表。</summary>
        public static SkillBookInfoRunItem Find(int itemIndex)
        {
            if (_byIndex != null) return _byIndex.TryGetValue(itemIndex, out var info) ? info : null;
            return null;
        }

        /// <summary>从原始传奇 1config.item + 2config.skills_condition 建立物品 id 索引。</summary>
        public static void BuildIndex(OriginMir2Config1 cfg1, OriginMir2Config2 cfg2)
        {
            if (cfg1?.item == null)
            {
                throw new InvalidOperationException("[技能书] 原始传奇 1config.item 未加载");
            }

            var byIndex = new Dictionary<int, SkillBookInfoRunItem>();
            foreach (KeyValuePair<string, OriginItemTable> kv in cfg1.item)
            {
                OriginItemTable item = kv.Value;
                if (item == null || string.IsNullOrEmpty(item.Description))
                {
                    continue;
                }
                // 原始传奇 JS：提示串（col42）含“激活技能”的才是技能书，其余同 subType 道具不是。
                if (item.Description.IndexOf("激活技能", StringComparison.Ordinal) < 0)
                {
                    continue;
                }
                if (string.IsNullOrEmpty(item.UseParam))
                {
                    continue;
                }

                string[] parts = item.UseParam.Split('#');
                if (!int.TryParse(parts[0], out int skillId) || skillId <= 0)
                {
                    continue;
                }

                int targetLevel = parts.Length > 1 && int.TryParse(parts[1], out int level) ? level : 1;
                int maxLevel = targetLevel > 1 ? targetLevel - 1 : GetActivationCapLevel(cfg2, skillId);

                var book = new SkillBookInfoRunItem
                {
                    Index = item.Id,
                    Name = item.Name ?? "",
                    SkillId = skillId,
                    MaxLevel = maxLevel,
                    NeedUserLevel = item.RequiredLevel ?? 0,
                    Career = item.Career ?? 0,
                    SubType = item.SubType,
                };

                if (book.Index > 0 && !byIndex.ContainsKey(book.Index))
                {
                    byIndex[book.Index] = book;
                }
            }

            _byIndex = byIndex;
        }

        /// <summary>
        /// 激活书能让纯熟练度练到的最高 runtime 等级（0 起）：
        /// skills_condition 里第一个 skilled 带 '&amp;技能书' 的档位之前的所有档位。
        /// 与原始传奇 JS 一致——该档位起必须吃对应等级的书才能继续升级。
        /// </summary>
        private static int GetActivationCapLevel(OriginMir2Config2 cfg2, int skillId)
        {
            if (cfg2?.skills_condition == null)
            {
                return 1;
            }
            if (!cfg2.skills_condition.TryGetValue(skillId.ToString(), out var levels) || levels == null)
            {
                return 1;
            }

            int cap = 1;
            for (int level = 1; level <= 8; level++)
            {
                if (!levels.TryGetValue(level.ToString(), out OriginSkillConditionTable cond) || cond == null)
                {
                    break;
                }
                string skilled = cond.skilled ?? "";
                if (skilled.IndexOf('&') >= 0)
                {
                    return Math.Max(0, level - 1);
                }
                cap = level;
            }
            return cap;
        }
    }
}
