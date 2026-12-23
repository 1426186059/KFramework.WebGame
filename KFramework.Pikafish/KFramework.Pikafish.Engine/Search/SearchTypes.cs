// 移植自 Pikafish/src/score.h、search.h（Score / LimitsType / InfoShort / InfoFull / InfoIteration）
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>结构化搜索分值：要么为内部单位分，要么为杀棋步数。</summary>
public readonly struct Score
{
    public readonly bool IsMate;
    public readonly int Value; // 杀棋时分值为带符号步数，否则为百分之一兵价值

    private Score(bool isMate, int value) { IsMate = isMate; Value = value; }
    public static Score Cp(int cp) => new(false, cp);
    public static Score Mate(int plies) => new(true, plies);
}

/// <summary>带 WDL 参数的评估换算（与 C++ UCIEngine::to_cp / wdl 完全一致）。</summary>
public static class ScoreUtil
{
    public static (double A, double B) WinRateParams(Position pos)
    {
        int material = 10 * pos.Count(PieceType.Rook) + 5 * pos.Count(PieceType.Knight)
                     + 5 * pos.Count(PieceType.Cannon) + 3 * pos.Count(PieceType.Bishop)
                     + 2 * pos.Count(PieceType.Advisor) + pos.Count(PieceType.Pawn);
        double m = Math.Clamp(material, 17, 110) / 65.0;
        double a = ((220.59891365 * m - 810.35730430) * m + 928.68185198) * m + 79.83955423;
        double b = ((61.99287416 * m - 233.72674182) * m + 325.85508322) * m - 68.72720854;
        return (a, b);
    }

    public static int ToCp(int value, Position pos) => (int)Math.Round(100.0 * value / WinRateParams(pos).A);

    public static (int W, int D, int L) Wdl(int value, Position pos)
    {
        var (a, b) = WinRateParams(pos);
        int w = (int)(0.5 + 1000.0 / (1.0 + Math.Exp((a - value) / b)));
        int l = (int)(0.5 + 1000.0 / (1.0 + Math.Exp((a + value) / b)));
        return (w, 1000 - w - l, l);
    }

    public static Score MakeScore(int value, Position pos)
    {
        if (!Values.IsDecisive(value))
            return Score.Cp(ToCp(value, pos));
        int distance = Values.Mate - Math.Abs(value);
        return Score.Mate(value > 0 ? distance : -distance);
    }

    public static string FormatScore(Score s)
    {
        if (!s.IsMate) return $"cp {s.Value}";
        int m = (s.Value > 0 ? s.Value + 1 : s.Value) / 2;
        return $"mate {m}";
    }
}

/// <summary>UCI go 命令的搜索限制条件。</summary>
public sealed class SearchLimits
{
    public readonly long[] Time = new long[(int)Color.ColorNb];
    public readonly long[] Inc = new long[(int)Color.ColorNb];
    public long MoveTime;
    public long Npmsec;
    public int MovesToGo;
    public int Depth;
    public int Mate;
    public int Perft;
    public bool Infinite;
    public bool PonderMode;
    public ulong Nodes;
    public List<Move> SearchMoves = new();
    public long StartTime;

    public bool UseTimeManagement => Time[0] != 0 || Time[1] != 0;
}

public readonly struct InfoShort
{
    public readonly int Depth;
    public readonly Score Score;
    public InfoShort(int depth, Score score) { Depth = depth; Score = score; }
}

public struct InfoFull
{
    public int Depth, SelDepth, MultiPv, HashFull;
    public Score Score;
    public string Wdl;
    public string Bound;
    public long TimeMs, Nodes, Nps, TbHits;
    public string Pv;

    public InfoFull()
    {
        Depth = SelDepth = MultiPv = HashFull = 0;
        Score = Score.Cp(0);
        Wdl = "0 0 0";
        Bound = "";
        TimeMs = Nodes = Nps = TbHits = 0;
        Pv = "";
    }
}

public readonly struct InfoIteration
{
    public readonly int Depth;
    public readonly Move Currmove;
    public readonly int CurrmoveNumber;
    public InfoIteration(int depth, Move currmove, int currmoveNumber)
    {
        Depth = depth; Currmove = currmove; CurrmoveNumber = currmoveNumber;
    }
}

public readonly struct BestmoveInfo
{
    public readonly Move Bestmove;
    public readonly Move? Ponder;
    public BestmoveInfo(Move bestmove, Move? ponder) { Bestmove = bestmove; Ponder = ponder; }
}

public enum NodeType { NonPv, Pv, Root }
