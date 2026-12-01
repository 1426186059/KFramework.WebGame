using Web_Mir2.Shared;
using System.Text.RegularExpressions;
using Server;
using Server.MirEnvir;

namespace Server.MirDatabase
{
    public class MonsterInfoRunItem
    {
        public MonsterInfoTable Info { get; set; } = new MonsterInfoTable();
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        protected static Envir EditEnvir
        {
            get { return Envir.Edit; }
        }

        protected static MessageQueue MessageQueue
        {
            get { return MessageQueue.Instance; }
        }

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

        public Monster Image { get; set; }
        public byte AI
        {
            get { return Info.AI; }
            set { Info.AI = value; }
        }
        public byte Effect
        {
            get { return Info.Effect; }
            set { Info.Effect = value; }
        }
        public byte ViewRange
        {
            get { return Info.ViewRange; }
            set { Info.ViewRange = value; }
        }
        public byte CoolEye
        {
            get { return Info.CoolEye; }
            set { Info.CoolEye = value; }
        }
        public ushort Level
        {
            get { return Info.Level; }
            set { Info.Level = value; }
        }

        public byte Light
        {
            get { return Info.Light; }
            set { Info.Light = value; }
        }

        public ushort AttackSpeed
        {
            get { return Info.AttackSpeed; }
            set { Info.AttackSpeed = value; }
        }
        public ushort MoveSpeed
        {
            get { return Info.MoveSpeed; }
            set { Info.MoveSpeed = value; }
        }
        // 怪物经验不存配置：由 MonsterObject.Experience 按等级公式统一计算（原始传奇配置无经验字段）。

        // 原始传奇怪物音效 id（4config.monster 的 walkaudio/attackaudio/dieaudio，对应 CDN audio/{id}.mp3）。
        // 为 0 表示该怪没有配置对应音效，客户端回退到通用音。
        public int WalkAudio
        {
            get { return Info.WalkAudio; }
            set { Info.WalkAudio = value; }
        }
        public int AttackAudio
        {
            get { return Info.AttackAudio; }
            set { Info.AttackAudio = value; }
        }
        public int DieAudio
        {
            get { return Info.DieAudio; }
            set { Info.DieAudio = value; }
        }

        public string DropPath
        {
            get { return Info.DropPath; }
            set { Info.DropPath = value; }
        }
        
        // 配置表里出现 DropSettings 字段（哪怕是空数组）就完全走配置表掉落；
        // 旧表没有该字段，反序列化后为 null，继续走 Drops/*.txt 脚本。
        public List<MonsterDropSetting> DropSettings { get; set; }
        public List<DropInfo> Drops { get; set; } = new List<DropInfo>();
        public bool CanTame
        {
            get { return Info.CanTame; }
            set { Info.CanTame = value; }
        }
        public bool CanPush
        {
            get { return Info.CanPush; }
            set { Info.CanPush = value; }
        }
        public bool AutoRev
        {
            get { return Info.AutoRev; }
            set { Info.AutoRev = value; }
        }
        public bool Undead
        {
            get { return Info.Undead; }
            set { Info.Undead = value; }
        }
        public bool CanRecall
        {
            get { return Info.CanRecall; }
            set { Info.CanRecall = value; }
        }
        public bool IsBoss
        {
            get { return Info.IsBoss; }
            set { Info.IsBoss = value; }
        }

        public bool HasSpawnScript
        {
            get { return Info.HasSpawnScript; }
            set { Info.HasSpawnScript = value; }
        }
        public bool HasDieScript
        {
            get { return Info.HasDieScript; }
            set { Info.HasDieScript = value; }
        }

