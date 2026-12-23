// 移植自 Pikafish/src/ucioption.h、ucioption.cpp 与 engine.cpp 中的选项定义
using System.Globalization;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>UCI 选项集合，大小写不敏感，支持变更回调（热替换权重、调整 TT 大小）。</summary>
public sealed class UciOptions
{
    public const int MaxHashMb = 33554432;
    public const string EvalFileDefaultName = "pikafish.nnue";

    private sealed class Option
    {
        public string Type = "";
        public string Default = "";
        public string Current = "";
        public int Min, Max;
        public Action<string>? OnChange;
        public int Order;
    }

    private readonly Dictionary<string, Option> _options = new(StringComparer.OrdinalIgnoreCase);
    private int _order;

    public int Hash => GetInt("Hash");
    public int Threads => GetInt("Threads");
    public int MultiPV => GetInt("MultiPV");
    public int MoveOverhead => GetInt("Move Overhead");
    public int Nodestime => GetInt("nodestime");
    public bool Ponder => GetBool("Ponder");
    public bool UciShowWdl => GetBool("UCI_ShowWDL");
    public string EvalFile => GetString("EvalFile");
    public string DebugLogFile => GetString("Debug Log File");

    public Action? OnClearHash;
    public Action<string>? OnEvalFileChanged;
    public Action<int>? OnHashChanged;
    public Action<int>? OnThreadsChanged;
    public Action<string>? OnInfo;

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

    private void Add(string name, Option option)
    {
        option.Order = _order++;
        _options[name] = option;
    }

    public void AddString(string name, string value, Action<string>? onChange = null) =>
        Add(name, new Option { Type = "string", Default = value, Current = value, OnChange = onChange });

    public void AddCheck(string name, bool value, Action<string>? onChange = null) =>
        Add(name, new Option
        {
            Type = "check",
            Default = value ? "true" : "false",
            Current = value ? "true" : "false",
            OnChange = onChange,
        });

    public void AddSpin(string name, int value, int min, int max, Action<int>? onChange = null) =>
        Add(name, new Option
        {
            Type = "spin",
            Default = value.ToString(CultureInfo.InvariantCulture),
            Current = value.ToString(CultureInfo.InvariantCulture),
            Min = min,
            Max = max,
            OnChange = _ => onChange?.Invoke(GetInt(name)),
        });

    public void AddButton(string name, Action<string>? onChange) =>
        Add(name, new Option { Type = "button", OnChange = onChange });

    public bool Contains(string name) => _options.ContainsKey(name);

    public int GetInt(string name)
    {
        if (!_options.TryGetValue(name, out Option? o)) return 0;
        return o.Type == "spin" && int.TryParse(o.Current, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? v : o.Type == "check" && o.Current == "true" ? 1 : 0;
    }

    public bool GetBool(string name) => GetInt(name) != 0;

    public string GetString(string name) =>
        _options.TryGetValue(name, out Option? o) ? o.Current : "";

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
