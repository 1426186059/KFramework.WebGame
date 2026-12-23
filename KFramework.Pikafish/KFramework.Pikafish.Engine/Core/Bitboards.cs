// 移植自 Pikafish/src/bitboard.h、bitboard.cpp、zobrist.h、misc.h（哈希工具）
using System.Runtime.CompilerServices;
using System.Text;

namespace KFramework.Pikafish.Engine.Core;

public static class Bitboards
{
    public static readonly Bitboard Palace = new(0xE07038UL, 0x70381CUL);
    public static readonly Bitboard FileABB = new(0x8040201008040201UL, 0x20100UL);
    public static readonly Bitboard FileBBB = FileABB << 1;
    public static readonly Bitboard FileCBB = FileABB << 2;
    public static readonly Bitboard FileDBB = FileABB << 3;
    public static readonly Bitboard FileEBB = FileABB << 4;
    public static readonly Bitboard FileFBB = FileABB << 5;
    public static readonly Bitboard FileGBB = FileABB << 6;
    public static readonly Bitboard FileHBB = FileABB << 7;
    public static readonly Bitboard FileIBB = FileABB << 8;

    public static readonly Bitboard[] FileBB =
    {
        FileABB, FileBBB, FileCBB, FileDBB, FileEBB, FileFBB, FileGBB, FileHBB, FileIBB,
    };

    public static readonly Bitboard Rank0BB = new(0x1FFUL);
    public static readonly Bitboard Rank1BB = Rank0BB << (9 * 1);
    public static readonly Bitboard Rank2BB = Rank0BB << (9 * 2);
    public static readonly Bitboard Rank3BB = Rank0BB << (9 * 3);
    public static readonly Bitboard Rank4BB = Rank0BB << (9 * 4);
    public static readonly Bitboard Rank5BB = Rank0BB << (9 * 5);
    public static readonly Bitboard Rank6BB = Rank0BB << (9 * 6);
    public static readonly Bitboard Rank7BB = Rank0BB << (9 * 7);
    public static readonly Bitboard Rank8BB = Rank0BB << (9 * 8);
    public static readonly Bitboard Rank9BB = Rank0BB << (9 * 9);

    public static readonly Bitboard[] RankBB =
    {
        Rank0BB, Rank1BB, Rank2BB, Rank3BB, Rank4BB,
        Rank5BB, Rank6BB, Rank7BB, Rank8BB, Rank9BB,
    };

    public static readonly Bitboard PawnFileBB = FileABB | FileCBB | FileEBB | FileGBB | FileIBB;
    public static readonly Bitboard[] HalfBB =
    {
        Rank0BB | Rank1BB | Rank2BB | Rank3BB | Rank4BB,
        Rank5BB | Rank6BB | Rank7BB | Rank8BB | Rank9BB,
    };
    public static readonly Bitboard[] PawnBB =
    {
        HalfBB[(int)Color.Black] | ((Rank3BB | Rank4BB) & PawnFileBB),
        HalfBB[(int)Color.White] | ((Rank6BB | Rank5BB) & PawnFileBB),
    };

