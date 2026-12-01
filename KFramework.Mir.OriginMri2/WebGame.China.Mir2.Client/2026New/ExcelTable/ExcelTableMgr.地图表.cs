using System.Diagnostics.CodeAnalysis;

// 调用方法按功能拆分；集合定义在主文件 ExcelTableMgr.cs。
public static partial class ExcelTableMgr
{
    /// <summary>
    /// 取某地图的背景音乐 fileId（5config.soundnormal[type=3][地图id].file）。
    /// 原始传奇 JS：AudioManager.playNormal(3, gd.map.curMapId) → soundnormal["3"][地图id].file，
    /// 再由 ResUrl.url(file,15) 得到 audio/{file}.mp3。无配置返回 false。
    /// </summary>
    public static bool TryGetMapBgm(int mapIndex, out int fileId)
    {
        fileId = 0;
        if (_config5?.soundnormal == null) return false;
        if (!_config5.soundnormal.TryGetValue("3", out var byIndex) || byIndex == null) return false;
        if (!byIndex.TryGetValue(mapIndex.ToString(), out var rec) || rec == null || rec.file <= 0) return false;
        fileId = rec.file;
        return true;
    }
}
