using System.Drawing;
using Server.MirDatabase;
using Server.MirObjects;
using Shared;
namespace Server.MirEnvir
{
    public class Map
    {
        private static Envir Envir
        {
            get { return Envir.Main; }
        }

        protected static MessageQueue MessageQueue
        {
            get { return MessageQueue.Instance; }
        }

        public MapInfoRunItem Info;

        public int Thread = 0;

        public int Width, Height;
        public Cell[,] Cells;
        public List<Point> WalkableCells;
        // 【门已移除】原 Door[,] DoorIndex / List<Door> Doors 属于老 .map 格式（DoorIndex/DoorOffset 字段）的门机制；
        // 原始传奇地图数据 = dat（每格 4-bit 碰撞标志）+ zipmap 瓦片整图，不含任何门信息，故整条门链路已从服务端移除。
        public MineSpot[,] Mine;
        public long LightningTime, FireTime;
        public int MonsterCount;

        public List<NPCObject> NPCs = new List<NPCObject>();
        public List<SpellObject> Spells = new List<SpellObject>();
        public List<PlayerObject> Players = new List<PlayerObject>();
        public List<MapRespawn> Respawns = new List<MapRespawn>();
        public List<DelayedAction> ActionList = new List<DelayedAction>();

        public List<ConquestObject> Conquest = new List<ConquestObject>();
        public ConquestObject tempConquest;

        public Map(MapInfoRunItem info)
        {
            Info = info;
            Thread = Envir.Random.Next(Settings.ThreadLimit);
        }

        public bool Load()
        {
            try
            {
                if (!LoadCells())
                {
                    MessageQueue.Enqueue("Failed to load map: " + Info.Title);
                    MessageQueue.Enqueue("Map file name: " + Info.FileName);
                    return false;
                }

                GetWalkableCells();

                for (int i = 0; i < Info.Respawns.Count; i++)
                {
                    MapRespawn info = new MapRespawn(Info.Respawns[i]);
                    if (info.Monster == null) continue;
                    info.Map = this;
                    info.WalkableCells = WalkableCells.Where(x =>
                    x.X <= info.Info.Location.X + info.Info.Spread &&
                    x.X >= info.Info.Location.X - info.Info.Spread &&
                    x.Y <= info.Info.Location.Y + info.Info.Spread &&
                    x.Y >= info.Info.Location.Y - info.Info.Spread).ToList();

                    Respawns.Add(info);

                    if ((info.Info.SaveRespawnTime) && (info.Info.RespawnTicks != 0))
                        Envir.SavedSpawns.Add(info);
                }

                for (int i = 0; i < Info.NPCs.Count; i++)
                {
                    NPCInfoRunItem info = Info.NPCs[i];
                    if (!ValidPoint(info.Location))
                    {
                        MessageQueue.Enqueue($"[地图NPC放置] NPC '{info.Name}'(Index={info.Index}, 文件={info.FileName}) 落在地图 '{Info.Title}'(Index={Info.Index}) 的不可行走或越界坐标 ({info.Location.X},{info.Location.Y})，已跳过加载。");
                        continue;
                    }

                    AddObject(new NPCObject(info) { CurrentMap = this });
                }

                for (int i = 0; i < Info.SafeZones.Count; i++)
                    CreateSafeZone(Info.SafeZones[i]);

                CreateMine();

                return true;
            }
            catch (Exception ex)
            {
                MessageQueue.Enqueue(ex);
            }

            MessageQueue.Enqueue("Failed to load map: " + Info.Title);
            MessageQueue.Enqueue("Map file name: " + Info.FileName);
            return false;
        }

        /// <summary>
        /// 按 MapInfoRunItem.FileName(整数 id) 从原始传奇数据源(.dat 4-bit/格) 加载地图单元格。
        /// 直接复用提取工具的解码逻辑，不再支持任何旧 .map 格式。
        /// </summary>
        private bool LoadCells()
        {
            if (!int.TryParse(Info.FileName, out int mapId))
            {
                MessageQueue.Enqueue("Map file name is not numeric, cannot map to original data source: " + Info.FileName);
                return false;
            }

            if (OriginalMapSource.TryGetMap(mapId, out OriginalMapData original) && original != null)
            {
                Width = original.Cols;
                Height = original.Rows;
                Cells = new Cell[Width, Height];
                int idx = 0;
                for (int y = 0; y < Height; y++)
                {
                    for (int x = 0; x < Width; x++)
                    {
                        int nib = original.CellFlags[idx++];
                        Cells[x, y] = ((nib & 8) != 0)
                            ? new Cell { Attribute = CellAttribute.HighWall }
                            : new Cell { Attribute = CellAttribute.Walk };
                    }
                }
                return true;
            }

            MessageQueue.Enqueue("Failed to load map: " + Info.Title);
            MessageQueue.Enqueue("Map file name: " + Info.FileName);
            return false;
        }

        public void GetWalkableCells()
        {
            if (WalkableCells == null)
            {
                WalkableCells = new List<Point>();

                for (int x = 0; x < Width; x++)
                    for (int y = 0; y < Height; y++)
                        if (Cells[x, y].Attribute == CellAttribute.Walk)
                            WalkableCells.Add(new Point(x, y));
            }
        }

