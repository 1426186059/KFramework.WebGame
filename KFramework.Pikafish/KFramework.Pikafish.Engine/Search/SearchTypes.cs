// 移植自 Pikafish/src/score.h、search.h（Score / LimitsType / InfoShort / InfoFull / InfoIteration）
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>结构化搜索分值：要么为内部单位分，要么为杀棋步数。</summary>
public readonly struct Score
{
    // 是否为杀棋分值
    public readonly bool IsMate;
    public readonly int Value; // 杀棋时分值为带符号步数，否则为百分之一兵价值

    // 构造内部或杀棋分值
    private Score(bool isMate, int value) { IsMate = isMate; Value = value; }
    // 创建百分之一兵价值分值
    public static Score Cp(int cp)
    {
        return new(false, cp);
    }
    // 创建杀棋步数分值
    public static Score Mate(int plies)
    {
        return new(true, plies);
    }
}

/// <summary>带 WDL 参数的评估换算（与 C++ UCIEngine::to_cp / wdl 完全一致）。</summary>
public static class ScoreUtil
{
    // 按当前子力计算 WDL 逻辑斯蒂曲线参数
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

    // 将内部评估分换算为百分之一兵价值
    public static int ToCp(int value, Position pos)
    {
        return (int)Math.Round(100.0 * value / WinRateParams(pos).A);
    }

    // 计算胜/和/负千分比概率
    public static (int W, int D, int L) Wdl(int value, Position pos)
    {
        var (a, b) = WinRateParams(pos);
        int w = (int)(0.5 + 1000.0 / (1.0 + Math.Exp((a - value) / b)));
        int l = (int)(0.5 + 1000.0 / (1.0 + Math.Exp((a + value) / b)));
        return (w, 1000 - w - l, l);
    }

    // 将内部评估分转为对外分值（含杀棋距离换算）
    public static Score MakeScore(int value, Position pos)
    {
        if (!Values.IsDecisive(value))
            return Score.Cp(ToCp(value, pos));
        int distance = Values.Mate - Math.Abs(value);
        return Score.Mate(value > 0 ? distance : -distance);
    }

    // 格式化为 UCI 的 cp 或 mate 分值文本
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
    // 双方剩余时间（毫秒），按颜色索引
    public readonly long[] Time = new long[(int)Color.ColorNb];
    // 双方每步加时（毫秒），按颜色索引
    public readonly long[] Inc = new long[(int)Color.ColorNb];
    // 固定思考时间（毫秒）
    public long MoveTime;
    // 按节点计时的每毫秒节点数基准
    public long Npmsec;
    // 距离下一次加时的剩余步数
    public int MovesToGo;
    // 最大搜索深度
    public int Depth;
    // 搜索杀棋的步数限制
    public int Mate;
    // Perft 测试深度
    public int Perft;
    // 是否无限思考
    public bool Infinite;
    // 是否处于后台思考模式
    public bool PonderMode;
    // 最大搜索节点数
    public ulong Nodes;
    // 根节点限定搜索的着法列表
    public List<Move> SearchMoves = new();
    // 搜索开始的 TickCount64 时间戳
    public long StartTime;

    // 是否启用时间管理（任一方时间非 0）
    public bool UseTimeManagement
    {
        get
        {
            return Time[0] != 0 || Time[1] != 0;
        }
    }
}

/// <summary>简短搜索信息：深度与分值。</summary>
public readonly struct InfoShort
{
    // 搜索深度
    public readonly int Depth;
    // 搜索分值
    public readonly Score Score;
    // 创建简短搜索信息
    public InfoShort(int depth, Score score) { Depth = depth; Score = score; }
}

/// <summary>完整 UCI info 信息，用于格式化搜索输出。</summary>
public struct InfoFull
{
    // 搜索深度
    // 选择深度
    // 多主变编号
    // 置换表占用千分比
    public int Depth, SelDepth, MultiPv, HashFull;
    // 搜索分值
    public Score Score;
    // WDL 胜/和/负千分比文本
    public string Wdl;
    // 分值边界类型文本（lowerbound/upperbound）
    public string Bound;
    // 已用时间（毫秒）
    // 已搜索节点数
    // 每秒节点数
    // 残局库命中次数
    public long TimeMs, Nodes, Nps, TbHits;
    // 主变着法文本
    public string Pv;

    // 以默认零值初始化完整搜索信息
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

/// <summary>当前迭代正在搜索的着法信息。</summary>
public readonly struct InfoIteration
{
    // 当前迭代深度
    public readonly int Depth;
    // 当前搜索的着法
    public readonly Move Currmove;
    // 当前着法序号
    public readonly int CurrmoveNumber;
    // 创建迭代着法信息
    public InfoIteration(int depth, Move currmove, int currmoveNumber)
    {
        Depth = depth; Currmove = currmove; CurrmoveNumber = currmoveNumber;
    }
}

/// <summary>最终最佳着法与可选后台思考着法。</summary>
public readonly struct BestmoveInfo
{
    // 最佳着法
    public readonly Move Bestmove;
    // 可选的后台思考着法
    public readonly Move? Ponder;
    // 创建最佳着法信息
    public BestmoveInfo(Move bestmove, Move? ponder) { Bestmove = bestmove; Ponder = ponder; }
}

/// <summary>搜索节点类型：非主变、主变或根节点。</summary>
// NonPv：非主变搜索节点
// Pv：主变搜索节点
// Root：根节点
public enum NodeType { NonPv, Pv, Root }
