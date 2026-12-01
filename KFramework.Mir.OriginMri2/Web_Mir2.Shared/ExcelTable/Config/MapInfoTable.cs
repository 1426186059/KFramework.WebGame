using System.Collections.Generic;

namespace Web_Mir2.Shared
{
    // MapInfo.json 的静态数据（只读）；运行期集合由服务端 MapInfoRunItem 从这些静态记录解析。
    public sealed class MapInfoTable
    {
        public List<SafeZoneData> SafeZones { get; set; } = new List<SafeZoneData>();
        public List<MovementData> Movements { get; set; } = new List<MovementData>();
        public List<RespawnData> Respawns { get; set; } = new List<RespawnData>();

        public int Index { get; set; }
        public string FileName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public ushort MiniMap { get; set; }
        public ushort BigMap { get; set; }
        public ushort Music { get; set; }
        public LightSetting Light { get; set; }
        public byte MapDarkLight { get; set; }
        public byte MineIndex { get; set; }
        public byte GTIndex { get; set; }

        public bool NoTeleport { get; set; }
        public bool NoReconnect { get; set; }
        public bool NoRandom { get; set; }
        public bool NoEscape { get; set; }
        public bool NoRecall { get; set; }
        public bool NoDrug { get; set; }
        public bool NoPosition { get; set; }
        public bool NoFight { get; set; }
        public bool NoThrowItem { get; set; }
        public bool NoDropPlayer { get; set; }
        public bool NoDropMonster { get; set; }
        public bool NoNames { get; set; }
        public bool NoMount { get; set; }
        public bool NeedBridle { get; set; }
        public bool Fight { get; set; }
        public bool NeedHole { get; set; }
        public bool Fire { get; set; }
        public bool Lightning { get; set; }
        public bool NoTownTeleport { get; set; }
        public bool NoReincarnation { get; set; }
        public bool GT { get; set; }
        public bool NoExperience { get; set; }
        public bool NoGroup { get; set; }
        public bool NoPets { get; set; }
        public bool NoIntelligentCreatures { get; set; }
        public bool RequiredGroup { get; set; }
        public bool FireWallLimit { get; set; }

        public int RequiredGroupSize { get; set; }
        public int FireWallCount { get; set; }

        public string NoReconnectMap { get; set; } = string.Empty;
        public int FireDamage { get; set; }
        public int LightningDamage { get; set; }

        public WeatherSetting WeatherParticles { get; set; } = WeatherSetting.None;
    }

    // ===== 地图集合的静态记录（JSON 原样；PointData 避免共享工程依赖 System.Drawing.Point）=====

    /// <summary>静态坐标（对应 JSON 里的 { X, Y }）。</summary>
    public sealed class PointData
    {
        public int X { get; set; }
        public int Y { get; set; }
    }

    /// <summary>安全区静态记录；运行期 SafeZoneInfo.Info 反向引用由 MapInfoRunItem 构造时建立。</summary>
    public sealed class SafeZoneData
    {
        public PointData Location { get; set; } = new PointData();
        public ushort Size { get; set; }
        public ushort SizeY { get; set; }
        public float Rotation { get; set; }
        public bool StartPoint { get; set; }
    }

    /// <summary>传送点静态记录。</summary>
    public sealed class MovementData
    {
        public int MapIndex { get; set; }
        public PointData Source { get; set; } = new PointData();
        public PointData Destination { get; set; } = new PointData();
        public bool NeedHole { get; set; }
        public bool NeedMove { get; set; }
        public bool ShowOnBigMap { get; set; }
        public int ConquestIndex { get; set; }
        public int Icon { get; set; }
    }

    /// <summary>刷怪点静态记录。</summary>
    public sealed class RespawnData
    {
        public int MonsterIndex { get; set; }
        public PointData Location { get; set; } = new PointData();
        public ushort Count { get; set; }
        public ushort Spread { get; set; }
        public ushort Delay { get; set; }
        public ushort RandomDelay { get; set; }
        public byte Direction { get; set; }
        public string RoutePath { get; set; } = string.Empty;
        public int RespawnIndex { get; set; }
        public bool SaveRespawnTime { get; set; }
        public ushort RespawnTicks { get; set; }
    }
}
