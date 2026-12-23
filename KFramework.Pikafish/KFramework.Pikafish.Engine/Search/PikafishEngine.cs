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
    public static string FormatInfo(InfoShort info) =>
        $"info depth {info.Depth} score {ScoreUtil.FormatScore(info.Score)}";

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

    public static string FormatIter(InfoIteration info) =>
        $"info depth {info.Depth} currmove {info.Currmove} currmovenumber {info.CurrmoveNumber}";

    public static string FormatBestmove(BestmoveInfo info) =>
        info.Ponder.HasValue ? $"bestmove {info.Bestmove} ponder {info.Ponder.Value}"
                             : $"bestmove {info.Bestmove}";
}

/// <summary>完整 C# 引擎门面：持有棋盘、NNUE、置换表、历史、搜索器，处理 UCI 命令。</summary>
public sealed class PikafishEngine
{
    public const string EngineName = "Pikafish C# Port";

    private readonly object _sync = new();
    private readonly Position _pos = new();
    private readonly TranspositionTable _tt = new();
    private readonly History _history = new();
    private readonly UciOptions _options = new();
    private readonly NetworkManager _networks = new();
    private readonly SearchCallbacks _callbacks;

    private SearchWorker? _worker;
    private string _baseDirectory = ".";

    public Position Position => _pos;
    public UciOptions Options => _options;
    public TranspositionTable TranspositionTable => _tt;
    public NetworkManager Networks => _networks;
    public SearchCallbacks Callbacks => _callbacks;
    public SearchWorker? Worker => _worker;
    public string Fen => _pos.Fen();

    /// <summary>创建引擎；evalFilePath 为空时需在 setoption EvalFile 或 LoadNetwork 中加载权重。</summary>
    public PikafishEngine(string? evalFilePath = null, string baseDirectory = ".", SearchCallbacks? callbacks = null)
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

    private string ResolveEvalPath(string file) =>
        System.IO.Path.IsPathRooted(file) || file == UciOptions.EvalFileDefaultName && !System.IO.File.Exists(file)
            ? System.IO.Path.Combine(_baseDirectory, file)
            : file;

    public void LoadNetwork(string path)
    {
        _networks.Load(path);
        _worker = null;
        EnsureWorker();
    }

    public bool TryLoadNetwork(ReadOnlySpan<byte> zstdBytes, string tag = "reloaded")
    {
        if (!_networks.TryLoad(zstdBytes, tag)) return false;
        _worker = null;
        EnsureWorker();
        return true;
    }

    private SearchWorker EnsureWorker()
    {
        if (_worker == null)
        {
            _worker = new SearchWorker(_pos, _history, _tt, _networks.Require(), _options, _callbacks);
            _options.OnHashChanged = mb => { _tt.Resize(mb); _worker = null; EnsureWorker(); };
        }
        return _worker;
    }

    public void Stop() => _worker?.Stop = true;
    public void SetPonderHit(bool b) { if (_worker != null) _worker.Ponder = b; }

    public void SearchClear()
    {
        Stop();
        _tt.Clear();
        EnsureWorker().Clear();
    }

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

    public static Move ParseUciMove(Position pos, string str)
    {
        Span<Move> moves = stackalloc Move[Values.MaxMoves];
        int n = Movegen.Generate(pos, GenType.All, moves);
        for (int i = 0; i < n; ++i)
            if (moves[i].ToString() == str && pos.Legal(moves[i])) return moves[i];
        return Move.None;
    }

    public void Go(SearchLimits limits)
    {
        SearchWorker worker = EnsureWorker();
        worker.Ponder = limits.PonderMode;
        worker.SetLimits(limits);
        worker.StartSearching();
    }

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

    public string UciBanner()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append("id name ").Append(EngineName)
          .Append("\nid author Pikafish C# Port")
          .Append(_options.PrintUci())
          .Append("\nuciok");
        return sb.ToString();
    }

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
