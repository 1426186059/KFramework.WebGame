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
            set { Info.Index = value; }
        }
        public bool FullMap
        {
            get { return Info.FullMap; }
            set { Info.FullMap = value; }
        }
        public Point Location { get; set; }
        public ushort Size
        {
            get { return Info.Size; }
            set { Info.Size = value; }
        }
        public string Name
        {
            get { return Info.Name; }
            set { Info.Name = value; }
        }
        public int MapIndex
        {
            get { return Info.MapIndex; }
            set { Info.MapIndex = value; }
        }
        public int PalaceIndex
        {
            get { return Info.PalaceIndex; }
            set { Info.PalaceIndex = value; }
        }

        public List<int> ExtraMaps
        {
            get { return Info.ExtraMaps; }
            set { Info.ExtraMaps = value; }
        }
        public List<ConquestArcherInfo> ConquestGuards { get; set; } = new List<ConquestArcherInfo>();
        public List<ConquestGateInfo> ConquestGates { get; set; } = new List<ConquestGateInfo>();
        public List<ConquestWallInfo> ConquestWalls { get; set; } = new List<ConquestWallInfo>();
        public List<ConquestSiegeInfo> ConquestSieges { get; set; } = new List<ConquestSiegeInfo>();
        public List<ConquestFlagInfo> ConquestFlags { get; set; } = new List<ConquestFlagInfo>();
        public int GuardIndex
        {
            get { return Info.GuardIndex; }
            set { Info.GuardIndex = value; }
        }
        public int GateIndex
        {
            get { return Info.GateIndex; }
            set { Info.GateIndex = value; }
        }
        public int WallIndex
        {
            get { return Info.WallIndex; }
            set { Info.WallIndex = value; }
        }
        public int SiegeIndex
        {
            get { return Info.SiegeIndex; }
            set { Info.SiegeIndex = value; }
        }
        public int FlagIndex
        {
            get { return Info.FlagIndex; }
            set { Info.FlagIndex = value; }
        }

        public byte StartHour
        {
            get { return Info.StartHour; }
            set { Info.StartHour = value; }
        }
        public int WarLength
        {
            get { return Info.WarLength; }
            set { Info.WarLength = value; }
        }

        public ConquestType Type
        {
            get { return Info.Type; }
            set { Info.Type = value; }
        }
        public ConquestGame Game
        {
            get { return Info.Game; }
            set { Info.Game = value; }
        }

        public bool Monday
        {
            get { return Info.Monday; }
            set { Info.Monday = value; }
        }
        public bool Tuesday
        {
            get { return Info.Tuesday; }
            set { Info.Tuesday = value; }
        }
        public bool Wednesday
        {
            get { return Info.Wednesday; }
            set { Info.Wednesday = value; }
        }
        public bool Thursday
        {
            get { return Info.Thursday; }
            set { Info.Thursday = value; }
        }
        public bool Friday
        {
            get { return Info.Friday; }
            set { Info.Friday = value; }
        }
        public bool Saturday
        {
            get { return Info.Saturday; }
            set { Info.Saturday = value; }
        }
        public bool Sunday
        {
            get { return Info.Sunday; }
            set { Info.Sunday = value; }
        }

        //King of the hill
        public Point KingLocation { get; set; }
        public ushort KingSize
        {
            get { return Info.KingSize; }
            set { Info.KingSize = value; }
        }

        //Control points
        public List<ConquestFlagInfo> ControlPoints { get; set; } = new List<ConquestFlagInfo>();
        public int ControlPointIndex
        {
            get { return Info.ControlPointIndex; }
            set { Info.ControlPointIndex = value; }
        }
        public ConquestInfoRunItem(ConquestInfoTable info)
        {
            Info = info ?? new ConquestInfoTable();
        }

        public ConquestInfoRunItem(ConquestInfoLoadData load) : this((ConquestInfoTable)load)
        {
            if (load == null) return;

            Location = load.Location;
            KingLocation = load.KingLocation;
            ConquestGuards = load.ConquestGuards ?? new List<ConquestArcherInfo>();
            ConquestGates = load.ConquestGates ?? new List<ConquestGateInfo>();
            ConquestWalls = load.ConquestWalls ?? new List<ConquestWallInfo>();
            ConquestSieges = load.ConquestSieges ?? new List<ConquestSiegeInfo>();
            ConquestFlags = load.ConquestFlags ?? new List<ConquestFlagInfo>();
            ControlPoints = load.ControlPoints ?? new List<ConquestFlagInfo>();
        }

        public ConquestInfoRunItem() { }
        public ConquestInfoRunItem(BinaryReader reader)
        {
            Index = reader.ReadInt32();

            if (Envir.LoadVersion > 73)
            {
                FullMap = reader.ReadBoolean();
            }

            Location = new Point(reader.ReadInt32(), reader.ReadInt32());
            Size = reader.ReadUInt16();
            Name = reader.ReadString();
            MapIndex = reader.ReadInt32();
            PalaceIndex = reader.ReadInt32();
            GuardIndex = reader.ReadInt32();
            GateIndex = reader.ReadInt32();
            WallIndex = reader.ReadInt32();
            SiegeIndex = reader.ReadInt32();

            if (Envir.LoadVersion > 72)
            {
                FlagIndex = reader.ReadInt32();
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

            StartHour = reader.ReadByte();
            WarLength = reader.ReadInt32();
            Type = (ConquestType)reader.ReadByte();
            Game = (ConquestGame)reader.ReadByte();

            Monday = reader.ReadBoolean();
            Tuesday = reader.ReadBoolean();
            Wednesday = reader.ReadBoolean();
            Thursday = reader.ReadBoolean();
            Friday = reader.ReadBoolean();
            Saturday = reader.ReadBoolean();
            Sunday = reader.ReadBoolean();

            KingLocation = new Point(reader.ReadInt32(), reader.ReadInt32());
            KingSize = reader.ReadUInt16();

            if (Envir.LoadVersion > 74)
            {
                ControlPointIndex = reader.ReadInt32();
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
