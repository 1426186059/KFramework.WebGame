using Web_Mir2.Shared;
using Web_Mir2.Shared;
using System;
using System.Collections.Generic;

namespace Server.MirEnvir
{
    /// <summary>
    /// 原始传奇技能数据的统一只读入口。字段全部直接取 5config.skill / 2config.skills_condition /
    /// 5config.skillEffects，不生成、不写回任何派生配置表。
    /// level 参数为原始等级（1 起）；runtimeLevel 为玩家技能等级（0 起，对应 condition 的 level+1）。
    /// </summary>
    public static class OriginSkillData
    {
        private const int LegacySpellMax = 255;
        private const int OriginIdOffset = 1000000;

        private static readonly int[] EmptyEffects = new int[0];
        private static Dictionary<int, int[]> _effects = new Dictionary<int, int[]>();

        private static Envir Envir
        {
            get { return Envir.Main; }
        }

        /// <summary>原始技能 id（5config.skill.id）。</summary>
        public static int GetSkillId(OriginSkillTable info)
        {
            if (info == null)
            {
                throw new InvalidOperationException("[技能] 原始技能记录为空，无法读取 id");
            }

            return (int)info.id;
        }

        /// <summary>
        /// 技能在协议/存档中的 Spell 键：原始 id 原样使用，只有落在旧枚举值域(1..255)的 3 条加偏移，
        /// 与历史存档和客户端约定保持一致。这里是键避让，不是技能数值转换。
        /// </summary>
        public static Spell GetSpell(OriginSkillTable info)
        {
            int id = GetSkillId(info);
            if (id > 0 && id <= LegacySpellMax)
            {
                return (Spell)(OriginIdOffset + id);
            }

            return (Spell)id;
        }

        /// <summary>按原始等级（1 起）取 skills_condition；无记录返回 null（canup=0 的技能本来就没有高等级记录）。</summary>
        public static OriginSkillConditionTable GetCondition(OriginSkillTable info, int level)
        {
            int id = GetSkillId(info);
            if (id <= 0)
            {
                return null;
            }

            OriginMir2Config2 cfg = Envir.OriginConfig2;
            if (cfg == null)
            {
                throw new InvalidOperationException($"[技能 {id}] 2config.skills_condition 未加载");
            }

            if (!cfg.skills_condition.TryGetValue(id.ToString(), out Dictionary<string, OriginSkillConditionTable> levels))
            {
                return null;
            }

            return levels.TryGetValue(level.ToString(), out OriginSkillConditionTable c) ? c : null;
        }

        /// <summary>按玩家技能等级（0 起）取对应的原始等级记录。</summary>
        public static OriginSkillConditionTable GetConditionByRuntimeLevel(OriginSkillTable info, int runtimeLevel)
        {
            return GetCondition(info, runtimeLevel + 1);
        }

        /// <summary>
        /// 读当前技能等级 buffers 首项指向的 5config.buff.totalTime（毫秒）。
        /// 魔法盾持续时间由原版 buff 表决定，不能用地雷/紫电那种“由 MP 估算威力”的值。
        /// </summary>
        public static int GetBuffTotalTimeMs(OriginSkillTable info, int runtimeLevel)
        {
            int skillId = GetSkillId(info);
            OriginSkillConditionTable cond = GetConditionByRuntimeLevel(info, runtimeLevel);
            if (cond == null || string.IsNullOrEmpty(cond.buffers))
            {
                throw new InvalidOperationException($"[技能 {skillId}] skills_condition 未配置 buffers，无法读取 buff 持续时间");
            }

            string first = cond.buffers.Split('#')[0];
            if (!int.TryParse(first, out int buffId))
            {
                throw new InvalidOperationException($"[技能 {skillId}] buffers 首项不是合法 buff id：{first}");
            }

            OriginMir2Config5 cfg5 = Envir.OriginConfig5;
            if (cfg5 == null)
            {
                throw new InvalidOperationException($"[技能 {skillId}] 5config 未加载，无法读取 buff {buffId}");
            }

            if (!cfg5.buff.TryGetValue(buffId.ToString(), out OriginBuffTable buff))
            {
                throw new InvalidOperationException($"[技能 {skillId}] 5config.buff 缺少 {buffId}");
            }

            if (buff.totalTime <= 0)
            {
                throw new InvalidOperationException($"[技能 {skillId}] buff {buffId} 缺少合法 totalTime");
            }

            return buff.totalTime;
        }

