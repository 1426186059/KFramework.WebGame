using Web_Mir2.Shared;
using System.Drawing;
using Server.MirEnvir;

namespace Server.MirDatabase
{
    public class ConquestInfoRunItem
    {
        public ConquestInfoTable Info { get; set; } = new ConquestInfoTable();
        public int Index
        {
            get { return Info.Index; }
        }
        public bool FullMap
        {
            get { return Info.FullMap; }
        }
        public Point Location { get; set; }
        public ushort Size
        {
            get { return Info.Size; }
        }
        public string Name
        {
            get { return Info.Name; }
        }
        public int MapIndex
        {
            get { return Info.MapIndex; }
        }
        public int PalaceIndex
        {
            get { return Info.PalaceIndex; }
        }

        public List<int> ExtraMaps
        {
            get { return Info.ExtraMaps; }
        }
        public List<ConquestArcherInfo> ConquestGuards { get; set; } = new List<ConquestArcherInfo>();
        public List<ConquestGateInfo> ConquestGates { get; set; } = new List<ConquestGateInfo>();
        public List<ConquestWallInfo> ConquestWalls { get; set; } = new List<ConquestWallInfo>();
        public List<ConquestSiegeInfo> ConquestSieges { get; set; } = new List<ConquestSiegeInfo>();
        public List<ConquestFlagInfo> ConquestFlags { get; set; } = new List<ConquestFlagInfo>();
        public int GuardIndex
        {
            get { return Info.GuardIndex; }
        }
        public int GateIndex
        {
            get { return Info.GateIndex; }
        }
        public int WallIndex
        {
            get { return Info.WallIndex; }
        }
        public int SiegeIndex
        {
            get { return Info.SiegeIndex; }
        }
        public int FlagIndex
        {
            get { return Info.FlagIndex; }
        }

        public byte StartHour
        {
            get { return Info.StartHour; }
        }
        public int WarLength
        {
            get { return Info.WarLength; }
        }

        public ConquestType Type
        {
            get { return Info.Type; }
        }
        public ConquestGame Game
        {
            get { return Info.Game; }
        }

        public bool Monday
        {
            get { return Info.Monday; }
        }
        public bool Tuesday
        {
            get { return Info.Tuesday; }
        }
        public bool Wednesday
        {
            get { return Info.Wednesday; }
        }
        public bool Thursday
        {
            get { return Info.Thursday; }
        }
        public bool Friday
        {
            get { return Info.Friday; }
        }
        public bool Saturday
        {
            get { return Info.Saturday; }
        }
        public bool Sunday
        {
            get { return Info.Sunday; }
        }

        //King of the hill
        public Point KingLocation { get; set; }
        public ushort KingSize
        {
            get { return Info.KingSize; }
        }

        //Control points
        public List<ConquestFlagInfo> ControlPoints { get; set; } = new List<ConquestFlagInfo>();
        public int ControlPointIndex
        {
            get { return Info.ControlPointIndex; }
        }
        public ConquestInfoRunItem(ConquestInfoTable info)
        {
            Info = info ?? new ConquestInfoTable();

            // 静态 Table → 运行期对象；只读 Info，绝不回写静态数据。
            Location = new Point(Info.Location.X, Info.Location.Y);
            KingLocation = new Point(Info.KingLocation.X, Info.KingLocation.Y);
            ConquestGuards = Info.ConquestGuards.Select(d => new ConquestArcherInfo
            {
                Index = d.Index, Location = new Point(d.Location.X, d.Location.Y),
                MobIndex = d.MobIndex, Name = d.Name, RepairCost = (uint)d.RepairCost
            }).ToList();
            ConquestGates = Info.ConquestGates.Select(d => new ConquestGateInfo
            {
                Index = d.Index, Location = new Point(d.Location.X, d.Location.Y),
                MobIndex = d.MobIndex, Name = d.Name, RepairCost = d.RepairCost
            }).ToList();
            ConquestWalls = Info.ConquestWalls.Select(d => new ConquestWallInfo
            {
                Index = d.Index, Location = new Point(d.Location.X, d.Location.Y),
                MobIndex = d.MobIndex, Name = d.Name, RepairCost = d.RepairCost
            }).ToList();
            ConquestSieges = Info.ConquestSieges.Select(d => new ConquestSiegeInfo
            {
                Index = d.Index, Location = new Point(d.Location.X, d.Location.Y),
                MobIndex = d.MobIndex, Name = d.Name, RepairCost = d.RepairCost
            }).ToList();
            ConquestFlags = Info.ConquestFlags.Select(d => new ConquestFlagInfo
            {
                Index = d.Index, Location = new Point(d.Location.X, d.Location.Y),
                Name = d.Name, FileName = d.FileName
            }).ToList();
            ControlPoints = Info.ControlPoints.Select(d => new ConquestFlagInfo
            {
                Index = d.Index, Location = new Point(d.Location.X, d.Location.Y),
                Name = d.Name, FileName = d.FileName
            }).ToList();
        }

