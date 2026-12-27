// 移植自 Pikafish/src/attacks.h、attacks.cpp
// C++ 使用 128 位 magic bitboard；C# 采用等价的射线/路径直接计算，避免 4.3MB 表与 128 位乘法，
// 结果与 C++ 的 attacks_bb 逐位一致（包括炮的隔山打、马/相的蹩腿与塞象眼）。
using System.Runtime.CompilerServices;

namespace KFramework.Pikafish.Engine.Core;

/// <summary>象棋攻击判定与预计算表（滑行射线、蹩腿塞象眼、九宫限制等）。</summary>
public static class Attacks
{
    // 车/炮滑行的四个直线方向：北、南、东、西。
    private static readonly int[] OrthDirs = { (int)Direction.North, (int)Direction.South, (int)Direction.East, (int)Direction.West };
    // 象/相斜行的四个方向，按两倍步长编码（东北、东南、西南、西北）。
    private static readonly int[] BishopDirs = { 2 * (int)Direction.NorthEast, 2 * (int)Direction.SouthEast, 2 * (int)Direction.SouthWest, 2 * (int)Direction.NorthWest };
    // 马走“日”字的八个位移方向（两倍直线方向加一倍横向方向）。
    private static readonly int[] KnightDirs =
    {
        2 * (int)Direction.South + (int)Direction.West,
        2 * (int)Direction.South + (int)Direction.East,
        (int)Direction.South + 2 * (int)Direction.West,
        (int)Direction.South + 2 * (int)Direction.East,
        (int)Direction.North + 2 * (int)Direction.West,
        (int)Direction.North + 2 * (int)Direction.East,
        2 * (int)Direction.North + (int)Direction.West,
        2 * (int)Direction.North + (int)Direction.East,
    };

    /// <summary>车/炮在给定占位下的滑行攻击，与 C++ sliding_attack&lt;pt&gt; 完全一致。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard SlidingAttack(PieceType pt, Square sq, Bitboard occupied)
    {
        Bitboard attack = default;
        // 沿上、下、左、右四个直线方向分别扫描
        foreach (int d in OrthDirs)
        {
            // 炮是否已经越过炮架（车不使用该标记）
            bool hurdle = false;
            // 从起点沿当前方向走一格
            Square s = sq.Add((Direction)d);
            // s 在棋盘内，且相邻两格距离为 1（避免沿行尾越界串行到下一行）
            while (s.IsOk() && Bitboards.Distance(s.Sub((Direction)d), s) == 1)
            {
                // 车沿途都算攻击格；炮只有越过炮架后才算攻击格
                if (pt == PieceType.Rook || hurdle)
                {
                    //Square 隐式转为只含该格的 Bitboard，|= 表示把该格并入 attack
                    //隐式转换为: attack |= Bitboard(ulong s)
                    attack |= Bitboards.SquareBb(s);
                }
                // 当前格有棋子占位
                if (occupied.Test(s))
                {
                    // 炮遇到第一个棋子时将其当作炮架，继续向前扫
                    if (pt == PieceType.Cannon && !hurdle)
                    {
                        hurdle = true;
                    }
                    else
                    {
                        // 车遇子停；炮遇第二个棋子（吃子目标）后停
                        break;
                    }
                }
                // 继续沿当前方向走下一格
                s = s.Add((Direction)d);
            }
        }
        return attack;
    }

    /// <summary>与 C++ lame_leaper_path&lt;pt&gt;(Direction, Square) 逐行等价。</summary>
    // 计算从 s 沿方向 d 走马/相一步时被蹩腿或塞象眼的关键格（越界返回空）。
    private static Bitboard LameLeaperPath(Direction d, Square s, bool knightTo)
    {
        Square to = s.Add(d);
        if (!to.IsOk() || Bitboards.Distance(s, to) > 3)
            return default;

        if (knightTo)
        {
            (s, to) = (to, s);
            d = d.Neg();
        }

        int dr = d > 0 ? (int)Direction.North : (int)Direction.South;
        int mod = (int)d % (int)Direction.North;
        int df = (Math.Abs(mod) < (int)Direction.North / 2 ? mod : -mod) < 0
            ? (int)Direction.West : (int)Direction.East;

        int diff = Math.Abs((int)to.FileOf() - (int)s.FileOf())
                 - Math.Abs((int)to.RankOf() - (int)s.RankOf());
        Square leg = diff > 0 ? s.Add((Direction)df)
                   : diff < 0 ? s.Add((Direction)dr)
                              : s.Add((Direction)(df + dr));
        return leg.IsOk() ? Bitboards.SquareBb(leg) : default;
    }