        private void CreateSafeZone(SafeZoneInfo info)
        {
            int hx = info.Size;
            int hy = info.SizeY > 0 ? info.SizeY : info.Size;
            float rot = info.Rotation;
            double rad = rot * Math.PI / 180.0;
            double absCos = Math.Abs(Math.Cos(rad)), absSin = Math.Abs(Math.Sin(rad));

            // 旋转矩形在轴对齐坐标系下的包围盒半长（最小 AABB）
            int spanX = (int)Math.Ceiling(hx * absCos + hy * absSin);
            int spanY = (int)Math.Ceiling(hx * absSin + hy * absCos);

            int minX = Math.Max(info.Location.X - spanX, 0);
            int maxX = Math.Min(info.Location.X + spanX, Width - 1);
            int minY = Math.Max(info.Location.Y - spanY, 0);
            int maxY = Math.Min(info.Location.Y + spanY, Height - 1);
            if (maxX < minX || maxY < minY) return;

            bool[,] inside = new bool[maxX - minX + 1, maxY - minY + 1];
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                    inside[x - minX, y - minY] = Functions.InRotatedRange(info.Location, new Point(x, y), hx, hy, rot);

            if (Settings.SafeZoneBorder)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        if (!inside[x - minX, y - minY] || !Cells[x, y].Valid) continue;
                        // 边框 = 任一四邻不在矩形内
                        bool border =
                            (x <= minX || !inside[x - 1 - minX, y - minY]) ||
                            (x >= maxX || !inside[x + 1 - minX, y - minY]) ||
                            (y <= minY || !inside[x - minX, y - 1 - minY]) ||
                            (y >= maxY || !inside[x - minX, y + 1 - minY]);
                        if (!border) continue;

                        SpellObject spell = new SpellObject
                        {
                            ExpireTime = long.MaxValue,
                            Spell = Spell.困魔咒_13111,
                            TickSpeed = int.MaxValue,
                            CurrentLocation = new Point(x, y),
                            CurrentMap = this,
                            Decoration = true
                        };

                        Cells[x, y].Add(spell);
                        spell.Spawned();
                    }
                }
            }

            if (Settings.SafeZoneHealing)
            {
                for (int y = minY; y <= maxY; y++)
                {
                    for (int x = minX; x <= maxX; x++)
                    {
                        if (!inside[x - minX, y - minY] || !Cells[x, y].Valid) continue;

                        SpellObject spell = new SpellObject
                        {
                            ExpireTime = long.MaxValue,
                            Value = 25,
                            TickSpeed = 2000,
                            Spell = Spell.治愈术,
                            CurrentLocation = new Point(x, y),
                            CurrentMap = this
                        };

                        Cells[x, y].Add(spell);
                        spell.Spawned();
                    }
                }
            }


        }

        private void CreateMine()
        {
            if ((Info.MineIndex == 0) && (Info.MineZones.Count == 0)) return;
            Mine = new MineSpot[Width, Height];
            for (int i = 0; i < Width; i++)
                for (int j = 0; j < Height; j++)
                    Mine[i, j] = new MineSpot();
            if ((Info.MineIndex != 0) && (Settings.MineSetList.Count > Info.MineIndex - 1))
            {
                Settings.MineSetList[Info.MineIndex - 1].SetDrops(Envir.ItemInfoList);
                for (int i = 0; i < Width; i++)
                    for (int j = 0; j < Height; j++)
                        Mine[i,j].Mine = Settings.MineSetList[Info.MineIndex - 1];
            }
            if (Info.MineZones.Count > 0)
            {
                for (int i = 0; i < Info.MineZones.Count; i++)
                {
                    MineZone Zone = Info.MineZones[i];
                    if (Zone.Mine != 0)
                        Settings.MineSetList[Zone.Mine - 1].SetDrops(Envir.ItemInfoList);
                    if (Settings.MineSetList.Count < Zone.Mine) continue;
                    for (int x =  Zone.Location.X - Zone.Size; x < Zone.Location.X + Zone.Size; x++)
                        for (int y = Zone.Location.Y - Zone.Size; y < Zone.Location.Y + Zone.Size; y++)
                        {
                            if ((x < 0) || (x >= Width) || (y < 0) || (y >= Height)) continue;
                            if (Zone.Mine == 0)
                                Mine[x, y].Mine = null;
                            else
                                Mine[x, y].Mine = Settings.MineSetList[Zone.Mine - 1];
                        }
                }
            }
        }

        public Cell GetCell(Point location)
        {
            return Cells[location.X, location.Y];
        }

        public Cell GetCell(int x, int y)
        {
            return Cells[x, y];
        }

        public bool ValidPoint(Point location)
        {
            return location.X >= 0 && location.X < Width && location.Y >= 0 && location.Y < Height && GetCell(location).Valid;
        }
        public bool ValidPoint(int x, int y)
        {
            return x >= 0 && x < Width && y >= 0 && y < Height && GetCell(x, y).Valid;
        }

        // 【门已移除】原 CheckDoorOpen(Point) / 每帧遍历 Doors 广播关门 一并删除：
        // 原始传奇地图数据不含门信息（dat 每格仅 4-bit 碰撞标志 + zipmap 瓦片整图），
        // 门是老 .map 格式的 DoorIndex/DoorOffset 遗留，服务端不再有任何门状态机。

        public void Process()
        {
            ProcessRespawns();

            if ((Info.Lightning) && Envir.Time > LightningTime)
            {
                LightningTime = Envir.Time + Envir.Random.Next(3000, 15000);
                for (int i = Players.Count - 1; i >= 0; i--)
                {
                    PlayerObject player = Players[i];
                    Point location;
                    if (Envir.Random.Next(4) == 0)
                    {
                        location = player.CurrentLocation;          
                    }
                    else
                        location = new Point(player.CurrentLocation.X - 10 + Envir.Random.Next(20), player.CurrentLocation.Y - 10 + Envir.Random.Next(20));

                    if (!ValidPoint(location)) continue;

                    SpellObject lightning = new SpellObject
                    {
                        Spell = Spell.无,
                        Value = Envir.Random.Next(Info.LightningDamage),
                        ExpireTime = Envir.Time + (1000),
                        TickSpeed = 500,
                        Caster = null,
                        CurrentLocation = location,
                        CurrentMap = this,
                        Direction = MirDirection.Up
                    };
                    AddObject(lightning);
                    lightning.Spawned();
                }
            }

            if ((Info.Fire) && Envir.Time > FireTime)
            {
                FireTime = Envir.Time + Envir.Random.Next(3000, 15000);
                for (int i = Players.Count - 1; i >= 0; i--)
                {
                    PlayerObject player = Players[i];
                    Point location;
                    if (Envir.Random.Next(4) == 0)
                    {
                        location = player.CurrentLocation;

                    }
                    else
                        location = new Point(player.CurrentLocation.X - 10 + Envir.Random.Next(20), player.CurrentLocation.Y - 10 + Envir.Random.Next(20));

                    if (!ValidPoint(location)) continue;

                    SpellObject lightning = new SpellObject
                    {
                        Spell = Spell.无,
                        Value = Envir.Random.Next(Info.FireDamage),
                        ExpireTime = Envir.Time + (1000),
                        TickSpeed = 500,
                        Caster = null,
                        CurrentLocation = location,
                        CurrentMap = this,
                        Direction = MirDirection.Up
                    };
                    AddObject(lightning);
                    lightning.Spawned();
                }
            }

            for (int i = 0; i < ActionList.Count; i++)
            {
                if (Envir.Time < ActionList[i].Time) continue;
                Process(ActionList[i]);
                ActionList.RemoveAt(i);
            }
        }

        private void ProcessRespawns()
        {
            bool Success = true;
            for (int i = 0; i < Respawns.Count; i++)
            {
                MapRespawn respawn = Respawns[i];
                if ((respawn.Info.RespawnTicks != 0) && (Envir.RespawnTick.CurrentTickcounter < respawn.NextSpawnTick)) continue;
                if ((respawn.Info.RespawnTicks == 0) && (Envir.Time < respawn.RespawnTime)) continue;

                if (respawn.Count < (respawn.Info.Count * Envir.SpawnMultiplier))
                {
                    int count = (respawn.Info.Count * Envir.SpawnMultiplier) - respawn.Count;

                    for (int c = 0; c < count; c++)
                        Success = respawn.Spawn();
                }
                if (Success)
                {
                    respawn.ErrorCount = 0;
                    long delay = Math.Max(1, respawn.Info.Delay - respawn.Info.RandomDelay + Envir.Random.Next(respawn.Info.RandomDelay * 2));
                    respawn.RespawnTime = Envir.Time + (delay * Settings.Minute);
                    if (respawn.Info.RespawnTicks != 0)
                    {
                        respawn.NextSpawnTick = Envir.RespawnTick.CurrentTickcounter + (ulong)respawn.Info.RespawnTicks;
                        if (respawn.NextSpawnTick > long.MaxValue)//since nextspawntick is ulong this simple thing allows an easy way of preventing the counter from overflowing
                            respawn.NextSpawnTick -= long.MaxValue;
                    }
                }
                else
                {
                    respawn.RespawnTime = Envir.Time + 1 * Settings.Minute; // each time it fails to spawn, give it a 1 minute cooldown
                    if (respawn.ErrorCount < 5)
                        respawn.ErrorCount++;
                    else
                    {
                        if (respawn.ErrorCount == 5)
                        {
                            respawn.ErrorCount++;

                            Logger.GetLogger(LogType.Spawn).Info($"Failed to spawn: " +
                                $"mapindex: {respawn.Map.Info.Index}, " +
                                $"mob info: index: {respawn.Info.MonsterIndex}, " +
                                $"name: {respawn.Monster.Name}, " +
                                $"spawncoords ({respawn.Info.Location.X}:{respawn.Info.Location.Y}), " +
                                $"range {respawn.Info.Spread}");
                        }

                    }
                }
            }
        }

        public void Process(DelayedAction action)
        {
            switch (action.Type)
            {
                case DelayedType.Magic:
                    {
                        // 技能结算完立即清掉施法者身上临时设置的飘血 id，避免污染下一次普攻。
                        HumanObject caster = action.Params.Length > 0 ? action.Params[0] as HumanObject : null;
                        try
                        {
                            CompleteMagic(action.Params);
                        }
                        finally
                        {
                            if (caster != null)
                            {
                                caster.CurrentDamageId = 0;
                            }
                        }
                    }
                    break;
                case DelayedType.Spawn:
                    MapObject obj = (MapObject)action.Params[0];

                    switch(obj.Race)
                    {
                        case ObjectType.Monster:
                            {
                                MonsterObject mob = (MonsterObject)action.Params[0];
                                mob.Spawn(this, (Point)action.Params[1]);
                                if (action.Params.Length > 2) ((MonsterObject)action.Params[2]).SlaveList.Add(mob);
                            }
                            break;
                        case ObjectType.Spell:
                            {
                                SpellObject spell = (SpellObject)action.Params[0];
                                AddObject(spell);
                                spell.Spawned();
                            }
                            break;
                    }
                    break;
            }
        }

         /**
         * return the coordinates of effect coordinates within an n x n square (n should be odd number. i.e. 3x3, 5x5, 7x7)
         * then use GetCell() in Map.cs to retrive real objects
         * default 3x3
         */
        public static List<Point> GetPointsInEffectiveSquare(Point location, int mapWidth, int mapHeight, int squareEdgeLength = 3)
        {
            var pointsWithinTheMap = new List<Point>();
            int fallBackSpread = 1;
            int spread;
            if (squareEdgeLength > 1)
            {
                spread = (int)((squareEdgeLength - 1) / 2);
            } else
            {
                spread = fallBackSpread; // 3x3
            }

            for (int y = location.Y - spread; y <= location.Y + spread; y++)
            {
                if (y < 0) continue;
                if (y >= mapHeight) break;

                for (int x = location.X - spread; x <= location.X + spread; x++)
                {
                    if (x < 0) continue;
                    if (x >= mapWidth) break;
                    pointsWithinTheMap.Add(new Point(x, y));
                }
            }
            return pointsWithinTheMap;
        }

        private void CompleteMagic(IList<object> data)
        {
            bool train = false;
            bool show = false;
            HumanObject player = (HumanObject)data[0];
            MagicInfoRunItem magic = (MagicInfoRunItem)data[1];

            if (player == null || player.Info == null || player.Node == null)
            {
                MessageQueue.Enqueue($"[伤害诊断] CompleteMagic 提前返回: player={(player == null ? "null" : "OK")} info={(player != null && player.Info == null ? "null" : "OK")} node={(player != null && player.Node == null ? "null" : "OK")} spell={magic?.Spell}");
                return;
            }

            // 地图级技能（开天斩/逐日剑法/地狱火等由 CurrentMap.ActionList 结算）在 Attacked() 里
            // 要用 attacker.CurrentDamageId 决定飘血图标；这里按本次技能设置并在结算完清零，
            // 否则会残留上一次的 id，表现为"伤害到了但飘血图标不对/看不到"。
            player.CurrentDamageId = magic != null && magic.Info != null ? OriginSkillData.GetPiaozi(magic.Info) : 0;

            int value, value2;
            Point location;
            Cell cell;
            MirDirection dir;
            MonsterObject monster;
            Point front;
            switch (magic.Spell)
            {

                #region HellFire

                case Spell.地狱火: // 地狱火
                    value = (int)data[2];
                    dir = (MirDirection)data[4];
                    location = Functions.PointMove((Point)data[3], dir, 1);
                    int count = (int)data[5] - 1;

                    if (!ValidPoint(location)) return;

                    if (count > 0)
                    {
                        DelayedAction action = new DelayedAction(DelayedType.Magic, Envir.Time + 100, player, magic, value, location, dir, count);
                        ActionList.Add(action);
                    }

                    cell = GetCell(location);

                    if (cell.Objects == null) return;

                    for (int i = 0; i < cell.Objects.Count; i++)
                    {
                        MapObject target = cell.Objects[i];
                        switch (target.Race)
                        {
                            case ObjectType.Monster:
                            case ObjectType.Player:
                                //Only targets
                                if (target.IsAttackTarget(player))
                                {
                                    if (target.Attacked(player, value, DefenceType.MAC, false) > 0)
                                        train = true;
                                    break;
                                }
                                break;
                        }
                    }
                    break;

                #endregion

                #region SummonSkeleton, SummonShinsu, SummonHolyDeva, ArcherSummons

                case Spell.召唤骷髅: // 召唤骷髅
                case Spell.召唤神兽: // 召唤神兽
                case Spell.召唤骨龙: // 召唤骨龙
                    // 召唤兽的 Spawn + Pets.Add 在此完成（施法端 HumanObject.SummonXxx 故意没 Pets.Add）。
                    // 这里原本是空 case，fall-through 到下面冰咆哮的 (int)data[2]，
                    // 把 MonsterObject 强转成 int 导致服务端崩溃。
                    monster = (MonsterObject)data[2];
                    front = (Point)data[3];

                    if (monster.Master == null || monster.Master.Dead)
                    {
                        break;
                    }

                    if (ValidPoint(front))
                    {
                        monster.Spawn(this, front);
                    }
                    else
                    {
                        monster.Spawn(player.CurrentMap, player.CurrentLocation);
                    }

                    monster.Master.Pets.Add(monster);
                    break;
                #endregion

                #region FireBang, IceStorm

                case Spell.冰咆哮: // 冰咆哮
                case Spell.爆裂火焰: // 爆裂火焰
                    value = (int)data[2];
                    location = (Point)data[3];

                    for (int y = location.Y - 1; y <= location.Y + 1; y++)
                    {
                        if (y < 0) continue;
                        if (y >= Height) break;

                        for (int x = location.X - 1; x <= location.X + 1; x++)
                        {
                            if (x < 0) continue;
                            if (x >= Width) break;

                            cell = GetCell(x, y);

                            if (!cell.Valid || cell.Objects == null) continue;

                            for (int i = 0; i < cell.Objects.Count; i++)
                            {
                                MapObject target = cell.Objects[i];
                                switch (target.Race)
                                {
                                    case ObjectType.Monster:
                                    case ObjectType.Player:
                                        //Only targets
                                        if (target.IsAttackTarget(player))
                                        {
                                            if (target.Attacked(player, value, DefenceType.MAC, false) > 0)
                                                train = true;
                                        }
                                        break;
                                }
                            }

                        }

                    }

                    break;

                #endregion

                #region MassHiding

                case Spell.集体隐身术: // 集体隐身术
                    value = (int)data[2];
                    location = (Point)data[3];

                    for (int y = location.Y - 1; y <= location.Y + 1; y++)
                    {
                        if (y < 0) continue;
                        if (y >= Height) break;

                        for (int x = location.X - 1; x <= location.X + 1; x++)
                        {
                            if (x < 0) continue;
                            if (x >= Width) break;

                            cell = GetCell(x, y);

                            if (!cell.Valid || cell.Objects == null) continue;

                            for (int i = 0; i < cell.Objects.Count; i++)
                            {
                                MapObject target = cell.Objects[i];

                                if (target.Node == null) continue;

                                switch (target.Race)
                                {
                                    case ObjectType.Monster:
                                    case ObjectType.Player:
                                        //Only targets
                                        if (target.IsFriendlyTarget(player))
                                        {
                                            target.AddBuff(BuffType.Hiding, player, (Settings.Second * value), new Stats());
                                            target.OperateTime = 0;
                                            train = true;
                                        }
                                        break;
                                }
                            }

                        }

                    }

                    break;

                #endregion

                #region SoulShield, BlessedArmour

                case Spell.幽灵盾: // 幽灵盾
                case Spell.神圣战甲术: // 神圣战甲术
                    value = (int)data[2];
                    location = (Point)data[3];
                    BuffType type = magic.Spell == Spell.幽灵盾 ? BuffType.SoulShield : BuffType.BlessedArmour;

                    for (int y = location.Y - 3; y <= location.Y + 3; y++)
                    {
                        if (y < 0) continue;
                        if (y >= Height) break;

                        for (int x = location.X - 3; x <= location.X + 3; x++)
                        {
                            if (x < 0) continue;
                            if (x >= Width) break;

                            cell = GetCell(x, y);

                            if (!cell.Valid || cell.Objects == null) continue;

                            for (int i = 0; i < cell.Objects.Count; i++)
                            {
                                MapObject target = cell.Objects[i];

                                if (target.Node == null) continue;

                                switch (target.Race)
                                {
                                    case ObjectType.Monster:
                                    case ObjectType.Player:
                                        //Only targets
                                        if (target.IsFriendlyTarget(player))
                                        {
                                            var stats = new Stats
                                            {
                                                [type == BuffType.SoulShield ? Stat.MaxMAC : Stat.MaxAC] = target.Level / 7 + 4
                                            };

                                            target.AddBuff(type, player, Settings.Second * value, stats);
                                            target.OperateTime = 0;
                                            train = true;
                                        }
                                        break;
                                }
                            }

                        }

                    }

                    break;

                #endregion

                #region FireWall

                case Spell.火墙: // 火墙
                    value = (int)data[2];
                    location = (Point)data[3];

                    int castId = 0;
                    if (data.Count >= 5 && data[4] is int ci) castId = ci;

                    player.LevelMagic(magic);

                    if (ValidPoint(location))
                    {
                        cell = GetCell(location);

                        bool cast = true;
                        if (cell.Objects != null)
                            for (int o = 0; o < cell.Objects.Count; o++)
                            {
                                MapObject target = cell.Objects[o];
                                if (target.Race != ObjectType.Spell || ((SpellObject)target).Spell != Spell.火墙) continue;

                                cast = false;
                                break;
                            }

                        if (cast)
                        {
                            SpellObject ob = new SpellObject
                            {
                                Spell = Spell.火墙,
                                Value = value,
                                ExpireTime = Envir.Time + (10 + value / 2) * 1000,
                                TickSpeed = 2000,
                                Caster = player,
                                CurrentLocation = location,
                                CurrentMap = this,
                                CastInstanceId = castId
                            };
                            AddObject(ob);
                            ob.Spawned();
                        }
                    }

                    dir = MirDirection.Up;
                    for (int i = 0; i < 4; i++)
                    {
                        location = Functions.PointMove((Point)data[3], dir, 1);
                        dir += 2;

                        if (!ValidPoint(location)) continue;

                        cell = GetCell(location);
                        bool cast = true;

                        if (cell.Objects != null)
                            for (int o = 0; o < cell.Objects.Count; o++)
                            {
                                MapObject target = cell.Objects[o];
                                if (target.Race != ObjectType.Spell || ((SpellObject)target).Spell != Spell.火墙) continue;

                                cast = false;
                                break;
                            }

                        if (!cast) continue;

                        SpellObject ob = new SpellObject
                        {
                            Spell = Spell.火墙,
                            Value = value,
                            ExpireTime = Envir.Time + (10 + value / 2) * 1000,
                            TickSpeed = 2000,
                            Caster = player,
                            CurrentLocation = location,
                            CurrentMap = this,
                            CastInstanceId = castId
                        };
                        AddObject(ob);
                        ob.Spawned();
                    }

                    break;

                #endregion

                #region Lightning

                case Spell.疾光电影: // 疾光电影
                    value = (int)data[2];
                    location = (Point)data[3];
                    dir = (MirDirection)data[4];

                    // 原始传奇 5config.skill[12101].areaDis=9 是直线射程（格数），不再硬编码 6。
                    // 配置缺失/非法直接抛异常，不静默兜底（遵守项目准则：数据异常不静默）。
                    int lightningRange = magic != null && magic.Info != null ? magic.Info.areaDis : 0;
                    if (lightningRange <= 0)
                    {
                        throw new System.InvalidOperationException(
                            $"[疾光电影] 技能 {magic?.Spell} 的 areaDis 配置无效：{lightningRange}");
                    }
                    for (int i = 0; i < lightningRange; i++)
                    {
                        location = Functions.PointMove(location, dir, 1);

                        if (!ValidPoint(location)) continue;

                        cell = GetCell(location);

                        if (cell.Objects == null) continue;

                        for (int o = 0; o < cell.Objects.Count; o++)
                        {
                            MapObject target = cell.Objects[o];
                            if (target.Race != ObjectType.Player && target.Race != ObjectType.Monster) continue;

                            if (!target.IsAttackTarget(player)) continue;
                            if (target.Attacked(player, value, DefenceType.MAC, false) > 0)
                                train = true;
                            break;
                        }
                    }

                    break;

                #endregion

                #region HeavenlySword

                case Spell.开天斩: // 开天斩
                    value = (int)data[2];
                    location = (Point)data[3];
                    dir = (MirDirection)data[4];
                    int hewenHit = 0;
                    int hewenDealt = 0;

                    for (int i = 0; i < 3; i++)
                    {
                        location = Functions.PointMove(location, dir, 1);

                        if (!ValidPoint(location)) continue;

                        cell = GetCell(location);

                        if (cell.Objects == null) continue;

                        for (int o = 0; o < cell.Objects.Count; o++)
                        {
                            MapObject target = cell.Objects[o];
                            if (target.Race != ObjectType.Player && target.Race != ObjectType.Monster) continue;

                            if (!target.IsAttackTarget(player)) continue;
                            // 开天斩是战士物理技能，伤害按 DC 计算，必须走物理防御 AC；
                            // 用 MAC 会被怪物魔防减免，表现为"技能放了却几乎不掉血"。
                            int dealt = target.Attacked(player, value, DefenceType.AC, false);
                            if (dealt > 0)
                            {
                                train = true;
                                hewenHit++;
                                hewenDealt += dealt;
                                MessageQueue.Enqueue($"[伤害诊断] 开天斩命中格{i + 1} 目标={target.Name} 投出={value} 实伤={dealt}");
                            }
                            break;
                        }
                    }
                    MessageQueue.Enqueue($"[伤害诊断] 开天斩结算完毕 投出={value} 命中数={hewenHit} 总实伤={hewenDealt}");

                    break;

                #endregion

                #region MassHealing

                case Spell.群体治愈术: // 群体治愈术
                    value = (int)data[2];
                    location = (Point)data[3];

                    for (int y = location.Y - 1; y <= location.Y + 1; y++)
                    {
                        if (y < 0) continue;
                        if (y >= Height) break;

                        for (int x = location.X - 1; x <= location.X + 1; x++)
                        {
                            if (x < 0) continue;
                            if (x >= Width) break;

                            cell = GetCell(x, y);

                            if (!cell.Valid || cell.Objects == null) continue;

                            for (int i = 0; i < cell.Objects.Count; i++)
                            {
                                MapObject target = cell.Objects[i];
                                switch (target.Race)
                                {
                                    case ObjectType.Monster:
                                    case ObjectType.Player:
                                        //Only targets
                                        if (target.IsFriendlyTarget(player))
                                        {
                                            if (target.Health >= target.MaxHealth) continue;
                                            target.HealAmount = (ushort)Math.Min(ushort.MaxValue, target.HealAmount + value);
                                            target.OperateTime = 0;
                                            train = true;
                                        }
                                        break;
                                }
                            }

                        }

                    }

                    break;

                #endregion

                #region ThunderStorm

                case Spell.地狱雷光: // 地狱雷光

                #endregion

                #region ThunderStorm (狂雷紫电)

                case Spell.狂雷紫电: // 狂雷紫电：5config[12161] aoe=1/areaDis=1/maxtarget=4，
                    // 落点周围 areaDis 半径内最多 maxtarget 个敌对目标受 MAC 伤害；
                    // 落点中心格目标额外麻痹（原始描述"晕眩中心目标"，buff 90020501 的 extraParam 末段=124）。
                    value = (int)data[2];
                    location = (Point)data[3];
                    int thunderRadius = magic != null && magic.Info != null ? magic.Info.areaDis : 0;
                    int thunderMaxTargets = magic != null && magic.Info != null ? magic.Info.maxtarget : 0;
                    if (thunderRadius <= 0 || thunderMaxTargets <= 0)
                    {
                        throw new System.InvalidOperationException(
                            $"[狂雷紫电] 技能 {magic?.Spell} 的区域配置无效：areaDis={thunderRadius}, maxtarget={thunderMaxTargets}");
                    }
                    // 麻痹时长来自技能当前等级 buffers 指向的眩晕 buff（extraParam 末段 buff id 的 totalTime），
                    // 通过 OriginSkillData 读 5config；读不到直接抛异常，不静默兜底。
                    int stunMs = OriginSkillData.GetStunDurationMs(magic.Info, magic.Level);
                    if (stunMs <= 0)
                    {
                        throw new System.InvalidOperationException(
                            $"[狂雷紫电] 技能 {magic.Spell} 的眩晕 buff 时长无效：{stunMs}");
                    }
                    int stunTicks = Math.Max(1, stunMs / 1000);

                    List<MapObject> thunderTargets = new List<MapObject>();
                    for (int y = location.Y - thunderRadius; y <= location.Y + thunderRadius; y++)
                    {
                        if (y < 0) continue;
                        if (y >= Height) break;

                        for (int x = location.X - thunderRadius; x <= location.X + thunderRadius; x++)
                        {
                            if (x < 0) continue;
                            if (x >= Width) break;

                            cell = GetCell(x, y);
                            if (!cell.Valid || cell.Objects == null) continue;

                            for (int i = 0; i < cell.Objects.Count; i++)
                            {
                                MapObject target = cell.Objects[i];
                                if (target.Race != ObjectType.Player && target.Race != ObjectType.Monster) continue;
                                if (!target.IsAttackTarget(player)) continue;
                                if (!thunderTargets.Contains(target)) thunderTargets.Add(target);
                            }
                        }
                    }

                    // 中心格目标优先吃麻痹：按到落点的距离排序，取最近的一个。
                    MapObject thunderCenterTarget = thunderTargets
                        .OrderBy(o => Functions.MaxDistance(o.CurrentLocation, location))
                        .FirstOrDefault();

                    foreach (MapObject target in thunderTargets.Take(thunderMaxTargets))
                    {
                        if (target.Attacked(player, value, DefenceType.MAC, false) > 0) train = true;
                        if (target == thunderCenterTarget)
                        {
                            target.ApplyPoison(new Poison
                            {
                                PType = PoisonType.Paralysis,
                                Duration = stunTicks,
                                TickSpeed = 1000
                            }, player);
                            target.OperateTime = 0;
                        }
                    }

                    break;

                #endregion

                #region MoonMist


                #endregion

                #region LionRoar

                case Spell.狮子吼: // 狮子吼
                    location = (Point)data[2];

                    for (int y = location.Y - 2; y <= location.Y + 2; y++)
                    {
                        if (y < 0) continue;
                        if (y >= Height) break;

                        for (int x = location.X - 2; x <= location.X + 2; x++)
                        {
                            if (x < 0) continue;
                            if (x >= Width) break;

                            cell = GetCell(x, y);

                            if (!cell.Valid || cell.Objects == null) continue;

                            for (int i = 0; i < cell.Objects.Count; i++)
                            {
                                MapObject target = cell.Objects[i];
                                if (target.Race != ObjectType.Monster) continue;
                                //Only targets
                                if (!target.IsAttackTarget(player) || player.Level + 3 < target.Level) continue;
                                target.ApplyPoison(new Poison { PType = PoisonType.LRParalysis, Duration = magic.Level + 2, TickSpeed = 1000 }, player);
                                target.OperateTime = 0;
                                train = true;
                            }

                        }

                    }

                    break;

                #endregion

                #region PoisonCloud


                #endregion

                #region IceThrust


                #endregion

                #region SlashingBurst

                case Spell.逐日剑法: // 逐日剑法
                    value = (int)data[2];
                    location = (Point)data[3];
                    dir = (MirDirection)data[4];
                    count = (int)data[5];
                    int burstHit = 0;
                    int burstDealt = 0;

                    for (int i = 0; i < count; i++)
                    {
                        location = Functions.PointMove(location, dir, 1);

                        if (!ValidPoint(location)) continue;

                        cell = GetCell(location);

                        if (cell.Objects == null) continue;

                        for (int o = 0; o < cell.Objects.Count; o++)
                        {
                            MapObject target = cell.Objects[o];
                            if (target.Race != ObjectType.Player && target.Race != ObjectType.Monster) continue;

                            if (!target.IsAttackTarget(player)) continue;
                            int dealt = target.Attacked(player, value, DefenceType.AC, false);
                            if (dealt > 0)
                            {
                                train = true;
                                burstHit++;
                                burstDealt += dealt;
                                MessageQueue.Enqueue($"[伤害诊断] 逐日剑法命中格{i + 1} 目标={target.Name} 投出={value} 实伤={dealt}");
                            }
                            break;
                        }
                    }
                    MessageQueue.Enqueue($"[伤害诊断] 逐日剑法结算完毕 投出={value} 命中数={burstHit} 总实伤={burstDealt}");
                    break;

                #endregion

                #region Mirroring

                case Spell.分身术: // 分身术
                    monster = (MonsterObject)data[2];
                    front = (Point)data[3];
                    bool finish = (bool)data[4];

                    if (finish)
                    {
                        monster.Die();
                        return;
                    };

                    if (ValidPoint(front))
                        monster.Spawn(this, front);
                    else
                        monster.Spawn(player.CurrentMap, player.CurrentLocation);
                    break;

                #endregion

                #region Blizzard


                #endregion

                #region MeteorStrike

                case Spell.流星火雨: // 流星火雨
                    value = (int)data[2];
                    location = (Point)data[3];

                    train = true;
                    show = true;

                    for (int y = location.Y - 2; y <= location.Y + 2; y++)
                    {
                        if (y < 0) continue;
                        if (y >= Height) break;

                        for (int x = location.X - 2; x <= location.X + 2; x++)
                        {
                            if (x < 0) continue;
                            if (x >= Width) break;

                            cell = GetCell(x, y);

                            if (!cell.Valid) continue;

                            bool cast = true;
                            if (cell.Objects != null)
                                for (int o = 0; o < cell.Objects.Count; o++)
                                {
                                    MapObject target = cell.Objects[o];
                                    if (target.Race != ObjectType.Spell || ((SpellObject)target).Spell != Spell.流星火雨) continue;

                                    cast = false;
                                    break;
                                }

                            if (!cast) continue;

                            SpellObject ob = new SpellObject
                            {
                                Spell = Spell.流星火雨,
                                Value = value,
                                ExpireTime = Envir.Time + 3000,
                                TickSpeed = 440,
                                Caster = player,
                                CurrentLocation = new Point(x, y),
                                CastLocation = location,
                                Show = show,
                                CurrentMap = this,
                                StartTime = Envir.Time + 800,
                            };

                            show = false;

                            AddObject(ob);
                            ob.Spawned();
                        }
                    }

                    break;

                #endregion

                #region TrapHexagon

                case Spell.困魔咒_13111: // 困魔咒
                    value = (int)data[2];
                    location = (Point)data[3];

                    MonsterObject centerTarget = null;

                    for (int y = location.Y - 1; y <= location.Y + 1; y++)
                    {
                        if (y < 0) continue;
                        if (y >= Height) break;

                        for (int x = location.X - 1; x <= location.X + 1; x++)
                        {
                            if (x < 0) continue;
                            if (x >= Width) break;

                            cell = GetCell(x, y);

                            if (!cell.Valid || cell.Objects == null) continue;

                            for (int i = 0; i < cell.Objects.Count; i++)
                            {
                                MapObject target = cell.Objects[i];

                                if (y == location.Y && x == location.X && target.Race == ObjectType.Monster)
                                {
                                    centerTarget = (MonsterObject)target;
                                }
                                
                                switch (target.Race)
                                {
                                    case ObjectType.Monster:
                                        if (target == null || !target.IsAttackTarget(player) || target.Node == null || target.Level > player.Level + 2) continue;

                                        MonsterObject mobTarget = (MonsterObject)target;

                                        if (centerTarget == null) centerTarget = mobTarget;

                                        mobTarget.ShockTime = Envir.Time + value;
                                        mobTarget.Target = null;
                                        break;
                                }
                            }

                        }
                    }

                    if (centerTarget == null) return;

                    for (byte i = 0; i < 8; i += 2)
                    {
                        Point startpoint = Functions.PointMove(location, (MirDirection)i, 2);
                        for (byte j = 0; j <= 4; j += 4)
                        {
                            MirDirection spawndirection = i == 0 || i == 4 ? MirDirection.Right : MirDirection.Up;
                            Point spawnpoint = Functions.PointMove(startpoint, spawndirection + j, 1);
                            if (spawnpoint.X <= 0 || spawnpoint.X > centerTarget.CurrentMap.Width) continue;
                            if (spawnpoint.Y <= 0 || spawnpoint.Y > centerTarget.CurrentMap.Height) continue;
                            SpellObject ob = new SpellObject
                            {
                                Spell = Spell.困魔咒_13111,
                                ExpireTime = Envir.Time + value,
                                TickSpeed = 100,
                                Caster = player,
                                CurrentLocation = spawnpoint,
                                CastLocation = location,
                                CurrentMap = centerTarget.CurrentMap,
                                Target = centerTarget,
                            };

                            centerTarget.CurrentMap.AddObject(ob);
                            ob.Spawned();
                        }
                    }

                    train = true;

                    break;

                #endregion

                #region Curse


                #endregion

                #region ExplosiveTrap


                #endregion

                #region Plague


                #endregion

                #region Trap

                case Spell.玄冰刃: // 陷阱
                    value = (int)data[2];
                    //location = (Point)data[3];
                    MapObject originalTarget = (MapObject)data[3];
                    location = originalTarget.CurrentLocation;
                    MonsterObject selectTarget = null;

                    if (!ValidPoint(location)) break;

                    cell = GetCell(location);

                    if (!cell.Valid || cell.Objects == null) break;

                    for (int i = 0; i < cell.Objects.Count; i++)
                    {
                        MapObject target = cell.Objects[i];
                        if (target.Race == ObjectType.Monster)
                        {
                            selectTarget = (MonsterObject)target;

                            if (selectTarget == null || !selectTarget.IsAttackTarget(player) || selectTarget.Node == null || selectTarget.Level >= player.Level + 2) continue;
                            selectTarget.ShockTime = Envir.Time + value;
                            selectTarget.Target = null;
                            break;
                        }
                    }

                    if (selectTarget == null) return;

                    if (location.X <= 0 || location.X > selectTarget.CurrentMap.Width) break;
                    if (location.Y <= 0 || location.Y > selectTarget.CurrentMap.Height) break;
                    SpellObject spellOb = new SpellObject
                    {
                        Spell = Spell.玄冰刃,
                        ExpireTime = Envir.Time + value,
                        TickSpeed = 100,
                        Caster = player,
                        CurrentLocation = location,
                        CastLocation = location,
                        CurrentMap = selectTarget.CurrentMap,
                        Target = selectTarget,
                    };

                    selectTarget.CurrentMap.AddObject(spellOb);
                    spellOb.Spawned();

                    train = true;
                    break;

                #endregion

                #region OneWithNature


                #endregion

                #region Portal


                #endregion

                #region DelayedExplosion


                #endregion

                #region BattleCry

                #endregion
                #region HealingCircle


                    #endregion
        }

            if (train)
                player.LevelMagic(magic);

        }

        public void AddObject(MapObject ob)
        {
            if (ob.Race == ObjectType.Player)
            {
                Players.Add((PlayerObject)ob);
            }

            if (ob.Race == ObjectType.Merchant) NPCs.Add((NPCObject)ob);
            if (ob.Race == ObjectType.Spell) Spells.Add((SpellObject)ob);

            GetCell(ob.CurrentLocation).Add(ob);
        }

        public void RemoveObject(MapObject ob)
        {
            if (ob.Race == ObjectType.Player) Players.Remove((PlayerObject)ob);
            if (ob.Race == ObjectType.Merchant) NPCs.Remove((NPCObject)ob);
            if (ob.Race == ObjectType.Spell) Spells.Remove((SpellObject)ob);

            GetCell(ob.CurrentLocation).Remove(ob);
        }


        public SafeZoneInfo GetSafeZone(Point location)
        {
            for (int i = 0; i < Info.SafeZones.Count; i++)
            {
                SafeZoneInfo szi = Info.SafeZones[i];
                int hx = szi.Size;
                int hy = szi.SizeY > 0 ? szi.SizeY : szi.Size;
                if (Functions.InRotatedRange(szi.Location, location, hx, hy, szi.Rotation))
                    return szi;
            }
            return null;
        }

        public List<SpellObject> GetSpellObjects(Spell spell ,MapObject caster)
        {
            List<SpellObject> spellObjects = new List<SpellObject>();

            for (int i = 0; i < Spells.Count; i++)
            {
                if (spell != Spells[i].Spell) continue;
                if (caster != null && Spells[i].Caster != caster) continue;

                spellObjects.Add(Spells[i]);
            }

            return spellObjects;
        }

        public ConquestObject GetConquest(Point location)
        {
            for (int i = 0; i < Conquest.Count; i++)
            {
                ConquestObject swi = Conquest[i];

                if ((swi.Info.FullMap || Functions.InRange(swi.Info.Location, location, swi.Info.Size)) && swi.WarIsOn)
                    return swi;
            }
            return null;
        }

        //public ConquestObject GetInnerConquest(Map map, Point location)
        //{
        //    for (int i = 0; i < Conquest.Count; i++)
        //    {
        //        ConquestObject swi = Conquest[i];
        //        if (map.Info.Index != swi.Info.MapIndex) continue;

        //        if (Functions.InRange(swi.Info.KingLocation, location, swi.Info.KingSize) && swi.WarIsOn)
        //            return swi;
        //    }
        //    return null;
        //}

        public void Broadcast(Packet p, Point location)
        {
            if (p == null) return;

            for (int i = Players.Count - 1; i >= 0; i--)
            {
                PlayerObject player = Players[i];

                if (Functions.InRange(location, player.CurrentLocation, Globals.DataRange))
                    player.Enqueue(p);                   
            }
        }

        public void BroadcastNPC(Packet p, Point location)
        {
            if (p == null) return;

            for (int i = Players.Count - 1; i >= 0; i--)
            {
                PlayerObject player = Players[i];

                if (Functions.InRange(location, player.CurrentLocation, Globals.DataRange))
                    player.Enqueue(p);

            }
        }


        public void Broadcast(Packet p, Point location, PlayerObject Player)
        {
            if (p == null) return;

            if (Functions.InRange(location, Player.CurrentLocation, Globals.DataRange))
            {
                Player.Enqueue(p);
            }    
        }
    }
    public class Cell
    {
        public static Cell LowWall { get { return new Cell { Attribute = CellAttribute.LowWall }; } }
        public static Cell HighWall { get { return new Cell { Attribute = CellAttribute.HighWall }; } }

        public bool Valid
        {
            get { return Attribute == CellAttribute.Walk; }
        }

        public List<MapObject> Objects = new List<MapObject>();
        public CellAttribute Attribute;
        public sbyte FishingAttribute = -1;

        public void Add(MapObject mapObject)
        {
            if (mapObject == null)
            {
                ReportCellIssue("Attempted to add a null MapObject to a Cell.");
                return;
            }

            if (Objects.Contains(mapObject))
            {
                ReportCellIssue($"Duplicate MapObject add detected for ObjectID {mapObject.ObjectID}.");
                return;
            }

            Objects.Add(mapObject);
        }
        public void Remove(MapObject mapObject)
        {
            if (mapObject == null)
            {
                ReportCellIssue("Attempted to remove a null MapObject from a Cell.");
                return;
            }

            if (!Objects.Remove(mapObject))
            {
                ReportCellIssue($"Failed to remove MapObject {mapObject.ObjectID} from Cell collection.");
            }
            // DO NOT set Objects = null; keep the list to avoid re-alloc
        }

        private static void ReportCellIssue(string message)
        {
            try
            {
                throw new System.InvalidOperationException(message);
            }
            catch (System.Exception ex)
            {
                MessageQueue.Instance.Enqueue(ex);
            }
        }
    }
    public class MapRespawn
    {
        protected static Envir Envir
        {
            get { return Envir.Main; }
        }

        public RespawnInfo Info;
        public MonsterInfoRunItem Monster;
        public Map Map;
        public int Count;
        public long RespawnTime;
        public ulong NextSpawnTick;
        public byte ErrorCount = 0;

        public List<RouteInfo> Route;
        public List<Point> WalkableCells;

        public MapRespawn(RespawnInfo info)
        {
            Info = info;
            Monster = Envir.GetMonsterInfo(info.MonsterIndex);

            LoadRoutes();
        }
        public bool Spawn()
        {
            MonsterObject ob = MonsterObject.GetMonster(Monster);
            if (ob == null) return true;

            MonsterType type = Settings.MonsterRarityEnabled
                ? MonsterRarityData.Roll(RandomProvider.GetThreadRandom())
                : MonsterType.Normal;

            ob.SetMonsterType(type);
            return ob.Spawn(this);
        }

        public void LoadRoutes()
        {
            Route = new List<RouteInfo>();

            if (string.IsNullOrEmpty(Info.RoutePath)) return;

            string fileName = Path.Combine(Settings.RoutePath, Info.RoutePath + ".txt");

            if (!File.Exists(fileName)) return;

            List<string> lines = File.ReadAllLines(fileName).ToList();

            foreach (string line in lines)
            {
                RouteInfo info = RouteInfo.FromText(line);

                if (info == null) continue;

                Route.Add(info);
            }
        }
    }
}

