// 移植自 Pikafish/src/ucioption.h、ucioption.cpp 与 engine.cpp 中的选项定义
using System.Globalization;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>UCI 选项集合，大小写不敏感，支持变更回调（热替换权重、调整 TT 大小）。</summary>
public sealed class UciOptions
{
    /// <summary>Hash 选项允许的最大值（MB）。</summary>
    public const int MaxHashMb = 33554432;
    /// <summary>EvalFile 选项的默认权重文件名。</summary>
    public const string EvalFileDefaultName = "pikafish.nnue";

    /// <summary>单个 UCI 选项的元数据与当前值。</summary>
    private sealed class Option
    {
        // 选项类型（string/check/spin/button）
        public string Type = "";
        // 选项默认值文本
        public string Default = "";
        // 选项当前值文本
        public string Current = "";
        // spin 选项允许的最小值
        // spin 选项允许的最大值
        public int Min, Max;
        // 选项值变更或按钮触发时的回调
        public Action<string>? OnChange;
        // 选项注册顺序
        public int Order;
    }

    /// <summary>选项表：名称大小写不敏感，值统一以字符串保存。</summary>
    private readonly Dictionary<string, Option> _options = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>选项加入顺序（用于 PrintUci 输出顺序）。</summary>
    private int _order;

    /// <summary>置换表大小（MB）。</summary>
    public int Hash
    {
        get
        {
            return GetInt("Hash");
        }
    }
    /// <summary>搜索线程数。</summary>
    public int Threads
    {
        get
        {
            return GetInt("Threads");
        }
    }
    /// <summary>多主变路数。</summary>
    public int MultiPV
    {
        get
        {
            return GetInt("MultiPV");
        }
    }
    /// <summary>走子计时预留开销（毫秒）。</summary>
    public int MoveOverhead
    {
        get
        {
            return GetInt("Move Overhead");
        }
    }
    /// <summary>按节点数换算时间的基准值。</summary>
    public int Nodestime
    {
        get
        {
            return GetInt("nodestime");
        }
    }
    /// <summary>是否开启后台思考（ponder）。</summary>
    public bool Ponder
    {
        get
        {
            return GetBool("Ponder");
        }
    }
    /// <summary>info 行是否输出 WDL 胜率统计。</summary>
    public bool UciShowWdl
    {
        get
        {
            return GetBool("UCI_ShowWDL");
        }
    }
    /// <summary>NNUE 权重文件路径。</summary>
    public string EvalFile
    {
        get
        {
            return GetString("EvalFile");
        }
    }
    /// <summary>调试日志文件路径。</summary>
    public string DebugLogFile
    {
        get
        {
            return GetString("Debug Log File");
        }
    }

    /// <summary>收到 "Clear Hash" 按钮时触发（清空置换表）。</summary>
    public Action? OnClearHash;
    /// <summary>EvalFile 变更时触发（热重载权重）。</summary>
    public Action<string>? OnEvalFileChanged;
    /// <summary>Hash 变更时触发（重新分配置换表）。</summary>
    public Action<int>? OnHashChanged;
    /// <summary>Threads 变更时触发（增删搜索线程）。</summary>
    public Action<int>? OnThreadsChanged;
    /// <summary>向界面输出一行 info/文本消息的回调。</summary>
    public Action<string>? OnInfo;

    /// <summary>注册全部内置 UCI 选项及其默认值/回调。</summary>
    public UciOptions()
    {
        AddString("Debug Log File", "");
        AddCheck("Ponder", false);
        AddSpin("Threads", 1, 1, 1024, v => OnThreadsChanged?.Invoke(v));
        AddSpin("Hash", 16, 1, MaxHashMb, v => OnHashChanged?.Invoke(v));
        AddButton("Clear Hash", _ => OnClearHash?.Invoke());
        AddSpin("MultiPV", 1, 1, Values.MaxMoves);
        AddSpin("Move Overhead", 10, 0, 5000);
        AddSpin("nodestime", 0, 0, 10000);
        AddCheck("UCI_ShowWDL", false);
        AddString("EvalFile", EvalFileDefaultName, v => OnEvalFileChanged?.Invoke(v));
    }

    /// <summary>把选项加入表里并记录顺序。</summary>
    private void Add(string name, Option option)
    {
        option.Order = _order++;
        _options[name] = option;
    }

