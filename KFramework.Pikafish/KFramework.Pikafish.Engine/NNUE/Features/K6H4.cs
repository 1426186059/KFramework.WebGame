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
    public const uint HashValue = 0xAB005CEFu;
    public const uint PS_NB = 689;
    public const int NumBlocks = 4;
    public const uint BlockDimensions = 6 * PS_NB;
    public const uint Dimensions = NumBlocks * BlockDimensions;
    public const uint MaxActiveDimensions = 32;
    public const ulong BalanceEncoding = 0xA4A9285316E9D3A7UL;

    public readonly struct K6H4Block : IEquatable<K6H4Block>
    {
        public readonly byte AttackBucket;
        public readonly bool Mirror;

        public K6H4Block(byte attackBucket, bool mirror)
        {
            AttackBucket = attackBucket;
            Mirror = mirror;
        }

        public bool Equals(K6H4Block other) => AttackBucket == other.AttackBucket && Mirror == other.Mirror;
        public override bool Equals(object? obj) => obj is K6H4Block b && Equals(b);
        public override int GetHashCode() => (AttackBucket << 1) | (Mirror ? 1 : 0);
        public static bool operator !=(K6H4Block a, K6H4Block b) => !a.Equals(b);
        public static bool operator ==(K6H4Block a, K6H4Block b) => a.Equals(b);
    }

    public static readonly Bitboard[] ValidBB = CreateValidBB();
    public static readonly Piece[] AllPieces =
    {
        Piece.W_Rook, Piece.W_Advisor, Piece.W_Cannon, Piece.W_Pawn,
        Piece.W_Knight, Piece.W_Bishop, Piece.W_King,
        Piece.B_Rook, Piece.B_Advisor, Piece.B_Cannon, Piece.B_Pawn,
        Piece.B_Knight, Piece.B_Bishop, Piece.B_King,
    };

    private static Bitboard[] CreateValidBB()
    {
        return new[]
        {
            default,                                                                                    // _
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],                                                  // R
            ((Bitboards.Rank0BB | Bitboards.Rank2BB) & (Bitboards.FileDBB | Bitboards.FileFBB)) | (Bitboards.Rank1BB & Bitboards.FileEBB), // A
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],                                                  // C
            Bitboards.PawnBB[0],                                                                        // P
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],                                                  // N
            ((Bitboards.Rank0BB | Bitboards.Rank4BB) & (Bitboards.FileCBB | Bitboards.FileGBB)) | (Bitboards.Rank2BB & (Bitboards.FileABB | Bitboards.FileEBB | Bitboards.FileIBB)), // B
            Bitboards.HalfBB[0] & Bitboards.Palace & ~Bitboards.FileFBB,                                // K
            default,                                                                                    // _
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],                                                  // r
            ((Bitboards.Rank7BB | Bitboards.Rank9BB) & (Bitboards.FileDBB | Bitboards.FileFBB)) | (Bitboards.Rank8BB & Bitboards.FileEBB), // a
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],                                                  // c
            Bitboards.PawnBB[1],                                                                        // p
            Bitboards.HalfBB[0] | Bitboards.HalfBB[1],                                                  // n
            ((Bitboards.Rank5BB | Bitboards.Rank9BB) & (Bitboards.FileCBB | Bitboards.FileGBB)) | (Bitboards.Rank7BB & (Bitboards.FileABB | Bitboards.FileEBB | Bitboards.FileIBB)), // b
            Bitboards.HalfBB[1] & Bitboards.Palace,                                                     // k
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

    public static readonly (int Bucket, bool Mirror)[,,] KingBuckets = CreateKingBuckets();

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

    public static readonly ulong[,] MidMirrorEncoding = CreateMidMirrorEncoding();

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

    private static ushort[,] CreatePSQOffsets()
    {
        var offsets = new ushort[(int)Piece.PieceNb, (int)Square.SquareNb];
        int cumulative = 0;
        foreach (Piece pc in AllPieces)
            for (int sq = 0; sq < (int)Square.SquareNb; ++sq)
                if (ValidBB[(byte)pc] & (Square)sq)
                    offsets[(byte)pc, sq] = (ushort)(cumulative++);
        return offsets;
    }

    public static uint BlockOffset(int block) => (uint)block * BlockDimensions;

    public static bool RequiresMidMirror(Position pos, Color c)
    {
        ulong ec = pos.MidEncoding(c), eo = pos.MidEncoding(c.Flip());
        return ((1UL << 63) & ec & eo) != 0 &&
               (ec < BalanceEncoding || (ec == BalanceEncoding && eo < BalanceEncoding));
    }

    public static (int Bucket, bool Mirror) MakeKingBucket(Color perspective, Position pos)
    {
        Square ksq = pos.KingSquare(perspective);
        Square oksq = pos.KingSquare(perspective.Flip());
        return KingBuckets[(byte)ksq, (byte)oksq, RequiresMidMirror(pos, perspective) ? 1 : 0];
    }

    public static uint MakeIndex(Color perspective, Square s, Piece pc, int bucket, bool mirror)
    {
        s = (Square)IndexMap[mirror ? 1 : 0, perspective == Color.Black ? 1 : 0, (byte)s];
        if (perspective == Color.Black)
            pc = pc.Flip();
        return (uint)(PSQOffsets[(byte)pc, (byte)s] + PS_NB * bucket);
    }

    public static void AppendChangedIndices(Color perspective, int bucket, bool mirror,
                                            in DirtyPiece diff, ref IndexList removed, ref IndexList added)
    {
        removed.Push((ushort)MakeIndex(perspective, diff.From, diff.Pc, bucket, mirror));
        if (diff.To != Square.SQ_NONE)
            added.Push((ushort)MakeIndex(perspective, diff.To, diff.Pc, bucket, mirror));
        if (diff.RemoveSq != Square.SQ_NONE)
            removed.Push((ushort)MakeIndex(perspective, diff.RemoveSq, diff.RemovePc, bucket, mirror));
    }

    public static int Block(Position pos, Color perspective)
    {
        int rook = Math.Min(2, pos.Count(perspective, PieceType.Rook));
        int knight = Math.Min(2, pos.Count(perspective, PieceType.Knight));
        int cannon = Math.Min(2, pos.Count(perspective, PieceType.Cannon));
        return (rook > 0 ? 2 : 0) + ((knight + cannon > 0) ? 1 : 0);
    }

    public static BlockState GetBlockState(Position pos) => new(Block(pos, Color.White),
                                                                MakeKingBucket(Color.White, pos).Mirror,
                                                                Block(pos, Color.Black),
                                                                MakeKingBucket(Color.Black, pos).Mirror);

    public readonly struct BlockState
    {
        public readonly K6H4Block White;
        public readonly K6H4Block Black;
        public BlockState(int whiteBlock, bool whiteMirror, int blackBlock, bool blackMirror)
        {
            White = new K6H4Block((byte)whiteBlock, whiteMirror);
            Black = new K6H4Block((byte)blackBlock, blackMirror);
        }
        public K6H4Block this[Color c] => c == Color.White ? White : Black;
    }

    public static bool RequiresRefresh(in DirtyPiece diff, Color perspective, K6H4Block before, K6H4Block after)
    {
        return diff.Pc == SquareOps.MakePiece(perspective, PieceType.King) || before != after;
    }
}
