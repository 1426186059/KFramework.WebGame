using Server.MirEnvir;

namespace Server.MirDatabase
{
    public class MapInfoRunItem
    {
        public MapInfoTable Info { get; set; } = new MapInfoTable();
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        protected static Envir EditEnvir
        {
            get { return Envir.Edit; }
        }

        public int Index

        {
            get { return Info.Index; }
            set { Info.Index = value; }
        }
        public string FileName

        {
            get { return Info.FileName; }
            set { Info.FileName = value; }
        }
        public string Title

        {
            get { return Info.Title; }
            set { Info.Title = value; }
        }
        public ushort MiniMap

        {
            get { return Info.MiniMap; }
            set { Info.MiniMap = value; }
        }
        public ushort BigMap

        {
            get { return Info.BigMap; }
            set { Info.BigMap = value; }
        }
        public ushort Music

        {
            get { return Info.Music; }
            set { Info.Music = value; }
        }
        public LightSetting Light

        {
            get { return Info.Light; }
            set { Info.Light = value; }
        }
        public byte MapDarkLight

        {
            get { return Info.MapDarkLight; }
            set { Info.MapDarkLight = value; }
        }
        public byte MineIndex

        {
            get { return Info.MineIndex; }
            set { Info.MineIndex = value; }
        }
        public byte GTIndex

        {
            get { return Info.GTIndex; }
            set { Info.GTIndex = value; }
        }

        public bool NoTeleport

        {
            get { return Info.NoTeleport; }
            set { Info.NoTeleport = value; }
        }
        public bool NoReconnect

        {
            get { return Info.NoReconnect; }
            set { Info.NoReconnect = value; }
        }
        public bool NoRandom

        {
            get { return Info.NoRandom; }
            set { Info.NoRandom = value; }
        }
        public bool NoEscape

        {
            get { return Info.NoEscape; }
            set { Info.NoEscape = value; }
        }
        public bool NoRecall

        {
            get { return Info.NoRecall; }
            set { Info.NoRecall = value; }
        }
        public bool NoDrug

        {
            get { return Info.NoDrug; }
            set { Info.NoDrug = value; }
        }
        public bool NoPosition

        {
            get { return Info.NoPosition; }
            set { Info.NoPosition = value; }
        }
        public bool NoFight

        {
            get { return Info.NoFight; }
            set { Info.NoFight = value; }
        }
        public bool NoThrowItem

        {
            get { return Info.NoThrowItem; }
            set { Info.NoThrowItem = value; }
        }
        public bool NoDropPlayer

        {
            get { return Info.NoDropPlayer; }
            set { Info.NoDropPlayer = value; }
        }
        public bool NoDropMonster

        {
            get { return Info.NoDropMonster; }
            set { Info.NoDropMonster = value; }
        }
        public bool NoNames

        {
            get { return Info.NoNames; }
            set { Info.NoNames = value; }
        }
        public bool NoMount

        {
            get { return Info.NoMount; }
            set { Info.NoMount = value; }
        }
        public bool NeedBridle

        {
            get { return Info.NeedBridle; }
            set { Info.NeedBridle = value; }
        }
        public bool Fight

        {
            get { return Info.Fight; }
            set { Info.Fight = value; }
        }
        public bool NeedHole

        {
            get { return Info.NeedHole; }
            set { Info.NeedHole = value; }
        }
        public bool Fire

        {
            get { return Info.Fire; }
            set { Info.Fire = value; }
        }
        public bool Lightning

        {
            get { return Info.Lightning; }
            set { Info.Lightning = value; }
        }
        public bool NoTownTeleport

        {
            get { return Info.NoTownTeleport; }
            set { Info.NoTownTeleport = value; }
        }
        public bool NoReincarnation

        {
            get { return Info.NoReincarnation; }
            set { Info.NoReincarnation = value; }
        }
        public bool GT

        {
            get { return Info.GT; }
            set { Info.GT = value; }
        }
        public bool NoExperience

        {
            get { return Info.NoExperience; }
            set { Info.NoExperience = value; }
        }
        public bool NoGroup

        {
            get { return Info.NoGroup; }
            set { Info.NoGroup = value; }
        }
        public bool NoPets

        {
            get { return Info.NoPets; }
            set { Info.NoPets = value; }
        }
        public bool NoIntelligentCreatures

        {
            get { return Info.NoIntelligentCreatures; }
            set { Info.NoIntelligentCreatures = value; }
        }
        public bool RequiredGroup

        {
            get { return Info.RequiredGroup; }
            set { Info.RequiredGroup = value; }
        }
        public bool FireWallLimit

        {
            get { return Info.FireWallLimit; }
            set { Info.FireWallLimit = value; }
        }

        public int RequiredGroupSize

        {
            get { return Info.RequiredGroupSize; }
            set { Info.RequiredGroupSize = value; }
        }
        public int FireWallCount

