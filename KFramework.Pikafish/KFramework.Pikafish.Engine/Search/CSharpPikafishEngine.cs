// 移植自 Pikafish/src/engine.h、engine.cpp 与 uci.h、uci.cpp
// 提供完整 UCI 命令处理与结构化 InfoShort/InfoFull/InfoIteration/Bestmove 回调。
using System.Globalization;
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.NNUE;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>UCI 文本格式化辅助，与 C++ UCIEngine::on_update_full / on_bestmove 完全一致。</summary>
public static class UciFormatter
{
    /// <summary>格式化简短 info 行（depth 与 score）。</summary>
    public static string FormatInfo(InfoShort info)
    {
        return $"info depth {info.Depth} score {ScoreUtil.FormatScore(info.Score)}";
    }

    /// <summary>格式化完整 info 行并可按需附带 WDL。</summary>
    public static string FormatInfo(InfoFull info, bool showWdl = false)
    {
        var sb = new System.Text.StringBuilder("info");
        sb.Append(" depth ").Append(info.Depth)
          .Append(" seldepth ").Append(info.SelDepth)
          .Append(" multipv ").Append(info.MultiPv)
          .Append(" score ").Append(ScoreUtil.FormatScore(info.Score));
        if (!string.IsNullOrEmpty(info.Bound)) sb.Append(' ').Append(info.Bound);
        if (showWdl) sb.Append(" wdl ").Append(info.Wdl);
        sb.Append(" nodes ").Append(info.Nodes)
          .Append(" nps ").Append(info.Nps)
          .Append(" hashfull ").Append(info.HashFull)
          .Append(" tbhits ").Append(info.TbHits)
          .Append(" time ").Append(info.TimeMs)
          .Append(" pv ").Append(info.Pv);
        return sb.ToString();
    }

    /// <summary>格式化当前迭代着法的 info 行。</summary>
    public static string FormatIter(InfoIteration info)
    {
        return $"info depth {info.Depth} currmove {info.Currmove} currmovenumber {info.CurrmoveNumber}";
    }

    /// <summary>格式化 bestmove 行并可选附带 ponder 着法。</summary>
    public static string FormatBestmove(BestmoveInfo info)
    {
        return info.Ponder.HasValue ? $"bestmove {info.Bestmove} ponder {info.Ponder.Value}"
                                 : $"bestmove {info.Bestmove}";
    }
}

/// <summary>完整 C# 引擎门面：持有棋盘、NNUE、置换表、历史、搜索器，处理 UCI 命令。</summary>
public sealed class CSharpPikafishEngine
{
    /// <summary>引擎名称。</summary>
    public const string EngineName = "Pikafish C# Port";

    // 串行化 UCI 命令处理的锁对象
    private readonly object _sync = new();
    // 当前棋盘局面
    private readonly Position _pos = new();
    // 置换表实例
    private readonly TranspositionTable _tt = new();
    // 搜索历史启发容器
    private readonly History _history = new();
    // UCI 选项集合
    private readonly UciOptions _options = new();
    // NNUE 网络管理器
    private readonly NetworkManager _networks = new();
    // 搜索信息与结果回调
    private readonly SearchCallbacks _callbacks;

    // 当前搜索工作线程实例
    private SearchWorker? _worker;
    // 相对路径（权重等）的基准目录
    private string _baseDirectory = ".";

    /// <summary>当前棋盘局面。</summary>
    public Position Position
    {
        get
        {
            return _pos;
        }
    }
    /// <summary>UCI 选项集合。</summary>
    public UciOptions Options
    {
        get
        {
            return _options;
        }
    }
    /// <summary>置换表实例。</summary>
    public TranspositionTable TranspositionTable
    {
        get
        {
            return _tt;
        }
    }
    /// <summary>NNUE 网络管理器。</summary>
    public NetworkManager Networks
    {
        get
        {
            return _networks;
        }
    }
    /// <summary>搜索回调集合。</summary>
    public SearchCallbacks Callbacks
    {
        get
        {
            return _callbacks;
        }
    }
    /// <summary>当前搜索工作线程（未创建时为 null）。</summary>
    public SearchWorker? Worker
    {
        get
        {
            return _worker;
        }
    }
    /// <summary>当前局面的 FEN 文本。</summary>
    public string Fen
    {
        get
        {
            return _pos.Fen();
        }
    }

