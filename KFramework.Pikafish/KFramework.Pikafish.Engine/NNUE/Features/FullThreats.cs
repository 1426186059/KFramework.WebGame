// 移植自 Pikafish/src/nnue/features/full_threats.h、full_threats.cpp
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.NNUE.Features;

/// <summary>
/// FullThreats 特征：所有「攻击者棋子/起点/终点/被攻击者棋子」组合的威胁关系，
/// 通过预计算 ThreatOffsets 稠密映射到 45547 维特征空间。
/// </summary>
public static class FullThreats
{
    public const uint HashValue = 0x2C41EAEAu;
    public const uint Dimensions = 45547;
    public const uint MaxActiveDimensions = 64;

    private static readonly bool[,] ValidPairs = CreateValidPairs();
    private static readonly ushort[,,,] ThreatOffsets = CreateThreatOffsets();

    private static bool[,] CreateValidPairs()
    {
        // clang-format off
        string[] rows =
        {
            "0000000000000000", // _
            "0111111101111110", // R
            "0111010001011100", // A
            "0111111101111110", // C
            "0001111000111110", // P
            "0111111101111110", // N
            "0101111101011100", // B
            "0000000000000000", // K
            "0000000000000000", // _
            "0111111001111111", // r
            "0101110001110101", // a
            "0111111001111111", // c
            "0011111000011110", // p
            "0111111001111111", // n
            "0101110001011111", // b
            "0001110000110110", // k
        };
        // clang-format on
        var v = new bool[(int)Piece.PieceNb, (int)Piece.PieceNb];
        for (int a = 0; a < rows.Length; ++a)
            for (int b = 0; b < 16; ++b)
                v[a, b] = rows[a][b] == '1';
        return v;
    }

    private static ushort[,,,] CreateThreatOffsets()
    {
        var offsets = new ushort[(int)Piece.PieceNb, (int)Square.SquareNb, (int)Square.SquareNb, (int)Piece.PieceNb];
        for (int i = 0; i < (int)Piece.PieceNb; ++i)
            for (int j = 0; j < (int)Square.SquareNb; ++j)
                for (int k = 0; k < (int)Square.SquareNb; ++k)
                    for (int l = 0; l < (int)Piece.PieceNb; ++l)
                        offsets[i, j, k, l] = (ushort)Dimensions;

        int cumulative = 0;
        foreach (Piece attacker in K6H4.AllPieces)
        {
            PieceType pt = attacker.TypeOf();
            for (int from = 0; from < (int)Square.SquareNb; ++from)
            {
                if (!(K6H4.ValidBB[(byte)attacker] & (Square)from)) continue;
                Square fromSq = (Square)from;
                Bitboard attacks = pt switch
                {
                    PieceType.Pawn => Attacks.AttacksBb(PieceType.Pawn, fromSq, attacker.ColorOf()),
                    PieceType.Cannon => Attacks.SlidingAttack(PieceType.Cannon, fromSq,
                                            Attacks.UnconstrainedAttacksBb(PieceType.King, fromSq)),
                    _ => Attacks.AttacksBb(pt, fromSq),
                };
                foreach (Piece attacked in K6H4.AllPieces)
                {
                    if (!ValidPairs[(byte)attacker, (byte)attacked]) continue;
                    Bitboard targets = attacks & K6H4.ValidBB[(byte)attacked];
                    foreach (Square to in targets.Squares())
                    {
                        bool enemy = attacker.ColorOf() != attacked.ColorOf();
                        bool sameFile = fromSq.FileOf() == to.FileOf();
                        bool sameRank = fromSq.RankOf() == to.RankOf();
                        bool semiExcluded = pt == attacked.TypeOf()
                            && (pt != PieceType.Pawn || (enemy && sameFile) || (!enemy && sameRank))
                            && pt != PieceType.Knight;
                        if (!semiExcluded || from > (byte)to)
                            offsets[(byte)attacker, from, (byte)to, (byte)attacked] = (ushort)(cumulative++);
                    }
                }
            }
        }
        return offsets;
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    public static uint MakeIndex(Color perspective, Piece attacker, Square from, Square to,
                                 Piece attacked, bool mirror)
    {
        int m = mirror ? 1 : 0, r = perspective == Color.Black ? 1 : 0;
        from = (Square)K6H4.IndexMap[m, r, (byte)from];
        to = (Square)K6H4.IndexMap[m, r, (byte)to];
        if (perspective == Color.Black)
        {
            attacker = attacker.Flip();
            attacked = attacked.Flip();
        }
        return ThreatOffsets[(byte)attacker, (byte)from, (byte)to, (byte)attacked];
    }

    public static void AppendActiveIndices(Color perspective, Position pos, ref IndexList active)
    {
        Square ksq = pos.KingSquare(perspective);
        Square oksq = pos.KingSquare(perspective.Flip());
        bool mirror = K6H4.KingBuckets[(byte)ksq, (byte)oksq,
                                       K6H4.RequiresMidMirror(pos, perspective) ? 1 : 0].Mirror;
        Bitboard occupied = pos.Pieces();
        foreach (Square from in occupied.Squares())
        {
            Piece attacker = pos.PieceOn(from);
            PieceType pt = attacker.TypeOf();
            Color c = attacker.ColorOf();
            Bitboard attacks = (pt == PieceType.Pawn
                    ? Attacks.AttacksBb(PieceType.Pawn, from, c)
                    : Attacks.AttacksBb(pt, from, occupied)) & occupied;
            foreach (Square to in attacks.Squares())
            {
                Piece attacked = pos.PieceOn(to);
                uint index = MakeIndex(perspective, attacker, from, to, attacked, mirror);
                active.PushIfLt((ushort)index, (ushort)Dimensions);
            }
        }
    }

    public static void AppendChangedIndices(Color perspective, bool mirror, in DirtyThreats diff,
                                            ref IndexList removed, ref IndexList added)
    {
        for (int i = 0; i < diff.Count; ++i)
        {
            DirtyThreat dt = diff.List[i];
            ref IndexList insert = ref (dt.Add ? ref added : ref removed);
            uint index = MakeIndex(perspective, dt.Pc, dt.PcSq, dt.ThreatenedSq, dt.ThreatenedPc, mirror);
            insert.PushIfLt((ushort)index, (ushort)Dimensions);
        }
    }

    public static void AppendChangedIndicesBoth(bool whiteMirror, bool blackMirror, in DirtyThreats diff,
                                                ref IndexList whiteRemoved, ref IndexList whiteAdded,
                                                ref IndexList blackRemoved, ref IndexList blackAdded)
    {
        for (int i = 0; i < diff.Count; ++i)
        {
            DirtyThreat dt = diff.List[i];
            uint whiteIndex = MakeIndex(Color.White, dt.Pc, dt.PcSq, dt.ThreatenedSq, dt.ThreatenedPc, whiteMirror);
            uint blackIndex = MakeIndex(Color.Black, dt.Pc, dt.PcSq, dt.ThreatenedSq, dt.ThreatenedPc, blackMirror);
            ref IndexList whiteInsert = ref (dt.Add ? ref whiteAdded : ref whiteRemoved);
            ref IndexList blackInsert = ref (dt.Add ? ref blackAdded : ref blackRemoved);
            whiteInsert.PushIfLt((ushort)whiteIndex, (ushort)Dimensions);
            blackInsert.PushIfLt((ushort)blackIndex, (ushort)Dimensions);
        }
    }
}
