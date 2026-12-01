using System.Collections.Generic;

namespace Web_Mir2.Shared
{
    // ConquestInfo.json 静态字段；坐标、守卫/城门/城墙等运行期对象在服务端 ConquestInfoRunItem。
    public sealed class ConquestInfoTable
    {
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
}
