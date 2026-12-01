using Server.MirEnvir;

namespace Server.MirDatabase
{
    public class MapInfoRunItem
    {
        //静态配置表
        public MapInfoTable Info { get; set; } = new MapInfoTable();

        // 运行期集合：由 MapInfoTable 的静态数据解析而来（不回写 Table）。
        public List<SafeZoneInfo> SafeZones { get; set; } = new List<SafeZoneInfo>();
        public List<MovementInfo> Movements { get; set; } = new List<MovementInfo>();
        public List<RespawnInfo> Respawns { get; set; } = new List<RespawnInfo>();
        public List<NPCInfoRunItem> NPCs { get; set; } = new List<NPCInfoRunItem>();
        public List<MineZone> MineZones { get; set; } = new List<MineZone>();
        public List<Point> ActiveCoords { get; set; } = new List<Point>();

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
        }
        public string FileName

        {
            get { return Info.FileName; }
        }
        public string Title

        {
            get { return Info.Title; }
        }
        public ushort MiniMap

        {
            get { return Info.MiniMap; }
        }
        public ushort BigMap

        {
            get { return Info.BigMap; }
        }
        public ushort Music

        {
            get { return Info.Music; }
        }
        public LightSetting Light

        {
            get { return Info.Light; }
        }
        public byte MapDarkLight

        {
            get { return Info.MapDarkLight; }
        }
        public byte MineIndex

        {
            get { return Info.MineIndex; }
        }
        public byte GTIndex

        {
            get { return Info.GTIndex; }
        }

        public bool NoTeleport

        {
            get { return Info.NoTeleport; }
        }
        public bool NoReconnect

        {
            get { return Info.NoReconnect; }
        }
        public bool NoRandom

        {
            get { return Info.NoRandom; }
        }
        public bool NoEscape

        {
            get { return Info.NoEscape; }
        }
        public bool NoRecall

        {
            get { return Info.NoRecall; }
        }
        public bool NoDrug

        {
            get { return Info.NoDrug; }
        }
        public bool NoPosition

        {
            get { return Info.NoPosition; }
        }
        public bool NoFight

        {
            get { return Info.NoFight; }
        }
        public bool NoThrowItem

        {
            get { return Info.NoThrowItem; }
        }
        public bool NoDropPlayer

        {
            get { return Info.NoDropPlayer; }
        }
        public bool NoDropMonster

        {
            get { return Info.NoDropMonster; }
        }
        public bool NoNames

        {
            get { return Info.NoNames; }
        }
        public bool NoMount

        {
            get { return Info.NoMount; }
        }
        public bool NeedBridle

        {
            get { return Info.NeedBridle; }
        }
        public bool Fight

        {
            get { return Info.Fight; }
        }
        public bool NeedHole

        {
            get { return Info.NeedHole; }
        }
        public bool Fire

        {
            get { return Info.Fire; }
        }
        public bool Lightning

        {
            get { return Info.Lightning; }
        }
        public bool NoTownTeleport

        {
            get { return Info.NoTownTeleport; }
        }
        public bool NoReincarnation

        {
            get { return Info.NoReincarnation; }
        }
        public bool GT

        {
            get { return Info.GT; }
        }
        public bool NoExperience

        {
            get { return Info.NoExperience; }
        }
        public bool NoGroup

        {
            get { return Info.NoGroup; }
        }
        public bool NoPets

        {
            get { return Info.NoPets; }
        }
        public bool NoIntelligentCreatures

        {
            get { return Info.NoIntelligentCreatures; }
        }
        public bool RequiredGroup

        {
            get { return Info.RequiredGroup; }
        }
        public bool FireWallLimit

        {
            get { return Info.FireWallLimit; }
        }

        public int RequiredGroupSize

        {
            get { return Info.RequiredGroupSize; }
        }
        public int FireWallCount

        {
            get { return Info.FireWallCount; }
        }

        public string NoReconnectMap

        {
            get { return Info.NoReconnectMap; }
        }
        public int FireDamage

        {
            get { return Info.FireDamage; }
        }
        public int LightningDamage

        {
            get { return Info.LightningDamage; }
        }