        {
            get { return Info.FireWallCount; }
            set { Info.FireWallCount = value; }
        }

        public string NoReconnectMap

        {
            get { return Info.NoReconnectMap; }
            set { Info.NoReconnectMap = value; }
        }
        public int FireDamage

        {
            get { return Info.FireDamage; }
            set { Info.FireDamage = value; }
        }
        public int LightningDamage

        {
            get { return Info.LightningDamage; }
            set { Info.LightningDamage = value; }
        }

        // 运行期集合：由 MapInfoTable 的静态数据解析而来（不回写 Table）。
        public List<SafeZoneInfo> SafeZones { get; set; } = new List<SafeZoneInfo>();
        public List<MovementInfo> Movements { get; set; } = new List<MovementInfo>();
        public List<RespawnInfo> Respawns { get; set; } = new List<RespawnInfo>();
        public List<NPCInfoRunItem> NPCs { get; set; } = new List<NPCInfoRunItem>();
        public List<MineZone> MineZones { get; set; } = new List<MineZone>();
        public List<Point> ActiveCoords { get; set; } = new List<Point>();
        public WeatherSetting WeatherParticles

        {
            get { return Info.WeatherParticles; }
            set { Info.WeatherParticles = value; }
        }

        public MapInfoRunItem(MapInfoTable info)
        {
            Info = info ?? new MapInfoTable();

            // 静态 Table → 运行期集合：只读取 Info，绝不回写静态数据。
            foreach (SafeZoneData d in Info.SafeZones)
            {
                SafeZones.Add(new SafeZoneInfo
                {
                    Location = new Point(d.Location.X, d.Location.Y),
                    Size = d.Size,
                    SizeY = d.SizeY,
                    Rotation = d.Rotation,
                    StartPoint = d.StartPoint,
                    Info = this
                });
            }
            foreach (MovementData d in Info.Movements)
            {
                Movements.Add(new MovementInfo
                {
                    MapIndex = d.MapIndex,
                    Source = new Point(d.Source.X, d.Source.Y),
                    Destination = new Point(d.Destination.X, d.Destination.Y),
                    NeedHole = d.NeedHole,
                    NeedMove = d.NeedMove,
                    ShowOnBigMap = d.ShowOnBigMap,
                    ConquestIndex = d.ConquestIndex,
                    Icon = d.Icon
                });
            }
            foreach (RespawnData d in Info.Respawns)
            {
                Respawns.Add(new RespawnInfo
                {
                    MonsterIndex = d.MonsterIndex,
                    Location = new Point(d.Location.X, d.Location.Y),
                    Count = d.Count,
                    Spread = d.Spread,
                    Delay = d.Delay,
                    RandomDelay = d.RandomDelay,
                    Direction = d.Direction,
                    RoutePath = d.RoutePath,
                    RespawnIndex = d.RespawnIndex,
                    SaveRespawnTime = d.SaveRespawnTime,
                    RespawnTicks = d.RespawnTicks
                });
            }
        }

        public MapInfoRunItem()
        {
        }

        public MapInfoRunItem(BinaryReader reader)
        {
            Index = reader.ReadInt32();
            FileName = reader.ReadString();
            Title = reader.ReadString();
            MiniMap = reader.ReadUInt16();
            Light = (LightSetting)reader.ReadByte();

            BigMap = reader.ReadUInt16();

            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
                SafeZones.Add(new SafeZoneInfo(reader) { Info = this });
            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
                Respawns.Add(new RespawnInfo(reader, Envir.LoadVersion, Envir.LoadCustomVersion));

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
                Movements.Add(new MovementInfo(reader));

            NoTeleport = reader.ReadBoolean();
            NoReconnect = reader.ReadBoolean();
            NoReconnectMap = reader.ReadString();

            NoRandom = reader.ReadBoolean();
            NoEscape = reader.ReadBoolean();
            NoRecall = reader.ReadBoolean();
            NoDrug = reader.ReadBoolean();
            NoPosition = reader.ReadBoolean();
            NoThrowItem = reader.ReadBoolean();
            NoDropPlayer = reader.ReadBoolean();
            NoDropMonster = reader.ReadBoolean();
            NoNames = reader.ReadBoolean();
            Fight = reader.ReadBoolean();
            Fire = reader.ReadBoolean();
            FireDamage = reader.ReadInt32();
            Lightning = reader.ReadBoolean();
            LightningDamage = reader.ReadInt32();
            MapDarkLight = reader.ReadByte();
            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
                MineZones.Add(new MineZone(reader));
            MineIndex = reader.ReadByte();
            NoMount = reader.ReadBoolean();
            NeedBridle = reader.ReadBoolean();
            NoFight = reader.ReadBoolean();
            Music = reader.ReadUInt16();

            if (Envir.LoadVersion < 78) return;
            NoTownTeleport = reader.ReadBoolean();
            if (Envir.LoadVersion < 79) return;
            NoReincarnation = reader.ReadBoolean();

            if (Envir.LoadVersion >= 110)
            {
                WeatherParticles = (WeatherSetting)reader.ReadUInt16();
            }

            if (Envir.LoadVersion >= 111)
            {
                GT = reader.ReadBoolean();
                GTIndex = reader.ReadByte();
            }
            if (Envir.LoadVersion >= 114)
            {
                NoExperience = reader.ReadBoolean();
                NoGroup = reader.ReadBoolean();
                NoPets = reader.ReadBoolean();
                NoIntelligentCreatures = reader.ReadBoolean();
                RequiredGroupSize = reader.ReadInt32();
                RequiredGroup = reader.ReadBoolean();
                FireWallLimit = reader.ReadBoolean();
                FireWallCount = reader.ReadInt32();
            }
        }

