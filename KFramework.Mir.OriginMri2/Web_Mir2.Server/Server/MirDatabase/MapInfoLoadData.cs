using System.Drawing;
using Web_Mir2.Shared;

namespace Server.MirDatabase
{
    /// <summary>
    /// MapInfo_Fix.json 的加载载体：静态标量来自 MapInfoTable，集合是运行期对象的初始数据。
    /// 反序列化后由 MapInfoRunItem 构造函数接管：静态部分进 Info(Table)，集合进 RunItem，
    /// 并在此刻回填 SafeZoneInfo.Info 反向引用（绝不回写配置表）。
    /// </summary>
    public sealed class MapInfoLoadData : MapInfoTable
    {
        public List<SafeZoneInfo> SafeZones { get; set; } = new List<SafeZoneInfo>();
        public List<MovementInfo> Movements { get; set; } = new List<MovementInfo>();
        public List<RespawnInfo> Respawns { get; set; } = new List<RespawnInfo>();
    }
}