    // 汇总某格上马或相朝各方向移动时的蹩腿/塞象眼关键格（相限制在本方半场）。
    private static Bitboard LameLeaperPath(PieceType pt, Square s)
    {
        Bitboard b = default;
        foreach (int d in pt == PieceType.Bishop ? BishopDirs : KnightDirs)
            b |= LameLeaperPath((Direction)d, s, pt == PieceType.KnightTo);
        if (pt == PieceType.Bishop)
            b &= Bitboards.HalfBB[(byte)s.RankOf() > (byte)Rank.Rank4 ? 1 : 0];
        return b;
    }

    // 结合占位图计算马/相在 s 格的攻击格，并排除被蹩腿或塞象眼的方向。
    private static Bitboard LameLeaperAttack(PieceType pt, Square s, Bitboard occupied)
    {
        bool knightTo = pt == PieceType.KnightTo;
        Bitboard b = default;
        foreach (int d in pt == PieceType.Bishop ? BishopDirs : KnightDirs)
        {
            Square to = s.Add((Direction)d);
            if (to.IsOk() && Bitboards.Distance(s, to) < 3 &&
                !(LameLeaperPath((Direction)d, s, knightTo) & occupied))
                b |= Bitboards.SquareBb(to);
        }
        if (pt == PieceType.Bishop)
            b &= Bitboards.HalfBB[(byte)s.RankOf() > (byte)Rank.Rank4 ? 1 : 0];
        return b;
    }

    // 计算颜色 c 的兵/卒位于 s 格时的攻击目标（过河后可左右横走）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard PawnAttacks(Square s, Color c)
    {
        Bitboard b = Bitboards.SquareBb(s);
        Bitboard attack = Bitboards.Shift(b, c == Color.White ? Direction.North : Direction.South);
        if ((c == Color.White && (byte)s.RankOf() > (byte)Rank.Rank4) ||
            (c == Color.Black && (byte)s.RankOf() < (byte)Rank.Rank5))
            attack |= Bitboards.Shift(b, Direction.West) | Bitboards.Shift(b, Direction.East);
        return attack;
    }

    // 反向计算颜色 c 的兵/卒从哪些格子可以攻击到 s 格。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard PawnAttacksTo(Square s, Color c)
    {
        Bitboard b = Bitboards.SquareBb(s);
        Bitboard attack = Bitboards.Shift(b, c == Color.White ? Direction.South : Direction.North);
        if ((c == Color.White && (byte)s.RankOf() > (byte)Rank.Rank4) ||
            (c == Color.Black && (byte)s.RankOf() < (byte)Rank.Rank5))
            attack |= Bitboards.Shift(b, Direction.West) | Bitboards.Shift(b, Direction.East);
        return attack;
    }

    // 按线性偏移 step 从 s 走一格，若未越界且距离合法则返回目标格位棋盘。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard SafeDestination(Square s, int step)
    {
        Square to = (Square)((byte)s + step);
        return to.IsOk() && Bitboards.Distance(s, to) <= 2 ? Bitboards.SquareBb(to) : default;
    }

    /// <summary>空棋盘伪合法攻击（PseudoAttacks 表，索引 KING+3 / ADVISOR+1 为无宫限制版本）。</summary>
    public static readonly Bitboard[,] PseudoAttacks = CreatePseudoAttacks();