        public Stats Stats
        {
            get { return Info.Stats; }
            set { Info.Stats = value; }
        }
        public MonsterInfoRunItem(MonsterInfoTable info)
        {
            Info = info ?? new MonsterInfoTable();

            // DropSettings 在 Table 里是静态配置数据；转成 RunItem 的运行期对象（绝不回写 Table）。
            if (Info.DropSettings != null)
            {
                DropSettings = Info.DropSettings.Select(s => new MonsterDropSetting
                {
                    Chance = s.Chance,
                    ItemIndex = s.ItemIndex,
                    Gold = s.Gold,
                    QuestRequired = s.QuestRequired,
                    Type = s.Type,
                    Random = s.Random,
                    First = s.First,
                    ItemIndexes = s.ItemIndexes ?? new List<int>()
                }).ToList();
            }
        }

        public MonsterInfoRunItem()
        {
            Stats = new Stats();
        }

        public MonsterInfoRunItem(BinaryReader reader)
        {
            Index = reader.ReadInt32();
            Name = reader.ReadString();

            Image = (Monster) reader.ReadUInt16();
            AI = reader.ReadByte();
            Effect = reader.ReadByte();

            if (Envir.LoadVersion < 62)
            {
                Level = (ushort)reader.ReadByte();
            }
            else
            {
                Level = reader.ReadUInt16();
            }

            ViewRange = reader.ReadByte();
            CoolEye = reader.ReadByte();

            if (Envir.LoadVersion > 84)
            {
                Stats = new Stats(reader);
            }

            if (Envir.LoadVersion <= 84)
            {
                Stats = new Stats();
                Stats[Stat.HP] = (int)reader.ReadUInt32(); //Monster form prevented greater than ushort, so this should never overflow.
            }

            if (Envir.LoadVersion < 62)
            {
                Stats[Stat.MinAC] = reader.ReadByte();
                Stats[Stat.MaxAC] = reader.ReadByte();
                Stats[Stat.MinMAC] = reader.ReadByte();
                Stats[Stat.MaxMAC] = reader.ReadByte();
                Stats[Stat.MinDC] = reader.ReadByte();
                Stats[Stat.MaxDC] = reader.ReadByte();
                Stats[Stat.MinMC] = reader.ReadByte();
                Stats[Stat.MaxMC] = reader.ReadByte();
                Stats[Stat.MinSC] = reader.ReadByte();
                Stats[Stat.MaxSC] = reader.ReadByte();
            }
            else
            {
                if (Envir.LoadVersion <= 84)
                {
                    Stats[Stat.MinAC] = reader.ReadUInt16();
                    Stats[Stat.MaxAC] = reader.ReadUInt16();
                    Stats[Stat.MinMAC] = reader.ReadUInt16();
                    Stats[Stat.MaxMAC] = reader.ReadUInt16();
                    Stats[Stat.MinDC] = reader.ReadUInt16();
                    Stats[Stat.MaxDC] = reader.ReadUInt16();
                    Stats[Stat.MinMC] = reader.ReadUInt16();
                    Stats[Stat.MaxMC] = reader.ReadUInt16();
                    Stats[Stat.MinSC] = reader.ReadUInt16();
                    Stats[Stat.MaxSC] = reader.ReadUInt16();
                }
            }

            if (Envir.LoadVersion <= 84)
            {
                Stats[Stat.Accuracy] = reader.ReadByte();
                Stats[Stat.Agility] = reader.ReadByte();
            }

            Light = reader.ReadByte();

            AttackSpeed = reader.ReadUInt16();
            MoveSpeed = reader.ReadUInt16();

            CanPush = reader.ReadBoolean();
            CanTame = reader.ReadBoolean();

            if (Envir.LoadVersion < 18) return;
            AutoRev = reader.ReadBoolean();
            Undead = reader.ReadBoolean();

            if (Envir.LoadVersion < 89) return;

            DropPath = reader.ReadString();

            if (Envir.LoadVersion >= 115)
            {
                CanRecall = reader.ReadBoolean();
            }

            if (Envir.LoadVersion >= 116)
            {
                IsBoss = reader.ReadBoolean();
            }
        }

        public string GameName
        {
            get { return Regex.Replace(Name, @"[\d-]", string.Empty); }
        }