        public ConquestInfoRunItem() { }
        public ConquestInfoRunItem(BinaryReader reader)
        {
            Info.Index = reader.ReadInt32();

            if (Envir.LoadVersion > 73)
            {
                Info.FullMap = reader.ReadBoolean();
            }

            Location = new Point(reader.ReadInt32(), reader.ReadInt32());
            Info.Size = reader.ReadUInt16();
            Info.Name = reader.ReadString();
            Info.MapIndex = reader.ReadInt32();
            Info.PalaceIndex = reader.ReadInt32();
            Info.GuardIndex = reader.ReadInt32();
            Info.GateIndex = reader.ReadInt32();
            Info.WallIndex = reader.ReadInt32();
            Info.SiegeIndex = reader.ReadInt32();

            if (Envir.LoadVersion > 72)
            {
                Info.FlagIndex = reader.ReadInt32();
            }

            var counter = reader.ReadInt32();
            for (int i = 0; i < counter; i++)
            {
                ConquestGuards.Add(new ConquestArcherInfo(reader));
            }

            counter = reader.ReadInt32();
            for (int i = 0; i < counter; i++)
            {
                ExtraMaps.Add(reader.ReadInt32());
            }

            counter = reader.ReadInt32();
            for (int i = 0; i < counter; i++)
            {
                ConquestGates.Add(new ConquestGateInfo(reader));
            }

            counter = reader.ReadInt32();
            for (int i = 0; i < counter; i++)
            {
                ConquestWalls.Add(new ConquestWallInfo(reader));
            }

            counter = reader.ReadInt32();
            for (int i = 0; i < counter; i++)
            {
                ConquestSieges.Add(new ConquestSiegeInfo(reader));
            }

            if (Envir.LoadVersion > 72)
            {
                counter = reader.ReadInt32();
                for (int i = 0; i < counter; i++)
                {
                    ConquestFlags.Add(new ConquestFlagInfo(reader));
                }
            }

            Info.StartHour = reader.ReadByte();
            Info.WarLength = reader.ReadInt32();
            Info.Type = (ConquestType)reader.ReadByte();
            Info.Game = (ConquestGame)reader.ReadByte();

            Info.Monday = reader.ReadBoolean();
            Info.Tuesday = reader.ReadBoolean();
            Info.Wednesday = reader.ReadBoolean();
            Info.Thursday = reader.ReadBoolean();
            Info.Friday = reader.ReadBoolean();
            Info.Saturday = reader.ReadBoolean();
            Info.Sunday = reader.ReadBoolean();

            KingLocation = new Point(reader.ReadInt32(), reader.ReadInt32());
            Info.KingSize = reader.ReadUInt16();

            if (Envir.LoadVersion > 74)
            {
                Info.ControlPointIndex = reader.ReadInt32();
                counter = reader.ReadInt32();
                for (int i = 0; i < counter; i++)
                {
                    ControlPoints.Add(new ConquestFlagInfo(reader));
                }
            }
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(FullMap);
            writer.Write(Location.X);
            writer.Write(Location.Y);
            writer.Write(Size);
            writer.Write(Name);
            writer.Write(MapIndex);
            writer.Write(PalaceIndex);
            writer.Write(GuardIndex);
            writer.Write(GateIndex);
            writer.Write(WallIndex);
            writer.Write(SiegeIndex);
            writer.Write(FlagIndex);

            writer.Write(ConquestGuards.Count);
            for (int i = 0; i < ConquestGuards.Count; i++)
            {
                ConquestGuards[i].Save(writer);
            }

            writer.Write(ExtraMaps.Count);
            for (int i = 0; i < ExtraMaps.Count; i++)
            {
                writer.Write(ExtraMaps[i]);
            }

            writer.Write(ConquestGates.Count);
            for (int i = 0; i < ConquestGates.Count; i++)
            {
                ConquestGates[i].Save(writer);
            }

            writer.Write(ConquestWalls.Count);
            for (int i = 0; i < ConquestWalls.Count; i++)
            {
                ConquestWalls[i].Save(writer);
            }

            writer.Write(ConquestSieges.Count);
            for (int i = 0; i < ConquestSieges.Count; i++)
            {
                ConquestSieges[i].Save(writer);
            }

            writer.Write(ConquestFlags.Count);
            for (int i = 0; i < ConquestFlags.Count; i++)
            {
                ConquestFlags[i].Save(writer);
            }

            writer.Write(StartHour);
            writer.Write(WarLength);
            writer.Write((byte)Type);
            writer.Write((byte)Game);

            writer.Write(Monday);
            writer.Write(Tuesday);
            writer.Write(Wednesday);
            writer.Write(Thursday);
            writer.Write(Friday);
            writer.Write(Saturday);
            writer.Write(Sunday);

            writer.Write(KingLocation.X);
            writer.Write(KingLocation.Y);
            writer.Write(KingSize);

            writer.Write(ControlPointIndex);
            writer.Write(ControlPoints.Count);
            for (int i = 0; i < ControlPoints.Count; i++)
            {
                ControlPoints[i].Save(writer);
            }
        }

