using System;
using Server.MirEnvir;
using S = ServerPackets;

namespace Server.MirDatabase
{
    // 运行期技能对象：外层直接持有原始传奇 5config.skill 记录（OriginSkillTable），
    // 等级/熟练度/存档/发包保存在本类；数值按需直接读 2config.skills_condition 当前等级记录。
    public class MagicInfoRunItem
    {
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        public Spell Spell;
        public OriginSkillTable Info;

        // MaxLevel=技能书决定的等级上限，Level=当前实际等级（0 起，靠熟练度提升）。
        public byte Level, MaxLevel, Key;
        public ushort Experience;
        public bool IsTempSpell;
        public long CastTime;

        // 是否已学会：MaxLevel>0 表示技能书/自动学会已解锁；Level 是 0 起的当前等级，不能用来判断。
        public bool IsLearned()
        {
            return MaxLevel > 0;
        }

        /// <summary>
        /// 当前技能等级（Level 从 0 起）对应的原始传奇 skills_condition 记录（level 从 1 起）。
        /// 没有记录的技能（canup=0 或配置缺失）返回 null。
        /// </summary>
        public OriginSkillConditionTable GetCondition(int level)
        {
            return OriginSkillData.GetConditionByRuntimeLevel(Info, level);
        }

        private OriginSkillTable GetMagicInfo(Spell spell)
        {
            for (int i = 0; i < Envir.MagicInfoList.Count; i++)
            {
                OriginSkillTable info = Envir.MagicInfoList[i];
                if (OriginSkillData.GetSpell(info) != spell)
                {
                    continue;
                }
                return info;
            }
            return null;
        }

        public MagicInfoRunItem(Spell spell)
        {
            Spell = spell;
            Info = GetMagicInfo(Spell);
        }

        public MagicInfoRunItem(BinaryReader reader, int version, int customVersion)
        {
            Spell = (Spell)reader.ReadInt32();
            Info = GetMagicInfo(Spell);

            Level = reader.ReadByte();
            Key = reader.ReadByte();
            Experience = reader.ReadUInt16();

            if (version < 15)
            {
                return;
            }
            IsTempSpell = reader.ReadBoolean();

            if (version < 65)
            {
                return;
            }
            CastTime = reader.ReadInt64();

            // 122: 新增 MaxLevel。旧档的 Level 原本存的是技能书等级，直接迁移过来。
            MaxLevel = version > 121 ? reader.ReadByte() : Level;
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write((int)Spell);

            writer.Write(Level);
            writer.Write(Key);
            writer.Write(Experience);
            writer.Write(IsTempSpell);
            writer.Write(CastTime);
            writer.Write(MaxLevel);
        }

        public Packet GetInfo(bool hero)
        {
            return new S.NewMagic
            {
                Magic = CreateClientMagic(),
                Hero = hero
            };
        }

        public ClientMagic CreateClientMagic()
        {
            if (Info == null)
            {
                throw new InvalidOperationException($"[技能 {Spell}] 原始 5config.skill 中没有对应记录，无法下发技能包");
            }

            OriginSkillConditionTable c = GetCondition(Level);
            return new ClientMagic
            {
                Name = Info.name,
                Spell = Spell,
                BaseCost = c == null ? (byte)0 : (byte)Math.Clamp(c.mpCost, 0, byte.MaxValue),
                LevelCost = 0,
                Icon = 0,
                Level1 = (byte)Math.Clamp(OriginSkillData.GetNeedLevelValue(Info, 1), 0, byte.MaxValue),
                Level2 = (byte)Math.Clamp(OriginSkillData.GetNeedLevelValue(Info, 2), 0, byte.MaxValue),
                Level3 = (byte)Math.Clamp(OriginSkillData.GetNeedLevelValue(Info, 3), 0, byte.MaxValue),
                Level4 = (byte)Math.Clamp(OriginSkillData.GetNeedLevelValue(Info, 4), 0, byte.MaxValue),
                Level5 = (byte)Math.Clamp(OriginSkillData.GetNeedLevelValue(Info, 5), 0, byte.MaxValue),
                Level6 = (byte)Math.Clamp(OriginSkillData.GetNeedLevelValue(Info, 6), 0, byte.MaxValue),
                Level7 = (byte)Math.Clamp(OriginSkillData.GetNeedLevelValue(Info, 7), 0, byte.MaxValue),
                Level8 = (byte)Math.Clamp(OriginSkillData.GetNeedLevelValue(Info, 8), 0, byte.MaxValue),
                Need1 = (ushort)Math.Clamp(OriginSkillData.GetNeedExpValue(Info, 1), 0, ushort.MaxValue),
                Need2 = (ushort)Math.Clamp(OriginSkillData.GetNeedExpValue(Info, 2), 0, ushort.MaxValue),
                Need3 = (ushort)Math.Clamp(OriginSkillData.GetNeedExpValue(Info, 3), 0, ushort.MaxValue),
                Need4 = (ushort)Math.Clamp(OriginSkillData.GetNeedExpValue(Info, 4), 0, ushort.MaxValue),
                Need5 = (ushort)Math.Clamp(OriginSkillData.GetNeedExpValue(Info, 5), 0, ushort.MaxValue),
                Need6 = (ushort)Math.Clamp(OriginSkillData.GetNeedExpValue(Info, 6), 0, ushort.MaxValue),
                Need7 = (ushort)Math.Clamp(OriginSkillData.GetNeedExpValue(Info, 7), 0, ushort.MaxValue),
                Need8 = (ushort)Math.Clamp(OriginSkillData.GetNeedExpValue(Info, 8), 0, ushort.MaxValue),
                Level = Level,
                MaxLevel = MaxLevel,
                Key = Key,
                Experience = Experience,
                IsTempSpell = IsTempSpell,
                Delay = GetDelay(),
                Range = OriginSkillData.GetRange(Info),
                CastTime = CastTime - Envir.Time,
                OriginIcon = Info.icon,
                OriginIndex = Info.index,
                Show = OriginSkillData.GetShow(Info),
                TipStats = BuildTipStats(),
                TargetType = (byte)Info.targetType,
                // 需目标由 releaseType==1 决定；targetType 对召唤/火符都是1，不能用作判据。
                NeedTarget = Info.releaseType == 1,
                EffectIds = OriginSkillData.GetEffectIds(Info),
                // 原始传奇公共CD标记：客户端放技能时据此触发 850ms 全局锁。
                CommonCd = (byte)Info.commonCd
            };
        }