        public ClientMonsterInfo ClientInformation
        {
            get
            {
                Stats tooltipStats = new Stats();
                tooltipStats[Stat.HP] = Stats[Stat.HP];
                tooltipStats[Stat.MinAC] = Stats[Stat.MinAC];
                tooltipStats[Stat.MaxAC] = Stats[Stat.MaxAC];
                tooltipStats[Stat.MinMAC] = Stats[Stat.MinMAC];
                tooltipStats[Stat.MaxMAC] = Stats[Stat.MaxMAC];
                tooltipStats[Stat.MinDC] = Stats[Stat.MinDC];
                tooltipStats[Stat.MaxDC] = Stats[Stat.MaxDC];
                tooltipStats[Stat.MinMC] = Stats[Stat.MinMC];
                tooltipStats[Stat.MaxMC] = Stats[Stat.MaxMC];
                tooltipStats[Stat.MinSC] = Stats[Stat.MinSC];
                tooltipStats[Stat.MaxSC] = Stats[Stat.MaxSC];

                return new ClientMonsterInfo
                {
                    Index = Index,
                    Name = Name,
                    GameName = GameName,
                    Image = Image,
                    AI = AI,
                    Effect = Effect,
                    ViewRange = ViewRange,
                    CoolEye = CoolEye,
                    Level = Level,
                    Light = Light,
                    AttackSpeed = AttackSpeed,
                    MoveSpeed = MoveSpeed,
                    CanTame = CanTame,
                    CanPush = CanPush,
                    AutoRev = AutoRev,
                    Undead = Undead,
                    Stats = tooltipStats
                };
            }
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(Name);

            writer.Write((ushort) Image);
            writer.Write(AI);
            writer.Write(Effect);
            writer.Write(Level);
            writer.Write(ViewRange);
            writer.Write(CoolEye);

            Stats.Save(writer);

            writer.Write(Light);

            writer.Write(AttackSpeed);
            writer.Write(MoveSpeed);

            writer.Write(CanPush);
            writer.Write(CanTame);
            writer.Write(AutoRev);
            writer.Write(Undead);

            writer.Write(DropPath);
            writer.Write(CanRecall);
            writer.Write(IsBoss);
        }