        public override string ToString()
        {
            return string.Format("{0}- {1}", Index, Name);
        }
    }

    public class ConquestSiegeInfo
    {
        public int Index { get; set; }
        public Point Location { get; set; }
        public int MobIndex { get; set; }
        public string Name { get; set; }
        public int RepairCost { get; set; }
        public ConquestSiegeInfo() { }
        public ConquestSiegeInfo(BinaryReader reader)
        {
            Index = reader.ReadInt32();
            Location = new Point(reader.ReadInt32(), reader.ReadInt32());
            MobIndex = reader.ReadInt32();
            Name = reader.ReadString();

            if (Envir.LoadVersion <= 84)
            {
                RepairCost = (int)reader.ReadUInt32();
            }
            else
            {
                RepairCost = reader.ReadInt32();
            }
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(Location.X);
            writer.Write(Location.Y);
            writer.Write(MobIndex);
            writer.Write(Name);
            writer.Write(RepairCost);
        }

        public override string ToString()
        {
            return string.Format("{0} - {1} ({2})", Index, Name, Location);
        }
    }

    public class ConquestWallInfo
    {
        public int Index { get; set; }
        public Point Location { get; set; }
        public int MobIndex { get; set; }
        public string Name { get; set; }
        public int RepairCost { get; set; }
        public ConquestWallInfo() { }
        public ConquestWallInfo(BinaryReader reader)
        {
            Index = reader.ReadInt32();
            Location = new Point(reader.ReadInt32(), reader.ReadInt32());
            MobIndex = reader.ReadInt32();
            Name = reader.ReadString();

            if (Envir.LoadVersion <= 84)
            {
                RepairCost = (int)reader.ReadUInt32();
            }
            else
            {
                RepairCost = reader.ReadInt32();
            }
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(Location.X);
            writer.Write(Location.Y);
            writer.Write(MobIndex);
            writer.Write(Name);
            writer.Write(RepairCost);
        }

        public override string ToString()
        {
            return string.Format("{0} - {1} ({2})", Index, Name, Location);
        }
    }

    public class ConquestGateInfo
    {
        public int Index { get; set; }
        public Point Location { get; set; }
        public int MobIndex { get; set; }
        public string Name { get; set; }
        public int RepairCost { get; set; }
        public ConquestGateInfo() { }
        public ConquestGateInfo(BinaryReader reader)
        {
            Index = reader.ReadInt32();
            Location = new Point(reader.ReadInt32(), reader.ReadInt32());
            MobIndex = reader.ReadInt32();
            Name = reader.ReadString();

            if (Envir.LoadVersion <= 84)
            {
                RepairCost = (int)reader.ReadUInt32();
            }
            else
            {
                RepairCost = reader.ReadInt32();
            }
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(Location.X);
            writer.Write(Location.Y);
            writer.Write(MobIndex);
            writer.Write(Name);
            writer.Write(RepairCost);
        }

        public override string ToString()
        {
            return string.Format("{0} - {1} ({2})", Index, Name, Location);
        }
    }

    public class ConquestArcherInfo
    {
        public int Index { get; set; }
        public Point Location { get; set; }
        public int MobIndex { get; set; }
        public string Name { get; set; }
        public uint RepairCost { get; set; }
        public ConquestArcherInfo() { }
        public ConquestArcherInfo(BinaryReader reader)
        {
            Index = reader.ReadInt32();
            Location = new Point(reader.ReadInt32(), reader.ReadInt32());
            MobIndex = reader.ReadInt32();
            Name = reader.ReadString();
            RepairCost = reader.ReadUInt32();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(Location.X);
            writer.Write(Location.Y);
            writer.Write(MobIndex);
            writer.Write(Name);
            writer.Write(RepairCost);
        }

        public override string ToString()
        {
            return string.Format("{0} - {1} ({2})", Index, Name, Location);
        }
    }

    public class ConquestFlagInfo
    {
        public int Index { get; set; }
        public Point Location { get; set; }
        public string Name { get; set; }
        public string FileName { get; set; } = string.Empty;
        public ConquestFlagInfo() { }
        public ConquestFlagInfo(BinaryReader reader)
        {
            Index = reader.ReadInt32();
            Location = new Point(reader.ReadInt32(), reader.ReadInt32());
            Name = reader.ReadString();
            FileName = reader.ReadString();
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(Location.X);
            writer.Write(Location.Y);
            writer.Write(Name);
            writer.Write(FileName);
        }

        public override string ToString()
        {
            return string.Format("{0} - {1} ({2})", Index, Name, Location);
        }
    }
}
