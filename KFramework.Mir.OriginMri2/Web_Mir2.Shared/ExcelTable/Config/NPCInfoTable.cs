using System.Collections.Generic;

namespace Web_Mir2.Shared
{
    // 原始传奇 NPC 内嵌配置：非 null 表示对话/功能数据直接来自配置表，不走 Envir/NPCs/*.txt。
    public sealed class NPCOriginSettings
    {
        public int OriginNpcId { get; set; }
        public string Title { get; set; } = "";
        public string Depiction { get; set; } = "";
        public string Button { get; set; } = "";
        public string Function { get; set; } = "";
        public string Deliver { get; set; } = "";
        public int StoreId { get; set; }
        public string OpenCondition { get; set; } = "";
        public string ShowCondition { get; set; } = "";
        public string Tips { get; set; } = "";
        public List<NPCPlacement> Placements { get; set; } = new List<NPCPlacement>();

        /// <summary>原始页游显示缩放百分比（3config.npc.scale），100 = 原尺寸。</summary>
        public int ScalePercent { get; set; } = 100;
    }

    public sealed class NPCPlacement
    {
        public int MapId { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public bool MapResolved { get; set; }
    }

    // NPCInfo.json 静态数据；坐标/颜色、CloneAt、发包与存档在服务端 NPCInfoRunItem。
    public sealed class NPCInfoTable
    {
        public ExcelTableVector2Int Location { get; set; } = new ExcelTableVector2Int();

        public int Index { get; set; }

        public string FileName { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string NameUI { get; set; } = string.Empty;

        public int MapIndex { get; set; }
        public ushort Rate { get; set; } = 100;
        public ushort Image { get; set; }

        public bool TimeVisible { get; set; }
        public byte HourStart { get; set; }
        public byte MinuteStart { get; set; }
        public byte HourEnd { get; set; }
        public byte MinuteEnd { get; set; } = 1;
        public short MinLev { get; set; }
        public short MaxLev { get; set; }
        public string DayofWeek { get; set; } = "";
        public string ClassRequired { get; set; } = "";
        public bool Sabuk { get; set; }
        public int FlagNeeded { get; set; }
        public int Conquest { get; set; }
        public bool ShowOnBigMap { get; set; }
        public int BigMapIcon { get; set; }
        public bool CanTeleportTo { get; set; }
        public bool ConquestVisible { get; set; } = true;

        public List<int> CollectQuestIndexes { get; set; } = new List<int>();
        public List<int> FinishQuestIndexes { get; set; } = new List<int>();

        public NPCOriginSettings OriginSettings { get; set; }
    }
}