        public static void FromText(string text)
        {
            string[] data = text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (data.Length < 28) return; //28

            MonsterInfoRunItem info = new MonsterInfoRunItem {Name = data[0]};
            ushort image;
            if (!ushort.TryParse(data[1], out image)) return;
            info.Image = (Monster) image;

            if (!byte.TryParse(data[2], out byte ai)) return;
            if (!byte.TryParse(data[3], out byte effect)) return;
            if (!ushort.TryParse(data[4], out ushort level)) return;
            if (!byte.TryParse(data[5], out byte viewRange)) return;
            info.AI = ai;
            info.Effect = effect;
            info.Level = level;
            info.ViewRange = viewRange;

            //if (!int.TryParse(data[6], out info.HP)) return;

            //if (!ushort.TryParse(data[7], out info.MinAC)) return;
            //if (!ushort.TryParse(data[8], out info.MaxAC)) return;
            //if (!ushort.TryParse(data[9], out info.MinMAC)) return;
            //if (!ushort.TryParse(data[10], out info.MaxMAC)) return;
            //if (!ushort.TryParse(data[11], out info.MinDC)) return;
            //if (!ushort.TryParse(data[12], out info.MaxDC)) return;
            //if (!ushort.TryParse(data[13], out info.MinMC)) return;
            //if (!ushort.TryParse(data[14], out info.MaxMC)) return;
            //if (!ushort.TryParse(data[15], out info.MinSC)) return;
            //if (!ushort.TryParse(data[16], out info.MaxSC)) return;
            //if (!byte.TryParse(data[17], out info.Accuracy)) return;
            //if (!byte.TryParse(data[18], out info.Agility)) return;
            if (!byte.TryParse(data[19], out byte light)) return;
            info.Light = light;

            if (!ushort.TryParse(data[20], out ushort attackSpeed)) return;
            if (!ushort.TryParse(data[21], out ushort moveSpeed)) return;

            if (!bool.TryParse(data[23], out bool canTame)) return;
            if (!bool.TryParse(data[24], out bool canPush)) return;

            if (!bool.TryParse(data[25], out bool autoRev)) return;
            if (!bool.TryParse(data[26], out bool undead)) return;
            if (!byte.TryParse(data[27], out byte coolEye)) return;

            info.AttackSpeed = attackSpeed;
            info.MoveSpeed = moveSpeed;
            info.CanTame = canTame;
            info.CanPush = canPush;
            info.AutoRev = autoRev;
            info.Undead = undead;
            info.CoolEye = coolEye;

            //int count;

            //if (!int.TryParse(data[27], out count)) return;

            //if (28 + count * 3 > data.Length) return;

            info.Index = ++EditEnvir.MonsterIndex;
            EditEnvir.MonsterInfoList.Add(info);
        }
        public string ToText()
        {
            return "";// string.Format("{0},{1},{2},{3},{4},{5},{6},{7},{8},{9},{10},{11},{12},{13},{14},{15},{16},{17},{18},{19},{20},{21},{22},{23},{24},{25},{26},{27}", Name, (ushort)Image, AI, Effect, Level, ViewRange,
              //  HP, 
                //MinAC, MaxAC, MinMAC, MaxMAC, MinDC, MaxDC, MinMC, MaxMC, MinSC, MaxSC, 
               // Accuracy, Agility, Light, AttackSpeed, MoveSpeed, Experience, CanTame, CanPush, AutoRev, Undead, CoolEye);
        }

        public override string ToString()
        {
            return string.Format("{0}: {1}", Index, Name);
            //return string.Format("{0}", Name);
        }
    }

    public class DropRewardInfo
    {
        public List<ItemInfoRunItem> Items;
        public uint Gold;
    }

    public class GroupDropInfo : List<DropInfo>
    {
        public bool Random { get; set; }
        public bool First { get; set; }
    }

    // 怪物表内嵌掉落配置：Chance 为 1/N；ItemIndexes 非空时表示一组候选，
    // Random=true 从组内随机掉 1 件（对应旧脚本的 GROUP*）。
    public class MonsterDropSetting
    {
        public int Chance { get; set; } = 1;
        public int ItemIndex { get; set; }
        public uint Gold { get; set; }
        public bool QuestRequired { get; set; }
        public byte Type { get; set; }
        public bool Random { get; set; }
        public bool First { get; set; }
        public List<int> ItemIndexes { get; set; } = new List<int>();
    }

    public class DropInfo
    {
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        protected static MessageQueue MessageQueue
        {
            get { return MessageQueue.Instance; }
        }

        public int Chance { get; set; }
        public ItemInfoRunItem Item { get; set; }
        public uint Gold { get; set; }
        public GroupDropInfo GroupedDrop { get; set; }
        public byte Type { get; set; }
        public bool QuestRequired { get; set; }
        public static DropInfo FromSetting(MonsterDropSetting setting)
        {
            if (setting == null) return null;

            var info = new DropInfo
            {
                Chance = setting.Chance > 0 ? setting.Chance : 1,
                Gold = setting.Gold,
                QuestRequired = setting.QuestRequired,
                Type = setting.Type
            };

            if (setting.ItemIndex > 0)
            {
                info.Item = Envir.GetItemInfo(setting.ItemIndex);
                if (info.Item == null)
                {
                    MessageQueue.Enqueue($"Could not find Item(Index): {setting.ItemIndex}");
                    return null;
                }
            }

            if (setting.ItemIndexes != null && setting.ItemIndexes.Count > 0)
            {
                info.GroupedDrop = new GroupDropInfo { Random = setting.Random, First = setting.First };
                foreach (int index in setting.ItemIndexes)
                {
                    var item = Envir.GetItemInfo(index);
                    if (item == null)
                    {
                        MessageQueue.Enqueue($"Could not find Item(Index): {index}");
                        continue;
                    }
                    info.GroupedDrop.Add(new DropInfo { Chance = 1, Item = item });
                }
                if (info.GroupedDrop.Count == 0) info.GroupedDrop = null;
            }

            if (info.Item == null && info.Gold == 0 && info.GroupedDrop == null) return null;
            return info;
        }

