// 移植自 Pikafish/src/movegen.h、movegen.cpp
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Board;

/// <summary>着法生成类型。</summary>
public enum GenType
{
    /// <summary>仅生成吃子着法。</summary>
    Captures,
    /// <summary>仅生成非吃子的安静着法。</summary>
    Quiets,
    /// <summary>生成应将着法。</summary>
    Evasions,
    /// <summary>生成全部合法着法。</summary>
    All,
}

/// <summary>中国象棋着法生成器。</summary>
public static class Movegen
{
    /// <summary>生成指定类型的全部合法着法，返回数量。</summary>
    public static int Generate(Position pos, GenType type, Span<Move> moveList)
    {
        int n = 0;
        if (type == GenType.All)
        {
            if (pos.Checkers().NonZero)
                return Generate(pos, GenType.Evasions, moveList);
            n = Generate(pos, GenType.Captures, moveList);
            n += Generate(pos, GenType.Quiets, moveList[n..]);
            return n;
        }
        return GenerateTyped(pos, type, moveList, ref n);
    }

    /// <summary>按指定类型生成着法并计算王的安全目标格。</summary>
    private static int GenerateTyped(Position pos, GenType type, Span<Move> moveList, ref int n)
    {
        Color us = pos.SideToMove;
        Square ksq = pos.KingSquare(us);
        Bitboard target = type switch
        {
            GenType.Evasions => ~pos.Pieces(us),
            GenType.Captures => pos.Pieces(us.Flip()),
            _ => ~pos.Pieces(),
        };

        Bitboard constrained = pos.BlockersForKing(us);
        if (type == GenType.Evasions)
        {
            Bitboard checkers = pos.Checkers() & pos.Pieces(us.Flip(), PieceType.Cannon);
            foreach (Square s in checkers.Squares())
                constrained |= Attacks.BetweenBb(ksq, s) & pos.Pieces(us);
        }

        Bitboard safeTarget = target;
        if (type != GenType.Captures)
            safeTarget = LegalTargets(pos, pos.Pieces(),
                                      type == GenType.Evasions ? pos.Checkers() : default, target, type);

        GenerateForPiece(pos, PieceType.Pawn, type, moveList, ref n, target, us, constrained, safeTarget);
        GenerateForPiece(pos, PieceType.Bishop, type, moveList, ref n, target, us, constrained, safeTarget);
        GenerateForPiece(pos, PieceType.Advisor, type, moveList, ref n, target, us, constrained, safeTarget);
        GenerateForPiece(pos, PieceType.Knight, type, moveList, ref n, target, us, constrained, safeTarget);
        GenerateForPiece(pos, PieceType.Cannon, type, moveList, ref n, target, us, constrained, safeTarget);
        GenerateForPiece(pos, PieceType.Rook, type, moveList, ref n, target, us, constrained, safeTarget);

        Bitboard b = Attacks.AttacksBb(PieceType.King, ksq) & target;
        if (b.NonZero)
            b &= ~pos.ThreatsBy(PieceType.AllPieces);
        foreach (Square to in b.Squares())
            moveList[n++] = Move.Make(ksq, to);
        return n;
    }

    /// <summary>剔除会导致己方被将军的目标格，得到安全目标位棋盘。</summary>
    private static Bitboard LegalTargets(Position pos, Bitboard occupied, Bitboard checkers,
                                         Bitboard target, GenType type)
    {
        Color us = pos.SideToMove;
        Square ksq = pos.KingSquare(us);
        while (checkers.NonZero)
        {
            Square s = checkers.Lsb();
            checkers ^= Bitboards.SquareBb(s);
            target &= pos.PieceOn(s).TypeOf() == PieceType.Cannon
                ? (Attacks.BetweenBb(ksq, s) & ~occupied) | Bitboards.SquareBb(s)
                : Attacks.BetweenBb(ksq, s);
        }
        if (type != GenType.Captures && target.NonZero)
        {
            Bitboard cannons = Attacks.AttacksBb(PieceType.Rook, ksq) & pos.Pieces(us.Flip(), PieceType.Cannon);
            foreach (Square s in cannons.Squares())
            {
                Bitboard between = Attacks.BetweenBb(ksq, s) ^ Bitboards.SquareBb(s);
                if (!(between & occupied))
                    target &= ~between;
            }
        }
        return target;
    }

    /// <summary>为指定兵种生成着法并过滤被牵制棋子的非法目标。</summary>
    private static void GenerateForPiece(Position pos, PieceType pt, GenType type,
                                         Span<Move> moveList, ref int n,
                                         Bitboard target, Color us, Bitboard constrained, Bitboard safeTarget)
    {
        foreach (Square from in pos.Pieces(us, pt).Squares())
        {
            Bitboard b = default;
            Bitboard moveTarget = (constrained & Bitboards.SquareBb(from)).NonZero ? target : safeTarget;
            if (pt != PieceType.Cannon)
            {
                b = (pt != PieceType.Pawn
                        ? Attacks.AttacksBb(pt, from, pos.Pieces())
                        : Attacks.AttacksBb(PieceType.Pawn, from, us)) & moveTarget;
            }
            else
            {
                if (type != GenType.Quiets)
                    b |= Attacks.AttacksBb(PieceType.Cannon, from, pos.Pieces()) & pos.Pieces(us.Flip());
                if (type != GenType.Captures)
                    b |= Attacks.AttacksBb(PieceType.Rook, from, pos.Pieces()) & ~pos.Pieces();
                b &= moveTarget;
            }

            if (b.NonZero && (constrained & Bitboards.SquareBb(from)).NonZero)
            {
                Bitboard occupied = pos.Pieces() ^ Bitboards.SquareBb(from);
                b = LegalTargets(pos, occupied,
                                 pos.CheckersTo(us.Flip(), pos.KingSquare(us), occupied), b, type);
            }
            foreach (Square to in b.Squares())
                moveList[n++] = Move.Make(from, to);
        }
    }

    /// <summary>生成当前局面的全部着法并返回数组。</summary>
    public static Move[] GenerateAll(Position pos)
    {
        Span<Move> buffer = stackalloc Move[Values.MaxMoves];
        int count = Generate(pos, GenType.All, buffer);
        return buffer[..count].ToArray();
    }
}