    // 预生成空棋盘上各棋子类型、各起点的伪合法攻击表。
    private static Bitboard[,] CreatePseudoAttacks()
    {
        int tableSize = (int)PieceType.PieceTypeNb + 3;
        Bitboard[,]? table = new Bitboard[tableSize, (int)Square.SquareNb];
        for (int s1 = 0; s1 < (int)Square.SquareNb; ++s1)
        {
            Square s = (Square)s1;
            table[(int)PieceType.NoPieceType, s1] = PawnAttacks(s, Color.White);
            table[(int)PieceType.Pawn, s1] = PawnAttacks(s, Color.Black);
            table[(int)PieceType.PawnTo - 1, s1] = PawnAttacksTo(s, Color.White);
            table[(int)PieceType.PawnTo, s1] = PawnAttacksTo(s, Color.Black);
            table[(int)PieceType.Rook, s1] = SlidingAttack(PieceType.Rook, s, default);
            // 炮的攻击依赖棋盘占位与炮架，只能走带 occupied 的重载，空棋盘下显式保持为 0（与上游一致）。
            table[(int)PieceType.Cannon, s1] = default;
            table[(int)PieceType.Bishop, s1] = LameLeaperAttack(PieceType.Bishop, s, default);
            table[(int)PieceType.Knight, s1] = LameLeaperAttack(PieceType.Knight, s, default);

            foreach (int step in OrthDirs)
            {
                if (Bitboards.Palace.Test(s))
                    table[(int)PieceType.King, s1] |= SafeDestination(s, step) & Bitboards.Palace;
                table[(int)PieceType.King + 3, s1] |= SafeDestination(s, step);
            }
            foreach (int step in new[] { (int)Direction.NorthWest, (int)Direction.NorthEast,
                                         (int)Direction.SouthWest, (int)Direction.SouthEast })
            {
                if (Bitboards.Palace.Test(s))
                    table[(int)PieceType.Advisor, s1] |= SafeDestination(s, step) & Bitboards.Palace;
                table[(int)PieceType.Advisor + 1, s1] |= SafeDestination(s, step);
            }
        }
        return table;
    }

    // 查表返回棋子 pt 在 s 格的无占位伪合法攻击（兵/卒需按颜色 c 区分方向）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard AttacksBb(PieceType pt, Square s, Color c = Color.ColorNb)
    {
        if (pt != PieceType.Pawn && pt != PieceType.PawnTo)
            return PseudoAttacks[(int)pt, (byte)s];
        if (pt == PieceType.Pawn)
            return PseudoAttacks[c == Color.White ? (int)PieceType.NoPieceType : (int)PieceType.Pawn, (byte)s];
        return PseudoAttacks[c == Color.White ? (int)PieceType.PawnTo - 1 : (int)PieceType.PawnTo, (byte)s];
    }

    // 在占位 occupied 下计算棋子 pt 位于 s 格的真实攻击格（车炮滑行、马相受限腿）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard AttacksBb(PieceType pt, Square s, Bitboard occupied)
    {
        return pt switch
        {
            PieceType.Rook or PieceType.Cannon => SlidingAttack(pt, s, occupied),
            PieceType.Bishop or PieceType.Knight or PieceType.KnightTo => LameLeaperAttack(pt, s, occupied),
            _ => PseudoAttacks[(int)pt, (byte)s],
        };
    }

    // 获取不受九宫限制的将/士及其他棋子的攻击格。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard UnconstrainedAttacksBb(PieceType pt, Square s)
    {
        return pt == PieceType.King ? PseudoAttacks[(int)PieceType.King + 3, (byte)s]
             : pt == PieceType.Advisor ? PseudoAttacks[(int)PieceType.Advisor + 1, (byte)s]
             : PseudoAttacks[(int)pt, (byte)s];
    }

    // 两格共线的整条直线/横线位棋盘表（用于同线判定）。
    public static readonly Bitboard[,] LineBB = CreateLineBB();
    // 两格之间路径位棋盘表（含终点，用于阻挡与将军判断）。
    public static readonly Bitboard[,] BetweenBB = CreateBetweenBB();
    // 反向炮隔山路径表：记录炮以某格为炮架时能攻击到的格子。
    public static readonly Bitboard[,] InverseRayPassBB = CreateInverseRayPassBB();
    // 将/士移动后对马、相蹩腿与塞象眼影响的间接阻挡表。
    public static readonly Bitboard[,] LeaperPassBB = CreateLeaperPassBB();

