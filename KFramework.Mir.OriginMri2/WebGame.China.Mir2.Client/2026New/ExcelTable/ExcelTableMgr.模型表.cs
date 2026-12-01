using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Web_Mir2.Shared;

// 调用方法按功能拆分；集合定义在主文件 ExcelTableMgr.cs。
public static partial class ExcelTableMgr
{
    public static bool TryGetModelInfo(int model, int action, [NotNullWhen(true)] out ModelInfoTable? info)
    {
        info = null;
        if (_config2?.modelInfo == null) return false;
        if (!_config2.modelInfo.TryGetValue(model.ToString(), out var byAction) || byAction == null) return false;
        if (!byAction.TryGetValue(action.ToString(), out var src) || src == null) return false;
        // 服务端移植 DTO（ExcelConfig.OriginModelInfoTable）→ 客户端 ModelInfoTable，字段一一对应。
        info = new ModelInfoTable
        {
            id = src.id, action = src.action, intval = src.intval,
            totaldir = src.totaldir, standx = src.standx, standy = src.standy
        };
        return true;
    }

    public static bool TryGetModelActions(int model, [NotNullWhen(true)] out List<int>? actions)
    {
        actions = null;
        if (_config2?.modelInfo == null) return false;
        if (!_config2.modelInfo.TryGetValue(model.ToString(), out var byAction) || byAction == null) return false;
        var list = new List<int>();
        foreach (var kv in byAction)
            if (kv.Value != null && int.TryParse(kv.Key, out int actionId)) list.Add(actionId);
        if (list.Count == 0) return false;
        actions = list;
        return true;
    }

}