    /// <summary>创建引擎；evalFilePath 为空时需在 setoption EvalFile 或 LoadNetwork 中加载权重。</summary>
    public CSharpPikafishEngine(string? evalFilePath = null, string baseDirectory = ".", SearchCallbacks? callbacks = null)
    {
        _baseDirectory = baseDirectory;
        _callbacks = callbacks ?? new SearchCallbacks();
        _options.OnHashChanged = mb => _tt.Resize(mb);
        _options.OnClearHash = () => SearchClear();
        _options.OnEvalFileChanged = file => LoadNetwork(ResolveEvalPath(file));
        _tt.Resize(_options.Hash);

        if (evalFilePath != null)
            LoadNetwork(ResolveEvalPath(evalFilePath));
        else if (_networks.Current != null)
            EnsureWorker();
    }

    // 解析权重路径：相对路径或默认文件名时基于基准目录
    private string ResolveEvalPath(string file)
    {
        return System.IO.Path.IsPathRooted(file) || file == UciOptions.EvalFileDefaultName && !System.IO.File.Exists(file)
                ? System.IO.Path.Combine(_baseDirectory, file)
                : file;
    }

    /// <summary>从磁盘加载 NNUE 权重并重建搜索工作线程。</summary>
    public void LoadNetwork(string path)
    {
        _networks.Load(path);
        _worker = null;
        EnsureWorker();
    }

    /// <summary>从内存字节加载 NNUE 权重，失败返回 false。</summary>
    public bool TryLoadNetwork(ReadOnlySpan<byte> zstdBytes, string tag = "reloaded")
    {
        if (!_networks.TryLoad(zstdBytes, tag)) return false;
        _worker = null;
        EnsureWorker();
        return true;
    }

    // 确保搜索工作线程已创建并绑定当前局面与组件
    private SearchWorker EnsureWorker()
    {
        if (_worker == null)
        {
            _worker = new SearchWorker(_pos, _history, _tt, _networks.Require(), _options, _callbacks);
            _options.OnHashChanged = mb => { _tt.Resize(mb); _worker = null; EnsureWorker(); };
        }
        return _worker;
    }

    /// <summary>请求停止当前搜索。</summary>
    public void Stop()
    {
        _worker?.Stop = true;
    }
    /// <summary>设置后台思考命中标志。</summary>
    public void SetPonderHit(bool b) { if (_worker != null) _worker.Ponder = b; }

    /// <summary>停止搜索、清空置换表并重置工作线程历史。</summary>
    public void SearchClear()
    {
        Stop();
        _tt.Clear();
        EnsureWorker().Clear();
    }

    /// <summary>设置 FEN 并依次执行给定着法，失败返回错误文本。</summary>
    public string? SetPosition(string fen, IEnumerable<string>? moves = null)
    {
        string? err = _pos.Set(fen);
        if (err != null) return err;
        if (moves != null)
        {
            foreach (string token in moves)
            {
                Move m = ParseUciMove(_pos, token);
                if (m == Move.None) return "Illegal move: " + token;
                _pos.DoMove(m);
            }
        }
        return null;
    }

    /// <summary>将 UCI 着法文本解析为当前局面的合法着法。</summary>
    public static Move ParseUciMove(Position pos, string str)
    {
        Span<Move> moves = stackalloc Move[Values.MaxMoves];
        int n = Movegen.Generate(pos, GenType.All, moves);
        for (int i = 0; i < n; ++i)
            if (moves[i].ToString() == str && pos.Legal(moves[i])) return moves[i];
        return Move.None;
    }

    /// <summary>按搜索限制启动异步搜索。</summary>
    public void Go(SearchLimits limits)
    {
        SearchWorker worker = EnsureWorker();
        worker.Ponder = limits.PonderMode;
        worker.SetLimits(limits);
        worker.StartSearching();
    }

    /// <summary>统计当前局面在指定深度下的合法叶节点数。</summary>
    public long Perft(int depth)
    {
        long count = 0;
        Span<Move> moves = stackalloc Move[Values.MaxMoves];
        int n = Movegen.Generate(_pos, GenType.All, moves);
        if (depth == 1)
        {
            for (int i = 0; i < n; ++i) if (_pos.Legal(moves[i])) ++count;
            return count;
        }
        for (int i = 0; i < n; ++i)
        {
            Move m = moves[i];
            if (!_pos.Legal(m)) continue;
            _pos.DoMove(m);
            count += Perft(depth - 1);
            _pos.UndoMove(m);
        }
        return count;
    }

