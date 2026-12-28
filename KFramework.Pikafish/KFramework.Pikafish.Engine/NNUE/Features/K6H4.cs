// 移植自 Pikafish/src/nnue/features/k6h4.h、k6h4.cpp
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;
using File = KFramework.Pikafish.Engine.Core.File;

namespace KFramework.Pikafish.Engine.NNUE.Features;

/// <summary>
/// K6H4 特征：己方帅位置（6 桶）+ 己方车/马炮存在性（4 块）+ 子力位置，含中线镜像编码。
/// </summary>
public static class K6H4
{
    /// <summary>K6H4 架构的哈希标识。</summary>
    public const uint HashValue = 0xAB005CEFu;
    /// <summary>单个桶内的位置特征数量。</summary>
    public const uint PS_NB = 689;
    /// <summary>PSQ 块数量（按车与马炮存在性划分）。</summary>
    public const int NumBlocks = 4;
    /// <summary>单个 PSQ 块的维度（6 桶 × PS_NB）。</summary>
    public const uint BlockDimensions = 6 * PS_NB;
    /// <summary>K6H4 特征总维度。</summary>
    public const uint Dimensions = NumBlocks * BlockDimensions;
    /// <summary>局面中活动位置特征的最大数量。</summary>
    public const uint MaxActiveDimensions = 32;
    /// <summary>中线镜像平衡判定的比较基准编码。</summary>
    public const ulong BalanceEncoding = 0xA4A9285316E9D3A7UL;

    /// <summary>PSQ 块编号与镜像标志的组合标识。</summary>
    public readonly struct K6H4Block : IEquatable<K6H4Block>
    {
        /// <summary>攻击桶编号。</summary>
        public readonly byte AttackBucket;
        /// <summary>是否启用文件镜像。</summary>
        public readonly bool Mirror;

        /// <summary>由桶编号与镜像标志构造块标识。</summary>
        public K6H4Block(byte attackBucket, bool mirror)
        {
            AttackBucket = attackBucket;
            Mirror = mirror;
        }

        /// <summary>比较桶编号与镜像标志是否相同。</summary>
        public bool Equals(K6H4Block other)
        {
            return AttackBucket == other.AttackBucket && Mirror == other.Mirror;
        }
        /// <summary>对象比较重写。</summary>
        public override bool Equals(object? obj)
        {
            return obj is K6H4Block b && Equals(b);
        }
        /// <summary>由桶编号与镜像标志生成哈希值。</summary>
        public override int GetHashCode()
        {
            return (AttackBucket << 1) | (Mirror ? 1 : 0);
        }
        /// <summary>块标识不等运算符。</summary>
        public static bool operator !=(K6H4Block a, K6H4Block b)
        {
            return !a.Equals(b);
        }
        /// <summary>块标识相等运算符。</summary>
        public static bool operator ==(K6H4Block a, K6H4Block b)
        {
            return a.Equals(b);
        }
    }

    /// <summary>各类棋子合法摆放格子的位棋盘。</summary>
    public static readonly Bitboard[] ValidBB = CreateValidBB();
    /// <summary>参与特征编码的全部 14 种棋子。</summary>
    public static readonly Piece[] AllPieces =
    {
        Piece.W_Rook, Piece.W_Advisor, Piece.W_Cannon, Piece.W_Pawn,
        Piece.W_Knight, Piece.W_Bishop, Piece.W_King,
        Piece.B_Rook, Piece.B_Advisor, Piece.B_Cannon, Piece.B_Pawn,
        Piece.B_Knight, Piece.B_Bishop, Piece.B_King,
    };