        public WeatherSetting WeatherParticles
        {
            get { return Info.WeatherParticles; }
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
            Info.Index = reader.ReadInt32();
            Info.FileName = reader.ReadString();
            Info.Title = reader.ReadString();
            Info.MiniMap = reader.ReadUInt16();
            Info.Light = (LightSetting)reader.ReadByte();

            Info.BigMap = reader.ReadUInt16();

            int count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
                SafeZones.Add(new SafeZoneInfo(reader) { Info = this });
            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
                Respawns.Add(new RespawnInfo(reader, Envir.LoadVersion, Envir.LoadCustomVersion));

            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
                Movements.Add(new MovementInfo(reader));

            Info.NoTeleport = reader.ReadBoolean();
            Info.NoReconnect = reader.ReadBoolean();
            Info.NoReconnectMap = reader.ReadString();

            Info.NoRandom = reader.ReadBoolean();
            Info.NoEscape = reader.ReadBoolean();
            Info.NoRecall = reader.ReadBoolean();
            Info.NoDrug = reader.ReadBoolean();
            Info.NoPosition = reader.ReadBoolean();
            Info.NoThrowItem = reader.ReadBoolean();
            Info.NoDropPlayer = reader.ReadBoolean();
            Info.NoDropMonster = reader.ReadBoolean();
            Info.NoNames = reader.ReadBoolean();
            Info.Fight = reader.ReadBoolean();
            Info.Fire = reader.ReadBoolean();
            Info.FireDamage = reader.ReadInt32();
            Info.Lightning = reader.ReadBoolean();
            Info.LightningDamage = reader.ReadInt32();
            Info.MapDarkLight = reader.ReadByte();
            count = reader.ReadInt32();
            for (int i = 0; i < count; i++)
                MineZones.Add(new MineZone(reader));
            Info.MineIndex = reader.ReadByte();
            Info.NoMount = reader.ReadBoolean();
            Info.NeedBridle = reader.ReadBoolean();
            Info.NoFight = reader.ReadBoolean();
            Info.Music = reader.ReadUInt16();

            if (Envir.LoadVersion < 78) return;
            Info.NoTownTeleport = reader.ReadBoolean();
            if (Envir.LoadVersion < 79) return;
            Info.NoReincarnation = reader.ReadBoolean();

            if (Envir.LoadVersion >= 110)
            {
                Info.WeatherParticles = (WeatherSetting)reader.ReadUInt16();
            }

            if (Envir.LoadVersion >= 111)
            {
                Info.GT = reader.ReadBoolean();
                Info.GTIndex = reader.ReadByte();
            }
            if (Envir.LoadVersion >= 114)
            {
                Info.NoExperience = reader.ReadBoolean();
                Info.NoGroup = reader.ReadBoolean();
                Info.NoPets = reader.ReadBoolean();
                Info.NoIntelligentCreatures = reader.ReadBoolean();
                Info.RequiredGroupSize = reader.ReadInt32();
                Info.RequiredGroup = reader.ReadBoolean();
                Info.FireWallLimit = reader.ReadBoolean();
                Info.FireWallCount = reader.ReadInt32();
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

                // 原始传奇 NPC：摆放点直接来自 NPCInfo.OriginSettings.Placements（构建期内嵌），
                // 一个定义可落在多张地图 / 多个坐标。没有摆放点时退回旧的单个 MapIndex + Location。
                var placements = npc.OriginSettings?.Placements;
                if (placements != null && placements.Count > 0)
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

            MapInfoRunItem info = new MapInfoRunItem(new MapInfoTable { FileName = data[0], Title = data[1] });
            if (!ushort.TryParse(data[2], out ushort miniMap)) return;
            info.Info.MiniMap = miniMap;

            if (!Enum.TryParse(data[3], out LightSetting light)) return;
            info.Info.Light = light;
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
                NPCInfoRunItem temp = new NPCInfoRunItem(new NPCInfoTable { FileName = data[start + (i * 6)], Name = data[start + 1 + (i * 6)] });
                int x, y;

                if (!int.TryParse(data[start + 2 + (i * 6)], out x)) return;
                if (!int.TryParse(data[start + 3 + (i * 6)], out y)) return;

                temp.Location = new Point(x, y);

                if (!ushort.TryParse(data[start + 4 + (i * 6)], out ushort rate)) return;
                if (!ushort.TryParse(data[start + 5 + (i * 6)], out ushort image)) return;
                temp.Info.Rate = rate;
                temp.Info.Image = image;

                info.NPCs.Add(temp);
            }

            info.Info.Index = ++EditEnvir.MapIndex;
            EditEnvir.MapInfoList.Add(info);
        }
        public static string GetMapTitleByIndex(int index) // For Players Online tab
        {
            var mapInfo = Envir.MapInfoList.FirstOrDefault(m => m.Index == index);
            return mapInfo != null ? mapInfo.Title : $"UnknownMap({index})";
        }
    }
}