        // 在原始传奇 show 正文之外追加 CD/魔法/属性，顺序：CD时间 → 消耗魔法 → 属性。
        private string BuildTipStats()
        {
            int cost = GetMpCost();
            long delay = GetDelay();
            string text = "CD时间：" + (delay / 1000f).ToString("0.##") + "秒\n消耗魔法：" + cost + "点";
            string attributes = Envir.SkillTips.GetAttributes(OriginSkillData.GetSkillId(Info), Level);
            if (!string.IsNullOrEmpty(attributes))
            {
                text += "\n属性：" + attributes;
            }

            return text;
        }

        /// <summary>当前等级 MP 消耗：原始 2config.skills_condition[skill][level].mpCost。</summary>
        public int GetMpCost()
        {
            OriginSkillConditionTable c = GetCondition(Level);
            return c == null ? 0 : c.mpCost;
        }

        public int GetDamage(int DamageBase)
        {
            return (int)((DamageBase + GetPower()) * GetMultiplier());
        }

        /// <summary>当前等级伤害倍率：原始 rate（万分比，10000=1.0倍）；rate 为 0 时回落到 param 首段（同为万分比）。</summary>
        public float GetMultiplier()
        {
            OriginSkillConditionTable c = GetCondition(Level);
            if (c == null)
            {
                return 1f;
            }

            if (c.rate > 0)
            {
                return c.rate / 10000f;
            }

            // 开天斩/逐日剑法/地狱火/疾光电影等技能 rate=0，倍率写在 param 首段
            // （如 "15000#15000#16500..."=1.5 倍）。只读 rate 会让这些技能退化成裸普攻伤害。
            if (!string.IsNullOrEmpty(c.param))
            {
                string first = c.param.Split('#')[0];
                if (int.TryParse(first, out int p) && p > 0)
                {
                    return p / 10000f;
                }
            }

            return 1f;
        }

        /// <summary>当前等级固定附加伤害：原始 extraHurt。</summary>
        public int GetPower()
        {
            OriginSkillConditionTable c = GetCondition(Level);
            return c == null ? 0 : c.extraHurt;
        }

        public int GetPower(int power)
        {
            OriginSkillConditionTable c = GetCondition(Level);
            if (c == null)
            {
                return 0;
            }

            return (int)Math.Round(power / 4F * (Level + 1) + c.extraHurt);
        }

        /// <summary>当前等级冷却：原始 cdTime，无等级记录时取 5config.skill.cdTime。</summary>
        public long GetDelay()
        {
            OriginSkillConditionTable c = GetCondition(Level);
            return c != null ? c.cdTime : Info.cdTime;
        }

        /// <summary>升到下一级所需熟练度：原始 skilled（如 "200"/"1000"，取 & 前数字）；没有记录则锁住等级。</summary>
        public ushort GetNeedExp(int level)
        {
            int need = OriginSkillData.GetNeedExpValue(Info, level + 1);
            return need > 0 && need <= ushort.MaxValue ? (ushort)need : ushort.MaxValue;
        }

        /// <summary>升到下一级所需玩家等级：原始 condition（10000+等级）。</summary>
        public byte GetNeedLevel(int level)
        {
            int need = OriginSkillData.GetNeedLevelValue(Info, level + 1);
            return (byte)Math.Clamp(need, 0, byte.MaxValue);
        }
    }
}