    /// <summary>注册字符串类型选项（未设置时允许为空，默认可填 &lt;empty&gt;）。</summary>
    public void AddString(string name, string value, Action<string>? onChange = null)
    {
        Add(name, new Option { Type = "string", Default = value, Current = value, OnChange = onChange });
    }

    /// <summary>注册布尔开关选项（值为 "true" / "false"）。</summary>
    public void AddCheck(string name, bool value, Action<string>? onChange = null)
    {
        Add(name, new Option
            {
                Type = "check",
                Default = value ? "true" : "false",
                Current = value ? "true" : "false",
                OnChange = onChange,
            });
    }

    /// <summary>注册整数范围选项，仅接受 [min, max] 内的值，回调收到解析后的整数。</summary>
    public void AddSpin(string name, int value, int min, int max, Action<int>? onChange = null)
    {
        Add(name, new Option
            {
                Type = "spin",
                Default = value.ToString(CultureInfo.InvariantCulture),
                Current = value.ToString(CultureInfo.InvariantCulture),
                Min = min,
                Max = max,
                OnChange = _ => onChange?.Invoke(GetInt(name)),
            });
    }

    /// <summary>注册按钮选项（无值，触发一次回调）。</summary>
    public void AddButton(string name, Action<string>? onChange)
    {
        Add(name, new Option { Type = "button", OnChange = onChange });
    }

    /// <summary>是否存在指定名称的选项。</summary>
    public bool Contains(string name)
    {
        return _options.ContainsKey(name);
    }

    /// <summary>按整数读取选项值；check 类型返回 1/0，不存在或非法返回 0。</summary>
    public int GetInt(string name)
    {
        if (!_options.TryGetValue(name, out Option? o)) return 0;
        return o.Type == "spin" && int.TryParse(o.Current, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? v : o.Type == "check" && o.Current == "true" ? 1 : 0;
    }

    /// <summary>按布尔读取选项值（GetInt 非 0 即为 true）。</summary>
    public bool GetBool(string name)
    {
        return GetInt(name) != 0;
    }

    /// <summary>按字符串读取选项当前值；不存在返回空串。</summary>
    public string GetString(string name)
    {
        return _options.TryGetValue(name, out Option? o) ? o.Current : "";
    }

    /// <summary>设置选项值并触发变更回调；名称不存在、值类型/范围非法时返回 false。</summary>
    public bool SetOption(string name, string value)
    {
        if (!_options.TryGetValue(name, out Option? o)) return false;
        if (o.Type != "button" && o.Type != "string" && value.Length == 0) return false;
        if (o.Type == "check" && value != "true" && value != "false") return false;
        if (o.Type == "spin" && (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)
                                 || n < o.Min || n > o.Max)) return false;
        if (o.Type == "string")
            o.Current = value == "<empty>" ? "" : value;
        else if (o.Type != "button")
            o.Current = value;
        o.OnChange?.Invoke(o.Current);
        return true;
    }

    /// <summary>解析 "setoption name X value Y" 形式的 UCI 命令。</summary>
    public bool SetOption(ReadOnlySpan<char> command)
    {
        string[] parts = command.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        int nameStart = Array.IndexOf(parts, "name");
        if (nameStart < 0) return false;
        int valueStart = Array.IndexOf(parts, "value");
        string name = string.Join(' ', parts, nameStart + 1,
            (valueStart < 0 ? parts.Length : valueStart) - nameStart - 1);
        string value = valueStart < 0 ? "" : string.Join(' ', parts, valueStart + 1, parts.Length - valueStart - 1);
        return SetOption(name, value);
    }

    /// <summary>按注册顺序拼出 UCI "option ..." 声明文本（供 uci 命令输出）。</summary>
    public string PrintUci()
    {
        var sb = new System.Text.StringBuilder();
        foreach (Option o in _options.Values.OrderBy(x => x.Order))
        {
            sb.Append("\noption name ").Append(_options.First(kv => kv.Value == o).Key)
              .Append(" type ").Append(o.Type);
            if (o.Type == "check" || o.Type == "combo")
                sb.Append(" default ").Append(o.Default);
            else if (o.Type == "string")
                sb.Append(" default ").Append(o.Default.Length == 0 ? "<empty>" : o.Default);
            else if (o.Type == "spin")
                sb.Append(" default ").Append(o.Default).Append(" min ").Append(o.Min).Append(" max ").Append(o.Max);
        }
        return sb.ToString();
    }
}