        public void Save(BinaryWriter writer)
        {
            writer.Write(Index);
            writer.Write(FileName);
            writer.Write(Title);
            writer.Write(MiniMap);
            writer.Write((byte)Light);
            writer.Write(BigMap);
            writer.Write(SafeZones.Count);

            for (int i = 0; i < SafeZones.Count; i++)
                SafeZones[i].Save(writer);

            writer.Write(Respawns.Count);
            for (int i = 0; i < Respawns.Count; i++)
                Respawns[i].Save(writer);

            writer.Write(Movements.Count);
            for (int i = 0; i < Movements.Count; i++)
                Movements[i].Save(writer);

            writer.Write(NoTeleport);
            writer.Write(NoReconnect);
            writer.Write(NoReconnectMap);
            writer.Write(NoRandom);
            writer.Write(NoEscape);
            writer.Write(NoRecall);
            writer.Write(NoDrug);
            writer.Write(NoPosition);
            writer.Write(NoThrowItem);
            writer.Write(NoDropPlayer);
            writer.Write(NoDropMonster);
            writer.Write(NoNames);
            writer.Write(Fight);
            writer.Write(Fire);
            writer.Write(FireDamage);
            writer.Write(Lightning);
            writer.Write(LightningDamage);
            writer.Write(MapDarkLight);
            writer.Write(MineZones.Count);
            for (int i = 0; i < MineZones.Count; i++)
                MineZones[i].Save(writer);
            writer.Write(MineIndex);

            writer.Write(NoMount);
            writer.Write(NeedBridle);

            writer.Write(NoFight);

            writer.Write(Music);
            writer.Write(NoTownTeleport);
            writer.Write(NoReincarnation);

            writer.Write((UInt16)WeatherParticles);

            writer.Write(GT);
            writer.Write(GTIndex);

            writer.Write(NoExperience);
            writer.Write(NoGroup);
            writer.Write(NoPets);
            writer.Write(NoIntelligentCreatures);
            writer.Write(RequiredGroupSize);
            writer.Write(RequiredGroup);
            writer.Write(FireWallLimit);
            writer.Write(FireWallCount);
        }

        public void CreateMap()
        {
            for (int j = 0; j < Envir.NPCInfoList.Count; j++)
            {
                NPCInfoRunItem npc = Envir.NPCInfoList[j];

                // 原始传奇 NPC：摆放点以 5config.mapnpc 表为准，一个定义可落在多张地图 / 多个坐标。
                // 内嵌配置（OriginSettings）没有摆放点时，才退回旧的单个 MapIndex + Location。
                if (Envir.MapNpcPlacements.TryGetValue(npc.Index, out var placements) && placements.Count > 0)
                {
                    for (int p = 0; p < placements.Count; p++)
                    {
                        if (placements[p].MapId != Index) continue;
                        NPCs.Add(npc.CloneAt(placements[p].X, placements[p].Y));
                    }
                    continue;
                }

                if (npc.MapIndex != Index) continue;
                NPCs.Add(npc);
            }

            Map map = new Map(this);

            if (!map.Load()) return;

            Envir.MapList.Add(map);

            for (int i = 0; i < SafeZones.Count; i++)
                if (SafeZones[i].StartPoint)
                    Envir.StartPoints.Add(SafeZones[i]);
        }

        public void CreateSafeZone()
        {
            SafeZones.Add(new SafeZoneInfo { Info = this });
        }

        public void CreateRespawnInfo()
        {
            Respawns.Add(new RespawnInfo { RespawnIndex = ++EditEnvir.RespawnIndex });
        }

        public override string ToString()
        {
            return string.Format("{0}: {1}", Index, Title);
        }

        public void CreateNPCInfo()
        {
            NPCs.Add(new NPCInfoRunItem());
        }

        public void CreateMovementInfo()
        {
            Movements.Add(new MovementInfo());
        }