        public static DropInfo FromLine(string s)
        {
            string[] parts = s.Split(new[] {' '}, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
            {
                return null;
            }

            DropInfo info = new DropInfo();

            if (!int.TryParse(parts[0].Substring(2), out int chance)) return null;
            info.Chance = chance;

            if (string.Compare(parts[1], "Gold", StringComparison.OrdinalIgnoreCase) == 0)
            {
                if (parts.Length < 3) return null;
                if (!uint.TryParse(parts[2], out uint gold) || gold == 0) return null;
                info.Gold = gold;
            }
            else if (parts[1].Length > 1 && parts[1][0] == '@' &&
                     int.TryParse(parts[1].Substring(1), out int itemIndex))
            {
                // 构建期转换器按原始传奇 itemId 引用物品，避免同名物品解析到错误 Index。
                info.Item = Envir.GetItemInfo(itemIndex);
                if (info.Item == null) return null;

                if (parts.Length > 2 && string.Equals(parts[2], "Q", StringComparison.OrdinalIgnoreCase))
                {
                    info.QuestRequired = true;
                }
            }
            else if (parts[1].ToUpper().StartsWith("GROUP"))
            {
                info.GroupedDrop = new GroupDropInfo
                {
                    Random = parts[1].EndsWith("*"),
                    First = parts[1].EndsWith("^")
                };
            }
            else
            {
                info.Item = Envir.GetItemInfo(parts[1]);
                if (info.Item == null) return null;

                if (parts.Length > 2)
                {
                    string dropRequirement = parts[2];
                    if (dropRequirement.ToUpper() == "Q")
                    {
                        info.QuestRequired = true;
                    }
                }
            }

            return info;
        }

        public static void Load(List<DropInfo> list, string name, string path, byte type = 0, bool createIfNotExists = true)
        {
            if (!File.Exists(path))
            {
                if (createIfNotExists)
                {
                    string[] contents = new[]
                        {
                        ";Pots + Other", string.Empty, string.Empty,
                        ";Weapons", string.Empty, string.Empty,
                        ";Armour", string.Empty, string.Empty,
                        ";Helmets", string.Empty, string.Empty,
                        ";Necklace", string.Empty, string.Empty,
                        ";Bracelets", string.Empty, string.Empty,
                        ";Rings", string.Empty, string.Empty,
                        ";Shoes", string.Empty, string.Empty,
                        ";Belts", string.Empty, string.Empty,
                        ";Stone",
                    };

                    var dropDir = System.IO.Path.GetDirectoryName(path);
                    if (!string.IsNullOrEmpty(dropDir)) System.IO.Directory.CreateDirectory(dropDir);
                    File.WriteAllLines(path, contents);
                }

                return;
            }

            var lines = File.ReadAllLines(path).ToList();

            lines = ParseInsert(lines);

            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].StartsWith(";") || string.IsNullOrWhiteSpace(lines[i])) continue;

                DropInfo drop = DropInfo.FromLine(lines[i]);

                if (drop == null)
                {
                    MessageQueue.Enqueue(string.Format("Could not load Drop: {0}, Line {1}", name, lines[i]));
                    continue;
                }

                if (drop.GroupedDrop != null)
                {
                    ParseGroup(drop, name, lines, i + 1);
                }

                drop.Type = type;

                list.Add(drop);
            }

