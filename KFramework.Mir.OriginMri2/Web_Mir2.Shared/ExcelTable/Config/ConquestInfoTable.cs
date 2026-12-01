using System.Collections.Generic;

namespace Web_Mir2.Shared
{
    // ConquestInfo.json 静态字段；运行期对象由服务端 ConquestInfoRunItem 从这些静态记录解析。
    public sealed class ConquestInfoTable
    {
        public ExcelTableVector2Int Location { get; set; } = new ExcelTableVector2Int();
        public ExcelTableVector2Int KingLocation { get; set; } = new ExcelTableVector2Int();
        public List<ConquestObjectData> ConquestGuards { get; set; } = new List<ConquestObjectData>();
        public List<ConquestObjectData> ConquestGates { get; set; } = new List<ConquestObjectData>();
        public List<ConquestObjectData> ConquestWalls { get; set; } = new List<ConquestObjectData>();
        public List<ConquestObjectData> ConquestSieges { get; set; } = new List<ConquestObjectData>();
        public List<ConquestObjectData> ConquestFlags { get; set; } = new List<ConquestObjectData>();
        public List<ConquestObjectData> ControlPoints { get; set; } = new List<ConquestObjectData>();

        public int Index { get; set; }
        public bool FullMap { get; set; }
        public ushort Size { get; set; }
        public string Name { get; set; }
        public int MapIndex { get; set; }
        public int PalaceIndex { get; set; }

        public List<int> ExtraMaps { get; set; } = new List<int>();

        public int GuardIndex { get; set; }
        public int GateIndex { get; set; }
        public int WallIndex { get; set; }
        public int SiegeIndex { get; set; }
        public int FlagIndex { get; set; }

        public byte StartHour { get; set; }
        public int WarLength { get; set; } = 60;

        public ConquestType Type { get; set; } = ConquestType.Request;
        public ConquestGame Game { get; set; } = ConquestGame.CapturePalace;

        public bool Monday { get; set; }
        public bool Tuesday { get; set; }
        public bool Wednesday { get; set; }
        public bool Thursday { get; set; }
        public bool Friday { get; set; }
        public bool Saturday { get; set; }
        public bool Sunday { get; set; }

        public ushort KingSize { get; set; }
        public int ControlPointIndex { get; set; }
    }

    /// <summary>攻城守卫/城门/城墙/旗帜的静态记录（Location + 通用字段）。</summary>
    public sealed class ConquestObjectData
    {
        public int Index { get; set; }
        public ExcelTableVector2Int Location { get; set; } = new ExcelTableVector2Int();
        public int MobIndex { get; set; }
        public string Name { get; set; } = string.Empty;
        public int RepairCost { get; set; }
        public string FileName { get; set; } = string.Empty;
    }
}
