namespace Web_Mir2.Shared
{
    // MapInfo.json 静态字段；安全区/传送点/刷怪点/NPC 摆放等运行期集合在服务端 MapInfoRunItem。
    public class MapInfoTable
    {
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
}
