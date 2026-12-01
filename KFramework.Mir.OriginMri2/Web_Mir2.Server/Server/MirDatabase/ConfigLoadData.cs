using System.Drawing;
using Web_Mir2.Shared;

namespace Server.MirDatabase
{
    /// <summary>
    /// NPCInfo.json 的加载载体：静态标量来自 NPCInfoTable，Location/Colour 是运行期地图坐标与颜色。
    /// </summary>
    public sealed class NPCInfoLoadData : NPCInfoTable
    {
        public Point Location { get; set; }
        public Color Colour { get; set; }
    }

    /// <summary>
    /// ConquestInfo.json 的加载载体：静态标量来自 ConquestInfoTable，其余是运行期地图坐标/建筑/旗点集合。
    /// </summary>
    public sealed class ConquestInfoLoadData : ConquestInfoTable
    {
        public Point Location { get; set; }
        public Point KingLocation { get; set; }
        public List<ConquestArcherInfo> ConquestGuards { get; set; } = new List<ConquestArcherInfo>();
        public List<ConquestGateInfo> ConquestGates { get; set; } = new List<ConquestGateInfo>();
        public List<ConquestWallInfo> ConquestWalls { get; set; } = new List<ConquestWallInfo>();
        public List<ConquestSiegeInfo> ConquestSieges { get; set; } = new List<ConquestSiegeInfo>();
        public List<ConquestFlagInfo> ConquestFlags { get; set; } = new List<ConquestFlagInfo>();
        public List<ConquestFlagInfo> ControlPoints { get; set; } = new List<ConquestFlagInfo>();
    }
}
