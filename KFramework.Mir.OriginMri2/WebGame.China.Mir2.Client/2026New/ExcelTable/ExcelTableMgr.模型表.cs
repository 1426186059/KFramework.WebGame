using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Web_Mir2.Shared;

// 调用方法按功能拆分；集合定义在主文件 ExcelTableMgr.cs。
// 2config.modelInfo 是「字符串 modelId → 字符串 actionId」两层字典（JSON 里有非数字 key，键类型不能改），
// 而绘制路径每帧都要查枢轴/帧间隔；直接查原表每次会 model.ToString() + action.ToString() +
// new ModelInfoTable 共 3 个分配。故配置就绪后一次性转成 (int,int) 键的只读缓存，之后查询零分配。
public static partial class ExcelTableMgr
{
    private static readonly Dictionary<(int Model, int Action), ModelInfoTable> _modelInfoByKey = new();
    private static readonly Dictionary<int, List<int>> _modelActionsByModel = new();
    private static volatile bool _modelInfoBuilt;
    private static readonly object _modelInfoBuildLock = new();

    // _config2 在 LoadAsync 里一次性赋值；未就绪时直接返回，下次调用再试。
    private static void EnsureModelInfoBuilt()
    {
        if (_modelInfoBuilt) return;
        lock (_modelInfoBuildLock)
        {
            if (_modelInfoBuilt) return;
            var table = _config2?.modelInfo;
            if (table == null) return;
            foreach (var byModel in table)
            {
                if (!int.TryParse(byModel.Key, out int model) || byModel.Value == null) continue;
                List<int> actions = null;
                foreach (var byAction in byModel.Value)
                {
                    if (!int.TryParse(byAction.Key, out int action)) continue;
                    var src = byAction.Value;
                    if (src == null) continue;
                    _modelInfoByKey[(model, action)] = new ModelInfoTable
                    {
                        id = src.id, action = src.action, intval = src.intval,
                        totaldir = src.totaldir, standx = src.standx, standy = src.standy
                    };
                    (actions ??= new List<int>()).Add(action);
                }
                if (actions != null) _modelActionsByModel[model] = actions;
            }
            _modelInfoBuilt = true;
        }
    }

    public static bool TryGetModelInfo(int model, int action, [NotNullWhen(true)] out ModelInfoTable? info)
    {
        EnsureModelInfoBuilt();
        if (_modelInfoByKey.TryGetValue((model, action), out var cached))
        {
            info = cached;
            return true;
        }
        info = null;
        return false;
    }

    public static bool TryGetModelActions(int model, [NotNullWhen(true)] out List<int>? actions)
    {
        EnsureModelInfoBuilt();
        if (_modelActionsByModel.TryGetValue(model, out var list) && list.Count > 0)
        {
            actions = list;   // 共享只读缓存，调用方仅遍历
            return true;
        }
        actions = null;
        return false;
    }
}
