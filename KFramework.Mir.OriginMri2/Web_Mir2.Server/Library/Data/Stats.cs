using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using Web_Mir2.Shared.Protocol;

namespace Web_Mir2.Shared
{
    // 运行期属性集合：本实现由服务端工程本地编译，共享工程只保留配置键 Stat。
    public sealed class Stats : IEquatable<Stats>
    {
        [JsonIgnore]
        public PStats ProtoPStats;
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

        public Stats(BinaryReader reader, int version = int.MaxValue, int customVersion = int.MaxValue)
        {
            int count = reader.ReadInt32();

            for (int i = 0; i < count; i++)
            {
                Values[(Stat)reader.ReadByte()] = reader.ReadInt32();
            }
        }

        public static Stats New(Stats stats = null)
        {
            if (stats != null)
            {
                return new Stats().Add(stats);
            }
            return new Stats();
        }

        public Stats Add(Stats stats)
        {
            foreach (KeyValuePair<Stat, int> pair in stats.Values)
            {
                this[pair.Key] += pair.Value;
            }
            return this;
        }

        public Stats Add(Dictionary<int, int> stats)
        {
            if (stats == null) return this;
            foreach (var pair in stats)
            {
                this[(Stat)pair.Key] += pair.Value;
            }
            return this;
        }

        public static Stats FromConfig(Dictionary<int, int> stats)
        {
            return new Stats().Add(stats);
        }

        public Stats Add(PStats stats)
        {
            foreach (KeyValuePair<int, int> pair in stats.Values)
            {
                this[(Stat)pair.Key] += pair.Value;
            }
            return this;
        }

        public static Stats FromProto(PStats stats)
        {
            return Stats.New().Add(stats);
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

    public enum StatFormula : byte // 属性加成公式：决定加成按哪种基数计算
    {
        Health, // 按最大生命 HP 的百分比计算

        Mana, // 按最大魔法 MP 的百分比计算

        Stat // 按属性当前值的百分比计算
    }
}