    // 构建 LineBB 共线直线位棋盘表。
    private static Bitboard[,] CreateLineBB()
    {
        var t = new Bitboard[(int)Square.SquareNb, (int)Square.SquareNb];
        for (int s1 = 0; s1 < (int)Square.SquareNb; ++s1)
            for (int s2 = 0; s2 < (int)Square.SquareNb; ++s2)
                if (AttacksBb(PieceType.Rook, (Square)s1).Test((Square)s2))
                    t[s1, s2] = (AttacksBb(PieceType.Rook, (Square)s1) &
                                 AttacksBb(PieceType.Rook, (Square)s2)) | Bitboards.SquareBb((Square)s1) | Bitboards.SquareBb((Square)s2);
        return t;
    }

    // 构建 BetweenBB 两格间路径位棋盘表（含终点）。
    private static Bitboard[,] CreateBetweenBB()
    {
        var t = new Bitboard[(int)Square.SquareNb, (int)Square.SquareNb];
        for (int s1 = 0; s1 < (int)Square.SquareNb; ++s1)
            for (int s2 = 0; s2 < (int)Square.SquareNb; ++s2)
            {
                if (AttacksBb(PieceType.Rook, (Square)s1).Test((Square)s2))
                    t[s1, s2] = AttacksBb(PieceType.Rook, (Square)s1, Bitboards.SquareBb((Square)s2)) &
                                AttacksBb(PieceType.Rook, (Square)s2, Bitboards.SquareBb((Square)s1));
                if (AttacksBb(PieceType.Knight, (Square)s1).Test((Square)s2))
                    t[s1, s2] |= LameLeaperPath((Direction)(s2 - s1), (Square)s1, true);
                t[s1, s2] |= Bitboards.SquareBb((Square)s2);
            }
        return t;
    }

    // 构建 InverseRayPassBB 反向炮隔山路径表。
    private static Bitboard[,] CreateInverseRayPassBB()
    {
        var t = new Bitboard[(int)Square.SquareNb, (int)Square.SquareNb];
        for (int s1 = 0; s1 < (int)Square.SquareNb; ++s1)
            for (int s2 = 0; s2 < (int)Square.SquareNb; ++s2)
                if (AttacksBb(PieceType.Rook, (Square)s1).Test((Square)s2))
                    t[s2, s1] = AttacksBb(PieceType.Cannon, (Square)s1, Bitboards.SquareBb((Square)s2));
        return t;
    }

    // 构建 LeaperPassBB 将/士对马、相蹩腿的间接阻挡表。
    private static Bitboard[,] CreateLeaperPassBB()
    {
        var t = new Bitboard[(int)Square.SquareNb, (int)Square.SquareNb];
        for (int s1 = 0; s1 < (int)Square.SquareNb; ++s1)
            for (int s2 = 0; s2 < (int)Square.SquareNb; ++s2)
            {
                if (UnconstrainedAttacksBb(PieceType.King, (Square)s1).Test((Square)s2))
                    t[s1, s2] |= AttacksBb(PieceType.Knight, (Square)s1) &
                                 UnconstrainedAttacksBb(PieceType.Advisor, (Square)s2);
                if (UnconstrainedAttacksBb(PieceType.Advisor, (Square)s1).Test((Square)s2))
                    t[s1, s2] |= AttacksBb(PieceType.Bishop, (Square)s1) &
                                 UnconstrainedAttacksBb(PieceType.Advisor, (Square)s2);
            }
        return t;
    }

    // 查询 s1 与 s2 所在的整条直线/横线位棋盘（两格不同线时为空）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard LineBb(Square s1, Square s2)
    {
        return LineBB[(byte)s1, (byte)s2];
    }

    // 查询 s1 到 s2 之间的路径位棋盘（含终点 s2）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard BetweenBb(Square s1, Square s2)
    {
        return BetweenBB[(byte)s1, (byte)s2];
    }

    // 查询炮在 s1、s2 之间隔一子形成炮架时的反向穿透格。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard RayPassBb(Square s1, Square s2)
    {
        return InverseRayPassBB[(byte)s2, (byte)s1];
    }

    // 查询 s1 到 s2 时受将/士阻挡影响的马、相通行格。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard LeaperPassBb(Square s1, Square s2)
    {
        return LeaperPassBB[(byte)s1, (byte)s2];
    }

    // 判断 s3 是否与 s1、s2 处于同一直线或横线上（即共线）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool Aligned(Square s1, Square s2, Square s3)
    {
        return LineBb(s1, s2).Test(s3);
    }
}