    // 构造各类棋子的合法摆放位置位棋盘。
    // 数组下标与 Piece 编码对齐（共 16 槽）：
    // 0=NoPiece、1~7=红方 车/士/炮/兵/马/相/帅、8=Piece 枚举中不存在的空槽（黑方编码从 9 开始）、
    // 9~15=黑方 车/士/炮/卒/马/象/将。
    // 这些位棋盘用于 PSQOffsets 紧凑编号：只有该棋子规则上可能出现的格子才分配特征偏移。
    private static Bitboard[] CreateValidBB()
    {
        return new[]
        {
            // 0: NoPiece
            default,
            // 1: 红车 R，全盘任意格
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],
            // 2: 红士 A，红方九宫内 5 个斜线点（d0、f0、e1、d2、f2）
            ((Bitboards.Rank0BB | Bitboards.Rank2BB) & (Bitboards.FileDBB | Bitboards.FileFBB)) | (Bitboards.Rank1BB & Bitboards.FileEBB),
            // 3: 红炮 C，全盘任意格
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],
            // 4: 红兵 P，过河前限兵列（A/C/E/G/I 列），过河后任意格，且不可后退
            Bitboards.PawnBB[0],
            // 5: 红马 N，全盘任意格
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],
            // 6: 红相 B，7 个“田”字落点（c0、g0、a2、e2、i2、c4、g4）
            ((Bitboards.Rank0BB | Bitboards.Rank4BB) & (Bitboards.FileCBB | Bitboards.FileGBB)) | (Bitboards.Rank2BB & (Bitboards.FileABB | Bitboards.FileEBB | Bitboards.FileIBB)),
            // 7: 红帅 K，仅红方九宫 d、e 两列（f 列由中线镜像映射到 d 列，不重复分配偏移）
            Bitboards.HalfBB[0] & Bitboards.Palace & ~Bitboards.FileFBB,
            // 8: Piece 枚举中不存在的空槽（数组仍保留该索引以对齐 0~15 编码）
            default,
            // 9: 黑车 r，全盘任意格
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],
            // 10: 黑士 a，黑方九宫内 5 个斜线点（d7、f7、e8、d9、f9）
            ((Bitboards.Rank7BB | Bitboards.Rank9BB) & (Bitboards.FileDBB | Bitboards.FileFBB)) | (Bitboards.Rank8BB & Bitboards.FileEBB),
            // 11: 黑炮 c，全盘任意格
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],
            // 12: 黑卒 p，过河前限兵列，过河后任意格，且不可后退
            Bitboards.PawnBB[1],
            // 13: 黑马 n，全盘任意格
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],
            // 14: 黑象 b，7 个“田”字落点（c5、g5、a7、e7、i7、c9、g9）
            ((Bitboards.Rank5BB | Bitboards.Rank9BB) & (Bitboards.FileCBB | Bitboards.FileGBB)) | (Bitboards.Rank7BB & (Bitboards.FileABB | Bitboards.FileEBB | Bitboards.FileIBB)),
            // 15: 黑将 k，黑方九宫内 d、e、f 三列
            Bitboards.HalfBB[1] & Bitboards.Palace,
        };
    }

    // (mirror << 3 | bucket)，与 C++ KingBuckets 字面量一致。
    private static readonly byte[] KingBucketSource =
    {
        0, 0, 0, 0, 1, 8, 0, 0, 0,
        0, 0, 0, 2, 3, 10, 0, 0, 0,
        0, 0, 0, 4, 5, 12, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0,
        0, 0, 0, 4, 5, 12, 0, 0, 0,
        0, 0, 0, 2, 3, 10, 0, 0, 0,
        0, 0, 0, 0, 1, 8, 0, 0, 0,
    };

    /// <summary>双方帅位置与中线镜像组合到桶号和镜像标志的查找表。</summary>
    public static readonly (int Bucket, bool Mirror)[,,] KingBuckets = CreateKingBuckets();

    // 由帅位置桶表预计算双方帅位置及中线镜像组合对应的桶号与镜像标志。
    private static (int, bool)[,,] CreateKingBuckets()
    {
        var v = new (int, bool)[(int)Square.SquareNb, (int)Square.SquareNb, 2];
        for (int ksq = 0; ksq < (int)Square.SquareNb; ++ksq)
            for (int oksq = 0; oksq < (int)Square.SquareNb; ++oksq)
                for (int midm = 0; midm <= 1; ++midm)
                {
                    byte kb = KingBucketSource[ksq];
                    int kingBucket = kb & 0x7;
                    int okingBucket = KingBucketSource[oksq] & 0x7;
                    bool mirror = (kb >> 3) != 0 ||
                                  ((kingBucket & 1) != 0 &&
                                   (((KingBucketSource[oksq] >> 3) != 0) || ((okingBucket & 1) != 0 && midm != 0)));
                    v[ksq, oksq, midm] = (kingBucket, mirror);
                }
        return v;
    }

    /// <summary>IndexMap[mirror][perspective==Black][square]。</summary>
    public static readonly byte[,,] IndexMap = CreateIndexMap();

    // 构造考虑镜像与黑方视角翻转的格子映射表。
    private static byte[,,] CreateIndexMap()
    {
        var v = new byte[2, 2, (int)Square.SquareNb];
        for (int m = 0; m < 2; ++m)
            for (int r = 0; r < 2; ++r)
                for (int s = 0; s < (int)Square.SquareNb; ++s)
                {
                    byte ss = (byte)s;
                    if (m != 0) ss = (byte)((Square)ss).FlipFile();
                    if (r != 0) ss = (byte)((Square)ss).FlipRank();
                    v[m, r, s] = ss;
                }
        return v;
    }

    /// <summary>各棋子各格子的中线镜像特征编码。</summary>
    public static readonly ulong[,] MidMirrorEncoding = CreateMidMirrorEncoding();

    // 按棋子类型与格子计算中线镜像编码，用于判断是否需要中线镜像。
    private static ulong[,] CreateMidMirrorEncoding()
    {
        var encodings = new ulong[(int)Piece.PieceNb, (int)Square.SquareNb];
        byte[,] shifts =
        {
            { 0, 0 }, { 44, 0 }, { 60, 38 }, { 47, 7 },
            { 53, 21 }, { 50, 14 }, { 57, 35 }, { 0, 0 },
        };
        for (int c = 0; c < 2; ++c)
            for (int pt = (int)PieceType.Rook; pt <= (int)PieceType.King; ++pt)
                for (int r = 0; r < (int)Rank.RankNb; ++r)
                    for (int f = 0; f < (int)File.FileNb; ++f)
                    {
                        ulong encoding = 0;
                        if (f != (int)File.FileE && pt != (int)PieceType.King)
                        {
                            int r_ = c == (int)Color.White ? r : (int)Rank.Rank9 - r;
                            int f_ = f < (int)File.FileE ? f : (int)File.FileI - f;
                            byte s1 = shifts[pt, 0], s2 = shifts[pt, 1];
                            ulong square = (ulong)((int)File.FileD - f_) * 10 + (ulong)r_;
                            if (pt == (int)PieceType.Advisor)
                                square = (ulong)(r_ / 2);
                            else if (pt == (int)PieceType.Bishop)
                                square = f_ == (int)File.FileA ? 2UL : (ulong)(r_ / 4);
                            else if (pt == (int)PieceType.Pawn)
                                square = 82 * square + (square * square) % 41;
                            encoding = (1UL << s1) | (square << s2);
                            if (f >= (int)File.FileE)
                                encoding = unchecked((ulong)-(long)encoding);
                        }
                        else if (f != (int)File.FileE && pt == (int)PieceType.King)
                            encoding = 1UL << 63;
                        Piece p = SquareOps.MakePiece((Color)c, (PieceType)pt);
                        Square sq = SquareOps.MakeSquare((File)f, (Rank)r);
                        encodings[(byte)p, (byte)sq] = encoding;
                    }
        return encodings;
    }

    /// <summary>PSQOffsets[piece][square]，按 AllPieces × 升序 square 与 ValidBB 紧凑编号。</summary>
    public static readonly ushort[,] PSQOffsets = CreatePSQOffsets();

    // 为 AllPieces 与合法格子按顺序分配紧凑的 PSQ 偏移。
    private static ushort[,] CreatePSQOffsets()
    {
        var offsets = new ushort[(int)Piece.PieceNb, (int)Square.SquareNb];
        int cumulative = 0;
        foreach (Piece pc in AllPieces)
            for (int sq = 0; sq < (int)Square.SquareNb; ++sq)
                if (ValidBB[(byte)pc].Test((Square)sq))
                    offsets[(byte)pc, sq] = (ushort)(cumulative++);
        return offsets;
    }

    /// <summary>返回指定 PSQ 块在特征空间中的起始偏移。</summary>
    public static uint BlockOffset(int block)
    {
        return (uint)block * BlockDimensions;
    }

    /// <summary>根据双方帅与中线附近棋子编码判断是否需要中线镜像。</summary>
    public static bool RequiresMidMirror(Position pos, Color c)
    {
        ulong ec = pos.MidEncoding(c), eo = pos.MidEncoding(c.Flip());
        return ((1UL << 63) & ec & eo) != 0 &&
               (ec < BalanceEncoding || (ec == BalanceEncoding && eo < BalanceEncoding));
    }

    /// <summary>根据当前局面与视角返回帅桶号及是否镜像。</summary>
    public static (int Bucket, bool Mirror) MakeKingBucket(Color perspective, Position pos)
    {
        Square ksq = pos.KingSquare(perspective);
        Square oksq = pos.KingSquare(perspective.Flip());
        return KingBuckets[(byte)ksq, (byte)oksq, RequiresMidMirror(pos, perspective) ? 1 : 0];
    }

    /// <summary>按视角、镜像与桶号将棋子位置映射为特征索引。</summary>
    public static uint MakeIndex(Color perspective, Square s, Piece pc, int bucket, bool mirror)
    {
        s = (Square)IndexMap[mirror ? 1 : 0, perspective == Color.Black ? 1 : 0, (byte)s];
        if (perspective == Color.Black)
            pc = pc.Flip();
        return (uint)(PSQOffsets[(byte)pc, (byte)s] + PS_NB * bucket);
    }

    /// <summary>将脏棋子记录转换为删除/新增的位置特征索引。</summary>
    public static void AppendChangedIndices(Color perspective, int bucket, bool mirror,
                                            in DirtyPiece diff, ref IndexList removed, ref IndexList added)
    {
        removed.Push((ushort)MakeIndex(perspective, diff.From, diff.Pc, bucket, mirror));
        if (diff.To != Square.SQ_NONE)
            added.Push((ushort)MakeIndex(perspective, diff.To, diff.Pc, bucket, mirror));
        if (diff.RemoveSq != Square.SQ_NONE)
            removed.Push((ushort)MakeIndex(perspective, diff.RemoveSq, diff.RemovePc, bucket, mirror));
    }

    /// <summary>根据车与马炮的存在性计算指定视角的 PSQ 块编号。</summary>
    public static int Block(Position pos, Color perspective)
    {
        int rook = Math.Min(2, pos.Count(perspective, PieceType.Rook));
        int knight = Math.Min(2, pos.Count(perspective, PieceType.Knight));
        int cannon = Math.Min(2, pos.Count(perspective, PieceType.Cannon));
        return (rook > 0 ? 2 : 0) + ((knight + cannon > 0) ? 1 : 0);
    }

    /// <summary>获取局面黑白双方的块与镜像状态快照。</summary>
    public static BlockState GetBlockState(Position pos)
    {
        return new(Block(pos, Color.White),
                                                                    MakeKingBucket(Color.White, pos).Mirror,
                                                                    Block(pos, Color.Black),
                                                                    MakeKingBucket(Color.Black, pos).Mirror);
    }

    /// <summary>黑白双方的 K6H4 块状态。</summary>
    public readonly struct BlockState
    {
        /// <summary>白方视角块状态。</summary>
        public readonly K6H4Block White;
        /// <summary>黑方视角块状态。</summary>
        public readonly K6H4Block Black;
        /// <summary>由双方块号与镜像标志构造块状态。</summary>
        public BlockState(int whiteBlock, bool whiteMirror, int blackBlock, bool blackMirror)
        {
            White = new K6H4Block((byte)whiteBlock, whiteMirror);
            Black = new K6H4Block((byte)blackBlock, blackMirror);
        }
        /// <summary>按颜色获取对应视角的块状态。</summary>
        public K6H4Block this[Color c]
        {
            get
            {
                return c == Color.White ? White : Black;
            }
        }
    }

    /// <summary>帅移动或块状态变化时需要刷新累加器。</summary>
    public static bool RequiresRefresh(in DirtyPiece diff, Color perspective, K6H4Block before, K6H4Block after)
    {
        return diff.Pc == SquareOps.MakePiece(perspective, PieceType.King) || before != after;
    }
}