    /// <summary>生成 uci 命令的引擎标识与选项声明文本。</summary>
    public string UciBanner()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("id name ").Append(EngineName)
          .Append("\nid author Pikafish C# Port")
          .Append(_options.PrintUci())
          .Append("\nuciok");
        return sb.ToString();
    }

    /// <summary>生成棋盘与 FEN 的可视化文本。</summary>
    public string Visualize()
    {
        const string PieceChars = " RACPNBK racpnbk";
        var sb = new System.Text.StringBuilder();
        for (int r = (int)Core.Rank.Rank9; r >= 0; --r)
        {
            for (int f = (int)Core.File.FileA; f <= (int)Core.File.FileI; ++f)
            {
                Piece pc = _pos.PieceOn(SquareOps.MakeSquare((Core.File)f, (Core.Rank)r));
                sb.Append("| ").Append(PieceChars[(byte)pc]).Append(' ');
            }
            sb.Append("| ").Append(r).Append('\n')
              .Append("+---+---+---+---+---+---+---+---+---+\n");
        }
        sb.Append("  a   b   c   d   e   f   g   h   i\n").Append(Fen);
        return sb.ToString();
    }

    /// <summary>执行一条 UCI 命令，返回需要 stdout 输出的文本（可能为空）。结构化结果经由 Callbacks 推送。</summary>
    public string HandleCommand(string command)
    {
        lock (_sync)
        {
            string cmd = command.Trim();
            if (cmd.Length == 0 || cmd[0] == '#') return "";
            string[] parts = cmd.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            string token = parts[0].ToLowerInvariant();

            switch (token)
            {
                case "uci":
                    return UciBanner();

                case "isready":
                    return "readyok";

                case "ucinewgame":
                    SearchClear();
                    return "";

                case "stop":
                case "quit":
                    Stop();
                    return "";

                case "ponderhit":
                    SetPonderHit(false);
                    return "";

                case "setoption":
                    Stop();
                    _options.SetOption(cmd);
                    return "";

                case "position":
                    return HandlePosition(parts);

                case "go":
                    return HandleGo(parts);

                case "d":
                    return Visualize();

                case "eval":
                    return Evaluator.Trace(_pos, _networks.Require());

                case "help":
                case "--help":
                    return "Pikafish C# Port: UCI xiangqi engine.";

                default:
                    return $"Unknown command: '{cmd}'.";
            }
        }
    }

    // 解析并应用 position 命令中的 FEN 与着法列表
    private string HandlePosition(string[] parts)
    {
        string fen;
        int idx = 1;
        if (parts.Length <= 1) return "";
        if (parts[1] == "startpos")
        {
            fen = Position.StartFen;
            idx = 2;
        }
        else if (parts[1] == "fen")
        {
            idx = 2;
            var sb = new System.Text.StringBuilder();
            while (idx < parts.Length && parts[idx] != "moves")
            {
                if (sb.Length > 0) sb.Append(' ');
                sb.Append(parts[idx++]);
            }
            fen = sb.ToString();
        }
        else return "";

        var moves = new List<string>();
        if (idx < parts.Length && parts[idx] == "moves")
            for (int i = idx + 1; i < parts.Length; ++i) moves.Add(parts[i].ToLowerInvariant());

        string? err = SetPosition(fen, moves);
        return err != null ? "info string CRITICAL ERROR: " + err : "";
    }

    // 解析 go 命令参数并执行 Perft 或启动搜索
    private string HandleGo(string[] parts)
    {
        var limits = new SearchLimits { StartTime = Environment.TickCount64 };
        for (int i = 1; i < parts.Length; ++i)
        {
            string token = parts[i];
            if (token == "searchmoves")
            {
                for (++i; i < parts.Length; ++i)
                {
                    Move m = ParseUciMove(_pos, parts[i].ToLowerInvariant());
                    if (m.IsOk()) limits.SearchMoves.Add(m);
                }
                break;
            }
            if (!TryNextLong(parts, ref i, out long l)) break;
            switch (token)
            {
                case "wtime": limits.Time[(byte)Color.White] = Math.Max(1, l); break;
                case "btime": limits.Time[(byte)Color.Black] = Math.Max(1, l); break;
                case "winc": limits.Inc[(byte)Color.White] = l; break;
                case "binc": limits.Inc[(byte)Color.Black] = l; break;
                case "movestogo": limits.MovesToGo = (int)l; break;
                case "depth": limits.Depth = (int)l; break;
                case "nodes": limits.Nodes = (ulong)Math.Max(0, l); break;
                case "movetime": limits.MoveTime = Math.Max(1, l); break;
                case "mate": limits.Mate = (int)l; break;
                case "perft": limits.Perft = (int)l; break;
                case "infinite": limits.Infinite = true; break;
                case "ponder": limits.PonderMode = true; break;
            }
        }
        if (limits.Perft != 0)
            return $"Nodes searched: {Perft(limits.Perft)}";
        Go(limits);
        return "";
    }

    // 尝试解析下一个参数为整数，成功时推进索引
    private static bool TryNextLong(string[] parts, ref int i, out long value)
    {
        value = 0;
        if (i + 1 >= parts.Length) return false;
        if (long.TryParse(parts[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            ++i;
            return true;
        }
        return false;
    }
}