    public static readonly Bitboard[] SquareBB = CreateSquareBB();
    private static Bitboard[] CreateSquareBB()
    {
        var result = new Bitboard[(int)Square.SquareNb];
        for (int s = 0; s < result.Length; ++s) result[s] = Bitboard.FromSquare((Square)s);
        return result;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard SquareBb(Square s) => SquareBB[(byte)s];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard RankBb(Rank r) => RankBB[(byte)r];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard RankBb(Square s) => RankBB[(byte)s.RankOf()];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard FileBb(File f) => FileBB[(byte)f];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard FileBb(Square s) => FileBB[(byte)s.FileOf()];

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool MoreThanOne(Bitboard b) => (b & (b - new Bitboard(1UL, 0UL))).NonZero;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard Shift(Bitboard b, Direction dir)
    {
        return dir switch
        {
            Direction.North => (b & ~Rank9BB) << (int)Direction.North,
            Direction.South => b >> (int)Direction.North,
            (Direction)(2 * (int)Direction.North) => (b & ~Rank9BB & ~Rank8BB) << (2 * (int)Direction.North),
            (Direction)(2 * (int)Direction.South) => b >> (2 * (int)Direction.North),
            Direction.East => (b & ~FileIBB) << (int)Direction.East,
            Direction.West => (b & ~FileABB) >> (int)Direction.East,
            Direction.NorthEast => (b & ~FileIBB) << (int)Direction.NorthEast,
            Direction.NorthWest => (b & ~FileABB) << (int)Direction.NorthWest,
            Direction.SouthEast => (b & ~FileIBB) >> (int)Direction.NorthWest,
            Direction.SouthWest => (b & ~FileABB) >> (int)Direction.NorthEast,
            _ => default,
        };
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FileDistance(Square x, Square y) => Math.Abs((int)x.FileOf() - (int)y.FileOf());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int RankDistance(Square x, Square y) => Math.Abs((int)x.RankOf() - (int)y.RankOf());

    public static readonly byte[,] SquareDistance = CreateSquareDistance();
    private static byte[,] CreateSquareDistance()
    {
        var d = new byte[(int)Square.SquareNb, (int)Square.SquareNb];
        for (int s1 = 0; s1 < (int)Square.SquareNb; ++s1)
            for (int s2 = 0; s2 < (int)Square.SquareNb; ++s2)
                d[s1, s2] = (byte)Math.Max(FileDistance((Square)s1, (Square)s2),
                                           RankDistance((Square)s1, (Square)s2));
        return d;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Distance(Square x, Square y) => SquareDistance[(byte)x, (byte)y];

    public static string Pretty(Bitboard b)
    {
        var sb = new StringBuilder();
        sb.Append("+---+---+---+---+---+---+---+---+---+\n");
        for (int r = (int)Rank.Rank9; r >= 0; --r)
        {
            for (int f = (int)File.FileA; f <= (int)File.FileI; ++f)
                sb.Append(b & SquareOps.MakeSquare((File)f, (Rank)r) ? "| X " : "|   ");
            sb.Append($"| {r}\n+---+---+---+---+---+---+---+---+---+\n");
        }
        sb.Append("  a   b   c   d   e   f   g   h   i\n");
        return sb.ToString();
    }
}

public static class Zobrist
{
    public static readonly ulong[,] Psq = GenerateKeys();

    private static ulong[,] GenerateKeys()
    {
        var k = new ulong[(int)Piece.PieceNb, (int)Square.SquareNb];
        ulong s = 1070372;
        ulong Next()
        {
            s ^= s >> 12;
            s ^= s << 25;
            s ^= s >> 27;
            return s * 2685821657736338717UL;
        }
        Piece[] pieces =
        {
            Piece.W_Rook, Piece.W_Advisor, Piece.W_Cannon, Piece.W_Pawn,
            Piece.W_Knight, Piece.W_Bishop, Piece.W_King,
            Piece.B_Rook, Piece.B_Advisor, Piece.B_Cannon, Piece.B_Pawn,
            Piece.B_Knight, Piece.B_Bishop, Piece.B_King,
        };
        foreach (Piece pc in pieces)
            for (int sq = 0; sq < (int)Square.SquareNb; ++sq)
                k[(byte)pc, sq] = Next() << 1;
        return k;
    }

    public const ulong Side = 1;
}

public static class HashUtil
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Combine(ref ulong seed, ulong x)
    {
        seed ^= unchecked(x + 0x9E3779B97F4A7C15UL + (seed << 6) + (seed >> 2));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Combine(ref nuint seed, nuint x)
    {
        seed ^= unchecked(x + 0x9E3779B9 + (seed << 6) + (seed >> 2));
    }

    public static ulong HashBytes(ReadOnlySpan<byte> data)
    {
        ulong h = 0x9E3779B97F4A7C15UL;
        foreach (byte b in data)
        {
            h ^= b;
            h *= 0x100000001B3UL;
        }
        return h;
    }
}