            list.Sort((drop1, drop2) =>
            {
                if (drop1.Gold > 0 && drop2.Gold == 0)
                    return 1;
                if (drop1.Gold == 0 && drop2.Gold > 0)
                    return -1;

                if (drop1.Item == null || drop2.Item == null) return 0;

                return drop1.Item.Type.CompareTo(drop2.Item.Type);
            });
        }

        private static void ParseGroup(DropInfo parentDrop, string name, List<string> lines, int startLine)
        {
            bool start = false, finish = false;

            var drops = new List<DropInfo>();

            for (int j = startLine; j < lines.Count; j++)
            {
                var line = lines[j].Trim();
                lines[j] = "";

                if (line.Trim() == ("{"))
                {
                    start = true;
                    continue;
                }

                if (line.Trim() == ("}"))
                {
                    finish = true;
                    break;
                }

                if (line.StartsWith(";") || string.IsNullOrWhiteSpace(line)) continue;

                var drop = DropInfo.FromLine(line);

                if (drop == null)
                {
                    MessageQueue.Enqueue(string.Format("Could not load Drop: {0}, Line {1}", name, line));
                    continue;
                }

                if (drop.GroupedDrop != null)
                {
                    ParseGroup(drop, name, lines, j + 1);
                }

                drops.Add(drop);
            }

            if (start && finish)
            {
                parentDrop.GroupedDrop.AddRange(drops);
            }
        }

        private static List<string> ParseInsert(List<string> lines)
        {
            Regex regex = new Regex($"#INSERT \\[(.*?)\\]", RegexOptions.IgnoreCase);

            List<string> newLines = new List<string>();

            for (int i = 0; i < lines.Count; i++)
            {
                var match = regex.Match(lines[i]);

                if (!match.Success) continue;

                var subPath = match.Groups[1].Value;

                string path = Path.Combine(Settings.DropPath, subPath);

                newLines = File.ReadAllLines(path).ToList();

                lines.AddRange(newLines);
            }

            lines.RemoveAll(str => str.ToUpper().StartsWith("#INSERT"));

            return lines;
        }

        public DropRewardInfo AttemptDrop(int itemDropRatePercentOffset = 0, int goldDropRatePercentOffset = 0)
        {
            int rate = (int)(Chance / (Settings.DropRate));

            if (itemDropRatePercentOffset > 0)
            {
                rate -= (rate * itemDropRatePercentOffset) / 100;
            }

            if (rate < 1) rate = 1;

            if (Envir.Random.Next(rate) != 0)
            {
                return null;
            }

            uint gold = 0;
            var items = new List<ItemInfoRunItem>();

            if (Gold > 0)
            {
                int lowerGoldRange = (int)(Gold / 2);
                int upperGoldRange = (int)(Gold + Gold / 2);

                if (goldDropRatePercentOffset > 0)
                {
                    lowerGoldRange += (lowerGoldRange * goldDropRatePercentOffset) / 100;
                }

                if (lowerGoldRange > upperGoldRange) lowerGoldRange = upperGoldRange;

                gold = (uint)Envir.Random.Next(lowerGoldRange, upperGoldRange);
            }
            else if (Item != null)
            {
                items.Add(Item);
            }
            else if (GroupedDrop != null)
            {
                var tempItems = new List<ItemInfoRunItem>();

                foreach (var item in GroupedDrop)
                {
                    var reward = item.AttemptDrop(itemDropRatePercentOffset, goldDropRatePercentOffset);

                    if (reward != null)
                    {
                        gold += reward.Gold;

                        tempItems.AddRange(reward.Items);

                        if (GroupedDrop.First)
                        {
                            break;
                        }
                    }
                }

                if (GroupedDrop.Random)
                {
                    if (tempItems.Count > 0)
                    {
                        items.Add(tempItems[Envir.Random.Next(tempItems.Count)]);
                    }
                }
                else
                {
                    items.AddRange(tempItems);
                }
            }

            return new DropRewardInfo
            {
                Gold = gold,
                Items = items
            };
        }
    }
}
