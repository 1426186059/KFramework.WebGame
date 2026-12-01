using System;
using System.Collections.Generic;
using System.Linq;

namespace Web_Mir2.Shared
{
    // 配置表 DTO 共用的属性集合：静态数据本身，不含服务端 Envir/存档逻辑。
    public sealed class Stats : IEquatable<Stats>
    {
        public SortedDictionary<Stat, int> Values { get; set; } = new SortedDictionary<Stat, int>();

        public int Count
        {
            get { return Values.Sum(pair => Math.Abs(pair.Value)); }
        }

        public int this[Stat stat]
        {
            get
            {
                return !Values.TryGetValue(stat, out int result) ? 0 : result;
            }
            set
            {
                if (value == 0)
                {
                    if (Values.ContainsKey(stat))
                    {
                        Values.Remove(stat);
                    }

                    return;
                }

                Values[stat] = value;
            }
        }

        public Stats()
        {
        }

        public Stats(Stats stats)
        {
            foreach (KeyValuePair<Stat, int> pair in stats.Values)
            {
                this[pair.Key] += pair.Value;
            }
        }

        public Stats(BinaryReader reader, int version = int.MaxValue, int customVersion = int.MaxValue)
        {
            int count = reader.ReadInt32();

            for (int i = 0; i < count; i++)
            {
                Values[(Stat)reader.ReadByte()] = reader.ReadInt32();
            }
        }

        public void Add(Stats stats)
        {
            foreach (KeyValuePair<Stat, int> pair in stats.Values)
            {
                this[pair.Key] += pair.Value;
            }
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Values.Count);

            foreach (KeyValuePair<Stat, int> pair in Values)
            {
                writer.Write((byte)pair.Key);
                writer.Write(pair.Value);
            }
        }

        public void Clear()
        {
            Values.Clear();
        }

        public bool Equals(Stats other)
        {
            if (Values.Count != other.Values.Count)
            {
                return false;
            }

            foreach (KeyValuePair<Stat, int> value in Values)
            {
                if (other[value.Key] != value.Value)
                {
                    return false;
                }
            }

            return true;
        }
    }

    public enum StatFormula : byte
    {
        Health,
        Mana,
        Stat
    }

    public enum Stat : byte
    {
        MinAC = 0,
        MaxAC = 1,
        MinMAC = 2,
        MaxMAC = 3,
        MinDC = 4,
        MaxDC = 5,
        MinMC = 6,
        MaxMC = 7,
        MinSC = 8,
        MaxSC = 9,
        Accuracy = 10,
        Agility = 11,
        HP = 12,
        MP = 13,
        AttackSpeed = 14,
        Luck = 15,
        Reflect = 19,
        Strong = 20,
        Holy = 21,
        Freezing = 22,
        PoisonAttack = 23,
        MagicResist = 30,
        PoisonResist = 31,
        HealthRecovery = 32,
        SpellRecovery = 33,
        PoisonRecovery = 34,
        CriticalRate = 35,
        CriticalDamage = 36,
        MaxACRatePercent = 40,
        MaxMACRatePercent = 41,
        MaxDCRatePercent = 42,
        MaxMCRatePercent = 43,
        MaxSCRatePercent = 44,
        AttackSpeedRatePercent = 45,
        HPRatePercent = 46,
        MPRatePercent = 47,
        HPDrainRatePercent = 48,
        ExpRatePercent = 100,
        ItemDropRatePercent = 101,
        GoldDropRatePercent = 102,
        MineRatePercent = 103,
        GemRatePercent = 104,
        FishRatePercent = 105,
        CraftRatePercent = 106,
        SkillGainMultiplier = 107,
        AttackBonus = 108,
        LoverExpRatePercent = 120,
        MentorDamageRatePercent = 121,
        MentorExpRatePercent = 123,
        DamageReductionPercent = 124,
        EnergyShieldPercent = 125,
        EnergyShieldHPGain = 126,
        ManaPenaltyPercent = 127,
        TeleportManaPenaltyPercent = 128,
        Unknown = 255
    }

    // 物品随机属性模板（原 Library/Data/ItemData.cs 的纯数据部分，构造逻辑留服务端）。
    public sealed class RandomItemStat
    {
        public byte MaxDuraChance { get; set; }
        public byte MaxDuraStatChance { get; set; }
        public byte MaxDuraMaxStat { get; set; }
        public byte MaxAcChance { get; set; }
        public byte MaxAcStatChance { get; set; }
        public byte MaxAcMaxStat { get; set; }
        public byte MaxMacChance { get; set; }
        public byte MaxMacStatChance { get; set; }
        public byte MaxMacMaxStat { get; set; }
        public byte MaxDcChance { get; set; }
        public byte MaxDcStatChance { get; set; }
        public byte MaxDcMaxStat { get; set; }
        public byte MaxMcChance { get; set; }
        public byte MaxMcStatChance { get; set; }
        public byte MaxMcMaxStat { get; set; }
        public byte MaxScChance { get; set; }
        public byte MaxScStatChance { get; set; }
        public byte MaxScMaxStat { get; set; }
        public byte AccuracyChance { get; set; }
        public byte AccuracyStatChance { get; set; }
        public byte AccuracyMaxStat { get; set; }
        public byte AgilityChance { get; set; }
        public byte AgilityStatChance { get; set; }
        public byte AgilityMaxStat { get; set; }
        public byte HpChance { get; set; }
        public byte HpStatChance { get; set; }
        public byte HpMaxStat { get; set; }
        public byte MpChance { get; set; }
        public byte MpStatChance { get; set; }
        public byte MpMaxStat { get; set; }
        public byte StrongChance { get; set; }
        public byte StrongStatChance { get; set; }
        public byte StrongMaxStat { get; set; }
        public byte MagicResistChance { get; set; }
        public byte MagicResistStatChance { get; set; }
        public byte MagicResistMaxStat { get; set; }
        public byte PoisonResistChance { get; set; }
        public byte PoisonResistStatChance { get; set; }
        public byte PoisonResistMaxStat { get; set; }
        public byte HpRecovChance { get; set; }
        public byte HpRecovStatChance { get; set; }
        public byte HpRecovMaxStat { get; set; }
        public byte MpRecovChance { get; set; }
        public byte MpRecovStatChance { get; set; }
        public byte MpRecovMaxStat { get; set; }
        public byte PoisonRecovChance { get; set; }
        public byte PoisonRecovStatChance { get; set; }
        public byte PoisonRecovMaxStat { get; set; }
        public byte CriticalRateChance { get; set; }
        public byte CriticalRateStatChance { get; set; }
        public byte CriticalRateMaxStat { get; set; }
        public byte CriticalDamageChance { get; set; }
        public byte CriticalDamageStatChance { get; set; }
        public byte CriticalDamageMaxStat { get; set; }
        public byte FreezeChance { get; set; }
        public byte FreezeStatChance { get; set; }
        public byte FreezeMaxStat { get; set; }
        public byte PoisonAttackChance { get; set; }
        public byte PoisonAttackStatChance { get; set; }
        public byte PoisonAttackMaxStat { get; set; }
        public byte AttackSpeedChance { get; set; }
        public byte AttackSpeedStatChance { get; set; }
        public byte AttackSpeedMaxStat { get; set; }
        public byte LuckChance { get; set; }
        public byte LuckStatChance { get; set; }
        public byte LuckMaxStat { get; set; }
        public byte CurseChance { get; set; }
        public byte SlotChance { get; set; }
        public byte SlotStatChance { get; set; }
        public byte SlotMaxStat { get; set; }
    }
}
