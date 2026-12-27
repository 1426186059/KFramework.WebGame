// 移植自 Pikafish/src/bitboard.h、bitboard.cpp、zobrist.h、misc.h（哈希工具）
using System.Runtime.CompilerServices;
using System.Text;

namespace KFramework.Pikafish.Engine.Core;

/// <summary>棋盘各类预计算位棋盘常量、移位与几何距离工具。</summary>
public static class Bitboards
{
    // 九宫格位棋盘（双方将/帅与士/仕可活动的区域）。
    public static readonly Bitboard Palace = new(0xE07038UL, 0x70381CUL);
    // A 列（最左侧一列）位棋盘。
    public static readonly Bitboard FileABB = new(0x8040201008040201UL, 0x20100UL);
    // B 列位棋盘。
    public static readonly Bitboard FileBBB = FileABB << 1;
    // C 列位棋盘。
    public static readonly Bitboard FileCBB = FileABB << 2;
    // D 列位棋盘。
    public static readonly Bitboard FileDBB = FileABB << 3;
    // E 列（中路）位棋盘。
    public static readonly Bitboard FileEBB = FileABB << 4;
    // F 列位棋盘。
    public static readonly Bitboard FileFBB = FileABB << 5;
    // G 列位棋盘。
    public static readonly Bitboard FileGBB = FileABB << 6;
    // H 列位棋盘。
    public static readonly Bitboard FileHBB = FileABB << 7;
    // I 列（最右侧一列）位棋盘。
    public static readonly Bitboard FileIBB = FileABB << 8;

    // 按列索引 A~I 的位棋盘数组。
    public static readonly Bitboard[] FileBB =
    {
        FileABB, FileBBB, FileCBB, FileDBB, FileEBB, FileFBB, FileGBB, FileHBB, FileIBB,
    };

    // 第 0 行（红方底线）位棋盘。
    public static readonly Bitboard Rank0BB = new(0x1FFUL);
    // 第 1 行位棋盘。
    public static readonly Bitboard Rank1BB = Rank0BB << (9 * 1);
    // 第 2 行位棋盘。
    public static readonly Bitboard Rank2BB = Rank0BB << (9 * 2);
    // 第 3 行位棋盘。
    public static readonly Bitboard Rank3BB = Rank0BB << (9 * 3);
    // 第 4 行（红方兵行线）位棋盘。
    public static readonly Bitboard Rank4BB = Rank0BB << (9 * 4);
    // 第 5 行（黑方卒行线）位棋盘。
    public static readonly Bitboard Rank5BB = Rank0BB << (9 * 5);
    // 第 6 行位棋盘。
    public static readonly Bitboard Rank6BB = Rank0BB << (9 * 6);
    // 第 7 行位棋盘。
    public static readonly Bitboard Rank7BB = Rank0BB << (9 * 7);
    // 第 8 行位棋盘。
    public static readonly Bitboard Rank8BB = Rank0BB << (9 * 8);
    // 第 9 行（黑方底线）位棋盘。
    public static readonly Bitboard Rank9BB = Rank0BB << (9 * 9);

    // 按行索引 0~9 的位棋盘数组。
    public static readonly Bitboard[] RankBB =
    {
        Rank0BB, Rank1BB, Rank2BB, Rank3BB, Rank4BB,
        Rank5BB, Rank6BB, Rank7BB, Rank8BB, Rank9BB,
    };

    // 兵/卒初始所在列（A、C、E、G、I 列）的位棋盘。
    public static readonly Bitboard PawnFileBB = FileABB | FileCBB | FileEBB | FileGBB | FileIBB;
    // 按红黑半场划分的位棋盘（[0] 为 0~4 行红方半场，[1] 为 5~9 行黑方半场）。
    public static readonly Bitboard[] HalfBB =
    {
        Rank0BB | Rank1BB | Rank2BB | Rank3BB | Rank4BB,
        Rank5BB | Rank6BB | Rank7BB | Rank8BB | Rank9BB,
    };
    // 双方兵/卒的分布位棋盘（按颜色索引，含初始行与兵列）。
    public static readonly Bitboard[] PawnBB =
    {
        HalfBB[(int)Color.Black] | ((Rank3BB | Rank4BB) & PawnFileBB),
        HalfBB[(int)Color.White] | ((Rank6BB | Rank5BB) & PawnFileBB),
    };