        /// <summary>
        /// 取技能当前等级附加的"眩晕 buff"持续时间(ms)：
        /// skills_condition[skill][level].buffers 首项（如 90020501）的 extraParam 末段是眩晕 buff id
        /// （狂雷紫电 Lv1 = "800#800#3000#28#124" → 124），再读 5config.buff[眩晕 id].totalTime。
        /// 全程按配置反查，不硬编码 buff id；缺失/非法直接抛异常，不静默兜底。
        /// </summary>
        public static int GetStunDurationMs(OriginSkillTable info, int runtimeLevel)
        {
            int skillId = GetSkillId(info);
            OriginSkillConditionTable cond = GetConditionByRuntimeLevel(info, runtimeLevel);
            if (cond == null || string.IsNullOrEmpty(cond.buffers))
            {
                throw new InvalidOperationException($"[技能 {skillId}] skills_condition 未配置 buffers，无法读取眩晕时长");
            }

            string mainBuffIdText = cond.buffers.Split('#')[0];
            if (!int.TryParse(mainBuffIdText, out int mainBuffId))
            {
                throw new InvalidOperationException($"[技能 {skillId}] buffers 首项不是合法 buff id：{mainBuffIdText}");
            }

            OriginMir2Config5 cfg5 = Envir.OriginConfig5;
            if (cfg5 == null)
            {
                throw new InvalidOperationException($"[技能 {skillId}] 5config 未加载，无法读取 buff {mainBuffId}");
            }

            if (!cfg5.buff.TryGetValue(mainBuffId.ToString(), out OriginBuffTable mainBuff))
            {
                throw new InvalidOperationException($"[技能 {skillId}] 5config.buff 缺少 {mainBuffId}");
            }

            string[] extra = (mainBuff.extraParam ?? "").Split('#');
            string stunBuffIdText = extra[extra.Length - 1];
            if (!int.TryParse(stunBuffIdText, out int stunBuffId) || stunBuffId <= 0)
            {
                throw new InvalidOperationException(
                    $"[技能 {skillId}] buff {mainBuffId} 的 extraParam 末段不是合法眩晕 buff id：{stunBuffIdText}");
            }

            if (!cfg5.buff.TryGetValue(stunBuffId.ToString(), out OriginBuffTable stunBuff))
            {
                throw new InvalidOperationException($"[技能 {skillId}] 5config.buff 缺少眩晕 buff {stunBuffId}");
            }

            if (stunBuff.totalTime <= 0)
            {
                throw new InvalidOperationException($"[技能 {skillId}] 眩晕 buff {stunBuffId} 缺少合法 totalTime");
            }

            return stunBuff.totalTime;
        }

        /// <summary>原始 skilled（如 "200"、"5000&12012#1"），取 & 前的技能点门槛。</summary>
        public static int GetNeedExpValue(OriginSkillTable info, int level)
        {
            OriginSkillConditionTable c = GetCondition(info, level);
            if (c == null || string.IsNullOrEmpty(c.skilled))
            {
                return 0;
            }

            string s = c.skilled;
            int amp = s.IndexOf('&');
            if (amp >= 0)
            {
                s = s[..amp];
            }

            return int.TryParse(s, out int n) ? n : 0;
        }

        /// <summary>原始 condition（10000+N = N 级可学），返回玩家等级门槛。</summary>
        public static int GetNeedLevelValue(OriginSkillTable info, int level)
        {
            OriginSkillConditionTable c = GetCondition(info, level);
            if (c == null || string.IsNullOrEmpty(c.condition))
            {
                return 0;
            }

            if (!int.TryParse(c.condition, out int v))
            {
                return 0;
            }

            return v >= 10000 ? v - 10000 : v;
        }

        /// <summary>
        /// 可升级级数 = 原始条件表中连续存在熟练度门槛的等级数（协议支持 1~8 级）。
        /// 原始 2config 实际最多配到 7 级 skilled，第 8 级为空表示封顶；没有门槛的技能返回 1。
        /// </summary>
        public static byte GetMaxLevel(OriginSkillTable info)
        {
            byte max = 1;
            for (int level = 1; level <= 8; level++)
            {
                if (GetNeedExpValue(info, level) <= 0)
                {
                    break;
                }

                max = (byte)level;
            }

            return max;
        }

