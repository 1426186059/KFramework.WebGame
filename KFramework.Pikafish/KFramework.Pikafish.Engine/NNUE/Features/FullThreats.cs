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
    /// <summary>FullThreats 架构的哈希标识。</summary>
    public const uint HashValue = 0x2C41EAEAu;
    /// <summary>威胁特征的总维度（45547）。</summary>
    public const uint Dimensions = 45547;
    /// <summary>局面中活动威胁特征的最大数量。</summary>
    public const uint MaxActiveDimensions = 64;

    // 合法的攻击者与被攻击者棋子组合表。
    private static readonly bool[,] ValidPairs = CreateValidPairs();
    // 威胁关系（攻击者、起点、终点、被攻击者）到特征索引的映射表。
    private static readonly ushort[,,,] ThreatOffsets = CreateThreatOffsets();

    // 从字符串表解析合法棋子配对关系。
    private static bool[,] CreateValidPairs()
    {
        // clang-format off
        string[] rows =
        {
            "0000000000000000", // 0: NoPiece
            "0111111101111110", // R
            "0111010001011100", // A
            "0111111101111110", // C
            "0001111000111110", // P
            "0111111101111110", // N
            "0101111101011100", // B
            "0000000000000000", // K
            "0000000000000000", // 8: Piece 枚举中不存在的空槽（保留索引以对齐 0~15 编码）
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

    // 枚举所有合法威胁并为每个组合分配紧凑特征偏移。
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
                // K6H4.ValidBB[attacker] 是这种棋子在规则上可能出现的全部格子（一个位棋盘集合）。
                // Bitboards.SquareBb(from) 是仅含 from 格的单位棋盘；两者相“交”即判断 from
                // 是否属于该棋子的合法格集合。改用 Test(from) 等价：落在集合内才继续，
                // 否则该 (棋子, 起点) 组合不可能出现在真实局面中，不分配威胁特征偏移。
                if (!K6H4.ValidBB[(byte)attacker].Test((Square)from)) continue;
                Square fromSq = (Square)from;
                // attacks：攻击者从 fromSq 出发能攻击到的所有目标格位棋盘（被攻击者是后面循环中的 attacked）。
                Bitboard attacks;
                switch (pt)
                {
                    case PieceType.Pawn:
                        // 兵/卒按颜色区分前进/横走方向。
                        attacks = Attacks.AttacksBb(PieceType.Pawn, fromSq, attacker.ColorOf());
                        break;
                    case PieceType.Cannon:
                        // 把 fromSq 相邻四格当作炮架，使炮覆盖所有可能隔子打到的更远同线格。
                        attacks = Attacks.SlidingAttack(PieceType.Cannon, fromSq,
                                                        Attacks.UnconstrainedAttacksBb(PieceType.King, fromSq));
                        break;
                    default:
                        // 其余棋子使用空棋盘伪合法攻击表。
                        attacks = Attacks.AttacksBb(pt, fromSq);
                        break;
                }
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

    /// <summary>按视角与镜像将威胁关系映射为特征索引。</summary>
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

    /// <summary>枚举局面中当前生效的全部威胁特征并追加到索引列表。</summary>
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

    /// <summary>将脏威胁记录转为指定视角的删除/新增特征索引。</summary>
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

    /// <summary>将脏威胁记录同时转为黑白两视角的删除/新增特征索引。</summary>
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