    // 每个格子对应的单格位棋盘预计算数组。
    public static readonly Bitboard[] SquareBB = CreateSquareBB();
    // 初始化 SquareBB 单格位棋盘数组。
    private static Bitboard[] CreateSquareBB()
    {
        var result = new Bitboard[(int)Square.SquareNb];
        for (int s = 0; s < result.Length; ++s)
        {
            result[s] = Bitboard.FromSquare((Square)s);
        }
        return result;
    }

    // 获取指定格子对应的单格位棋盘。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard SquareBb(Square s)
    {
        return SquareBB[(byte)s];
    }

    // 获取指定行的位棋盘。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard RankBb(Rank r)
    {
        return RankBB[(byte)r];
    }

    // 获取指定格子所在行的位棋盘。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard RankBb(Square s)
    {
        return RankBB[(byte)s.RankOf()];
    }

    // 获取指定列的位棋盘。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard FileBb(File f)
    {
        return FileBB[(byte)f];
    }

    // 获取指定格子所在列的位棋盘。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard FileBb(Square s)
    {
        return FileBB[(byte)s.FileOf()];
    }

    // 判断位棋盘中是否至少有 2 个格子被置位。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool MoreThanOne(Bitboard b)
    {
        return (b & (b - new Bitboard(1UL, 0UL))).NonZero;
    }

    // 将位棋盘按指定方向整体平移（自动屏蔽越界行列）。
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

    // 计算两格之间的横向（列）距离。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int FileDistance(Square x, Square y)
    {
        return Math.Abs((int)x.FileOf() - (int)y.FileOf());
    }

    // 计算两格之间的纵向（行）距离。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int RankDistance(Square x, Square y)
    {
        return Math.Abs((int)x.RankOf() - (int)y.RankOf());
    }

    // 预计算的两格切比雪夫距离表（横向与纵向距离的最大值）。
    public static readonly byte[,] SquareDistance = CreateSquareDistance();
    // 初始化 SquareDistance 两格距离表。
    private static byte[,] CreateSquareDistance()
    {
        var d = new byte[(int)Square.SquareNb, (int)Square.SquareNb];
        for (int s1 = 0; s1 < (int)Square.SquareNb; ++s1)
            for (int s2 = 0; s2 < (int)Square.SquareNb; ++s2)
                d[s1, s2] = (byte)Math.Max(FileDistance((Square)s1, (Square)s2),
                                           RankDistance((Square)s1, (Square)s2));
        return d;
    }

    // 获取两格之间的切比雪夫距离。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int Distance(Square x, Square y)
    {
        return SquareDistance[(byte)x, (byte)y];
    }

    // 将位棋盘格式化为 9x10 的文本棋盘，便于调试打印。
    public static string Pretty(Bitboard b)
    {
        var sb = new StringBuilder();
        sb.Append("+---+---+---+---+---+---+---+---+---+\n");
        for (int r = (int)Rank.Rank9; r >= 0; --r)
        {
            for (int f = (int)File.FileA; f <= (int)File.FileI; ++f)
            {
                sb.Append(b.Test(SquareOps.MakeSquare((File)f, (Rank)r)) ? "| X " : "|   ");
            }
            sb.Append($"| {r}\n+---+---+---+---+---+---+---+---+---+\n");
        }
        sb.Append("  a   b   c   d   e   f   g   h   i\n");
        return sb.ToString();
    }
}

/// <summary>Zobrist 哈希键表与生成工具（用于局面哈希与置换表）。</summary>
public static class Zobrist
{
    // 各棋子（含颜色与类型）在各格子上的 Zobrist 键表。
    public static readonly ulong[,] Psq = GenerateKeys();

    // 使用 xorshift 随机序列生成各棋子落点的 Zobrist 键。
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
        {
            for (int sq = 0; sq < (int)Square.SquareNb; ++sq)
            {
                k[(byte)pc, sq] = Next() << 1;
            }
        }
        return k;
    }

    // 走子方（红/黑）变更时异或使用的 Zobrist 键。
    public const ulong Side = 1;
}

/// <summary>哈希混合辅助方法（对应 C++ misc.h 中的哈希工具）。</summary>
public static class HashUtil
{
    // 将 64 位值混合进哈希种子（boost::hash_combine 风格）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Combine(ref ulong seed, ulong x)
    {
        seed ^= unchecked(x + 0x9E3779B97F4A7C15UL + (seed << 6) + (seed >> 2));
    }

    // 将 nuint 值混合进哈希种子（平台原生宽度版本）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Combine(ref nuint seed, nuint x)
    {
        seed ^= unchecked(x + 0x9E3779B9 + (seed << 6) + (seed >> 2));
    }

    // 对字节序列计算 FNV 风格的 64 位哈希值。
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