        public static void FromText(string text)
        {
            string[] data = text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (data.Length < 8) return;

            MapInfoRunItem info = new MapInfoRunItem {FileName = data[0], Title = data[1]};
            if (!ushort.TryParse(data[2], out ushort miniMap)) return;
            info.MiniMap = miniMap;

            if (!Enum.TryParse(data[3], out LightSetting light)) return;
            info.Light = light;
            int sziCount, miCount, riCount, npcCount;

            if (!int.TryParse(data[4], out sziCount)) return;
            if (!int.TryParse(data[5], out miCount)) return;
            if (!int.TryParse(data[6], out riCount)) return;
            if (!int.TryParse(data[7], out npcCount)) return;

            int start = 8;

            for (int i = 0; i < sziCount; i++)
            {
                SafeZoneInfo temp = new SafeZoneInfo { Info = info };
                int x, y;

                if (!int.TryParse(data[start + (i * 4)], out x)) return;
                if (!int.TryParse(data[start + 1 + (i * 4)], out y)) return;
                if (!ushort.TryParse(data[start + 2 + (i * 4)], out ushort size)) return;
                if (!bool.TryParse(data[start + 3 + (i * 4)], out bool startPoint)) return;

                temp.Size = size;
                temp.StartPoint = startPoint;
                temp.Location = new Point(x, y);
                info.SafeZones.Add(temp);
            }
            start += sziCount * 4;

            for (int i = 0; i < miCount; i++)
            {
                MovementInfo temp = new MovementInfo();
                int x, y;

                if (!int.TryParse(data[start + (i * 5)], out x)) return;
                if (!int.TryParse(data[start + 1 + (i * 5)], out y)) return;
                temp.Source = new Point(x, y);

                if (!int.TryParse(data[start + 2 + (i * 5)], out int mapIndex)) return;
                temp.MapIndex = mapIndex;

                if (!int.TryParse(data[start + 3 + (i * 5)], out x)) return;
                if (!int.TryParse(data[start + 4 + (i * 5)], out y)) return;
                temp.Destination = new Point(x, y);

                info.Movements.Add(temp);
            }
            start += miCount * 5;

            for (int i = 0; i < riCount; i++)
            {
                RespawnInfo temp = new RespawnInfo();
                int x, y;

                if (!int.TryParse(data[start + (i * 7)], out int monsterIndex)) return;
                if (!int.TryParse(data[start + 1 + (i * 7)], out x)) return;
                if (!int.TryParse(data[start + 2 + (i * 7)], out y)) return;

                temp.Location = new Point(x, y);

                if (!ushort.TryParse(data[start + 3 + (i * 7)], out ushort count)) return;
                if (!ushort.TryParse(data[start + 4 + (i * 7)], out ushort spread)) return;
                if (!ushort.TryParse(data[start + 5 + (i * 7)], out ushort delay)) return;
                if (!byte.TryParse(data[start + 6 + (i * 7)], out byte direction)) return;
                if (!int.TryParse(data[start + 7 + (i * 7)], out int respawnIndex)) return;
                if (!bool.TryParse(data[start + 8 + (i * 7)], out bool saveRespawnTime)) return;
                if (!ushort.TryParse(data[start + 9 + (i * 7)], out ushort respawnTicks)) return;

                temp.MonsterIndex = monsterIndex;
                temp.Count = count;
                temp.Spread = spread;
                temp.Delay = delay;
                temp.Direction = direction;
                temp.RespawnIndex = respawnIndex;
                temp.SaveRespawnTime = saveRespawnTime;
                temp.RespawnTicks = respawnTicks;

                info.Respawns.Add(temp);
            }
            start += riCount * 7;

            for (int i = 0; i < npcCount; i++)
            {
                NPCInfoRunItem temp = new NPCInfoRunItem { FileName = data[start + (i * 6)], Name = data[start + 1 + (i * 6)] };
                int x, y;

                if (!int.TryParse(data[start + 2 + (i * 6)], out x)) return;
                if (!int.TryParse(data[start + 3 + (i * 6)], out y)) return;

                temp.Location = new Point(x, y);

                if (!ushort.TryParse(data[start + 4 + (i * 6)], out ushort rate)) return;
                if (!ushort.TryParse(data[start + 5 + (i * 6)], out ushort image)) return;
                temp.Rate = rate;
                temp.Image = image;

                info.NPCs.Add(temp);
            }

            info.Index = ++EditEnvir.MapIndex;
            EditEnvir.MapInfoList.Add(info);
        }
        public static string GetMapTitleByIndex(int index) // For Players Online tab
        {
            var mapInfo = Envir.MapInfoList.FirstOrDefault(m => m.Index == index);
            return mapInfo != null ? mapInfo.Title : $"UnknownMap({index})";
        }
    }
}