        /// <summary>
        /// 1 级技能书（激活书）学完后的可训练上限（runtime Level，0 起）。
        /// 原始 skills_condition 里从某一级起 skilled 变成 "5000&amp;11042#1" 这种"熟练度+技能书"，
        /// 这一级之前才能纯靠熟练度往上升。半月弯刀 1~3 级是纯熟练度(200/1000/2000)、4 级起要 4 级书，
        /// 所以激活后 0 级起步、靠熟练度练到 3 级；再往上必须用 4/5/6/7 级技能书。
        /// </summary>
        public static byte GetBookCapLevel(OriginSkillTable info)
        {
            byte cap = 1;
            for (int level = 1; level <= 8; level++)
            {
                OriginSkillConditionTable c = GetCondition(info, level);
                if (c == null)
                {
                    break;
                }

                if (!string.IsNullOrEmpty(c.skilled) && c.skilled.IndexOf('&') >= 0)
                {
                    return (byte)Math.Max(0, level - 1);
                }

                cap = (byte)level;
            }

            return cap;
        }

        /// <summary>原始 skills_condition[id][1].cost 非空 = 需要 1 级技能书激活。</summary>
        public static bool NeedsBook(OriginSkillTable info)
        {
            OriginSkillConditionTable c = GetCondition(info, 1);
            return c != null && !string.IsNullOrEmpty(c.cost);
        }

        /// <summary>原始 releaseDis 直接作为施法距离（0 = 不限距离）。</summary>
        public static byte GetRange(OriginSkillTable info)
        {
            return (byte)Math.Clamp(info.releaseDis, 0, byte.MaxValue);
        }

        /// <summary>飘血 id：原始 piaozi 是字符串数字（如 "26"）。</summary>
        public static int GetPiaozi(OriginSkillTable info)
        {
            return int.TryParse(info.piaozi, out int id) ? id : 0;
        }

        /// <summary>技能面板正文：原始 Lv1 show，缺失时回落同一原始表的 tips1。</summary>
        public static string GetShow(OriginSkillTable info)
        {
            OriginSkillConditionTable c = GetCondition(info, 1);
            if (c != null && !string.IsNullOrEmpty(c.show))
            {
                return c.show;
            }

            return info.tips1;
        }

        /// <summary>从 5config.skillEffects 建立 skillId → 特效模型 id 的只读索引（key = skillId 或 skillId*100+level）。</summary>
        public static void BuildEffectIndex(OriginMir2Config5 cfg5)
        {
            _effects = new Dictionary<int, int[]>();
            if (cfg5 == null || cfg5.skillEffects == null || cfg5.skill == null)
            {
                return;
            }

            Dictionary<int, HashSet<int>> bySkill = new Dictionary<int, HashSet<int>>();
            foreach (KeyValuePair<string, List<OriginSkillEffectTable>> kv in cfg5.skillEffects)
            {
                if (!int.TryParse(kv.Key, out int key) || kv.Value == null)
                {
                    continue;
                }

                int skillId = key;
                if (!cfg5.skill.ContainsKey(key.ToString()))
                {
                    skillId = key / 100;
                }

                if (!cfg5.skill.ContainsKey(skillId.ToString()))
                {
                    continue;
                }

                if (!bySkill.TryGetValue(skillId, out HashSet<int> ids))
                {
                    ids = new HashSet<int>();
                    bySkill[skillId] = ids;
                }

                foreach (OriginSkillEffectTable eff in kv.Value)
                {
                    if (eff != null && eff.effect > 0)
                    {
                        ids.Add(eff.effect);
                    }
                }
            }

            foreach (KeyValuePair<int, HashSet<int>> kv in bySkill)
            {
                if (kv.Value.Count > 0)
                {
                    _effects[kv.Key] = new List<int>(kv.Value).ToArray();
                }
            }
        }

        /// <summary>技能归属特效（5config.skillEffects），无归属返回空数组。</summary>
        public static int[] GetEffectIds(OriginSkillTable info)
        {
            int id = GetSkillId(info);
            return _effects.TryGetValue(id, out int[] ids) ? ids : EmptyEffects;
        }
    }
}
