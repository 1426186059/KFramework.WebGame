// 移植自 Pikafish/src/types.h、misc.h（ValueList / DirtyThreat 等）
// 使用与 C++ 完全一致的编码：Square=0..89，Piece=(color<<3)|type，Move=(from<<7)|to。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.Pikafish.Engine.Core;

/// <summary>棋子颜色枚举（红方/黑方），枚举值同时用作方索引。</summary>
public enum Color : byte
{
    // 红方（先手方）。
    White = 0,
    // 黑方（后手方）。
    Black = 1,
    // 颜色数量常量，也用作“无颜色”的占位值。
    ColorNb = 2,
}

/// <summary>置换表边界类型（Alpha-Beta 剪枝结果类别）。</summary>
public enum Bound : byte
{
    // 无边界/空条目。
    None = 0,
    // 上界（fail-low）。
    Upper = 1,
    // 下界（fail-high）。
    Lower = 2,
    // 精确值（PV 节点）。
    Exact = Upper | Lower,
}

/// <summary>搜索分值类型别名，与 C++ Value = int 保持一致。</summary>
public enum Value : int
{
    // 零分值。
    Zero = 0,
    // 和棋分值（0）。
    Draw = 0,
    // 无效分值标记。
    None = 32002,
    // 无穷大分值（搜索窗口上界）。
    Infinite = 32001,
    // 将死分值基数（32000）。
    Mate = 32000,
}

/// <summary>搜索分值常量及胜负判定、将死分值构造辅助方法。</summary>
public static class Values
{
    // 零分值常量。
    public const int Zero = 0;
    // 和棋分值（与 Zero 相同为 0）。
    public const int Draw = 0;
    // 无效分值，表示分值未定义。
    public const int None = 32002;
    // 无穷大分值，用于全窗口搜索。
    public const int Infinite = 32001;
    // 将死分值基数。
    public const int Mate = 32000;
    // 最大步数内将死对方的分值下界。
    public const int MateInMaxPly = Mate - MaxPly;
    // 最大步数内被将死的分值上界。
    public const int MatedInMaxPly = -MateInMaxPly;

    // 单局面着法生成数量上限。
    public const int MaxMoves = 128;
    // 搜索最大层数（用于历史表与分值范围）。
    public const int MaxPly = 246;
    public const int MaxHist = 512; // 必须是 2 的幂

    // 车的子力价值。
    public const int RookValue = 1305;
    // 士/仕的子力价值。
    public const int AdvisorValue = 219;
    // 炮的子力价值。
    public const int CannonValue = 773;
    // 兵/卒的子力价值。
    public const int PawnValue = 144;
    // 马/傌的子力价值。
    public const int KnightValue = 720;
    // 象/相的子力价值。
    public const int BishopValue = 187;

    // 静态搜索（Quiescence）起始深度。
    public const int DepthQs = 0;
    // 标记节点尚未被搜索的深度值。
    public const int DepthUnsearched = -2;
    // 标记无深度/未指定深度。
    public const int DepthNone = -3;

    // 按棋子编码索引的子力价值表（与 Piece 枚举顺序对应）。
    public static readonly int[] PieceValue =
    {
        Zero, RookValue, AdvisorValue, CannonValue, PawnValue, KnightValue, BishopValue, Zero,
        Zero, RookValue, AdvisorValue, CannonValue, PawnValue, KnightValue, BishopValue, Zero,
    };

    // 判断分值是否有效（不等于 None）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsValid(int value)
    {
        return value != None;
    }

    // 判断分值是否达到胜势（将死对方区间）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsWin(int value)
    {
        return value >= MateInMaxPly;
    }

    // 判断分值是否处于败势（被将死区间）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsLoss(int value)
    {
        return value <= MatedInMaxPly;
    }

    // 判断分值是否为决定性结果（胜或负）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsDecisive(int value)
    {
        return IsWin(value) || IsLoss(value);
    }

    // 构造在 ply 步内将死对方的分值。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int MateIn(int ply)
    {
        return Mate - ply;
    }

    // 构造在 ply 步内被对方将死的分值。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int MatedIn(int ply)
    {
        return -Mate + ply;
    }
}


/// <summary>棋子类型枚举（车、士、炮、兵、马、相、将等，以及特殊的反向计算类型）。</summary>
public enum PieceType : byte
{
    /// <summary>无棋子类型（占位）。</summary>
    NoPieceType = 0,
    ///<summary> 车。</summary>
    Rook = 1,
    /// <summary>士/仕。</summary>
    Advisor = 2,
    /// <summary>炮。</summary>    
    Cannon = 3,
    /// <summary>兵/卒。</summary>  
    Pawn = 4,
    /// <summary>马/傌。</summary>  
    Knight = 5,
    /// <summary>象/相。</summary>  
    Bishop = 6,
    /// <summary>将/帅。</summary>  
    King = 7,
    /// <summary>马的目标侧类型（反向计算蹩腿用）。</summary>  
    KnightTo = 8,
    /// <summary>兵的目标侧类型（反向计算攻击用）。</summary>
    PawnTo = 9,
    /// <summary>所有棋子的掩码/枚举，值同 NoPieceType。</summary>
    AllPieces = 0,
    /// <summary>棋子类型数量（不含特殊类型）。</summary>
    PieceTypeNb = 8,
}

/// <summary>带颜色的棋子编码：((颜色 &lt;&lt; 3) | 类型)。</summary>
public enum Piece : byte
{
    // 空棋子。
    NoPiece = 0,
    // 红方车。
    W_Rook = 1,
    // 红方士。
    W_Advisor = 2,
    // 红方炮。
    W_Cannon = 3,
    // 红方兵。
    W_Pawn = 4,
    // 红方马。
    W_Knight = 5,
    // 红方相。
    W_Bishop = 6,
    // 红方帅。
    W_King = 7,
    // 黑方车。
    B_Rook = 9,
    // 黑方士。
    B_Advisor = 10,
    // 黑方炮。
    B_Cannon = 11,
    // 黑方卒。
    B_Pawn = 12,
    // 黑方马。
    B_Knight = 13,
    // 黑方象。
    B_Bishop = 14,
    // 黑方将。
    B_King = 15,
    // 棋子编码总数。
    PieceNb = 16,
}

/// <summary>棋盘格子编号枚举：行优先（Rank * 9 + File），共 90 格。</summary>
public enum Square : byte
{
    SQ_A0, SQ_B0, SQ_C0, SQ_D0, SQ_E0, SQ_F0, SQ_G0, SQ_H0, SQ_I0,
    SQ_A1, SQ_B1, SQ_C1, SQ_D1, SQ_E1, SQ_F1, SQ_G1, SQ_H1, SQ_I1,
    SQ_A2, SQ_B2, SQ_C2, SQ_D2, SQ_E2, SQ_F2, SQ_G2, SQ_H2, SQ_I2,
    SQ_A3, SQ_B3, SQ_C3, SQ_D3, SQ_E3, SQ_F3, SQ_G3, SQ_H3, SQ_I3,
    SQ_A4, SQ_B4, SQ_C4, SQ_D4, SQ_E4, SQ_F4, SQ_G4, SQ_H4, SQ_I4,
    SQ_A5, SQ_B5, SQ_C5, SQ_D5, SQ_E5, SQ_F5, SQ_G5, SQ_H5, SQ_I5,
    SQ_A6, SQ_B6, SQ_C6, SQ_D6, SQ_E6, SQ_F6, SQ_G6, SQ_H6, SQ_I6,
    SQ_A7, SQ_B7, SQ_C7, SQ_D7, SQ_E7, SQ_F7, SQ_G7, SQ_H7, SQ_I7,
    SQ_A8, SQ_B8, SQ_C8, SQ_D8, SQ_E8, SQ_F8, SQ_G8, SQ_H8, SQ_I8,
    SQ_A9, SQ_B9, SQ_C9, SQ_D9, SQ_E9, SQ_F9, SQ_G9, SQ_H9, SQ_I9,
    // 无效/空格标记。
    SQ_NONE = 90,
    // 棋盘格子总数。
    SquareNb = 90,
}

/// <summary>棋盘方向偏移量枚举（以线性格子编号的差值表示）。</summary>
public enum Direction : sbyte
{
    // 向上（行号 +1）。
    North = 9,
    // 向右（列号 +1）。
    East = 1,
    // 向下（行号 -1）。
    South = -North,
    // 向左（列号 -1）。
    West = -East,
    // 右上（行 +1、列 +1）。
    NorthEast = North + East,
    // 右下（行 -1、列 +1）。
    SouthEast = South + East,
    // 左下（行 -1、列 -1）。
    SouthWest = South + West,
    // 左上（行 +1、列 -1）。
    NorthWest = North + West,
}

/// <summary>棋盘列（纵线）枚举 A~I，共 9 列。</summary>
public enum File : byte
{
    FileA, FileB, FileC, FileD, FileE, FileF, FileG, FileH, FileI, FileNb,
}

/// <summary>棋盘行（横线）枚举 0~9，共 10 行。</summary>
public enum Rank : byte
{
    Rank0, Rank1, Rank2, Rank3, Rank4, Rank5, Rank6, Rank7, Rank8, Rank9, RankNb,
}

/// <summary>格子、棋子、颜色等基础编码转换与 UCI 坐标解析扩展方法。</summary>
public static class SquareOps
{
    // 切换颜色（红黑互换）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Color Flip(this Color c)
    {
        return (Color)((byte)c ^ 1);
    }

    // 切换棋子颜色并保留棋子类型。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Piece Flip(this Piece pc)
    {
        return (Piece)((byte)pc ^ 8);
    }

    // 由列与行组合出格子编号。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square MakeSquare(File f, Rank r)
    {
        return (Square)((byte)r * (byte)File.FileNb + (byte)f);
    }

    // 由颜色与棋子类型组合出棋子编码。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Piece MakePiece(Color c, PieceType pt)
    {
        return (Piece)(((byte)c << 3) + (byte)pt);
    }

    // 取棋子编码中的棋子类型部分（低 3 位）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PieceType TypeOf(this Piece pc)
    {
        return (PieceType)((byte)pc & 7);
    }

    // 取棋子编码中的颜色部分（高位）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Color ColorOf(this Piece pc)
    {
        return (Color)((byte)pc >> 3);
    }

    // 判断格子是否在有效棋盘范围内。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsOk(this Square s)
    {
        return s <= Square.SQ_I9;
    }

    // 取格子所在列。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static File FileOf(this Square s)
    {
        return (File)((byte)s % (byte)File.FileNb);
    }

    // 取格子所在行。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rank RankOf(this Square s)
    {
        return (Rank)((byte)s / (byte)File.FileNb);
    }

    // 将格子沿水平中线上下翻转（红黑视角互换）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square FlipRank(this Square s)
    {
        return MakeSquare(s.FileOf(), (Rank)((byte)Rank.Rank9 - (byte)s.RankOf()));
    }

    // 将格子沿垂直中线左右翻转。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square FlipFile(this Square s)
    {
        return MakeSquare((File)((byte)File.FileI - (byte)s.FileOf()), s.RankOf());
    }

    // 用种子经线性同余运算生成 64 位哈希键。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong MakeKey(ulong seed)
    {
        return unchecked(seed * 6364136223846793005UL + 1442695040888963407UL);
    }

    // 格子沿指定方向偏移（不检查越界）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square Add(this Square s, Direction d)
    {
        return (Square)((byte)s + (sbyte)d);
    }

    // 格子沿指定方向反向偏移（不检查越界）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square Sub(this Square s, Direction d)
    {
        return (Square)((byte)s - (sbyte)d);
    }

    // 取相反方向。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Direction Neg(this Direction d)
    {
        return (Direction)(-(sbyte)d);
    }

    // 将格子转换为 UCI 坐标字符串（如 "a0"）。
    public static string ToUci(this Square s)
    {
        return $"{(char)('a' + (byte)s.FileOf())}{(byte)s.RankOf()}";
    }

    // 解析 UCI 坐标字符串为格子，失败时返回 false。
    public static bool TryParseUci(string text, out Square square)
    {
        square = Square.SQ_NONE;
        if (text == null || text.Length != 2) return false;
        int f = text[0] - 'a';
        int r = text[1] - '0';
        if (f < 0 || f >= 9 || r < 0 || r >= 10) return false;
        square = MakeSquare((File)f, (Rank)r);
        return true;
    }
}

/// <summary>16 位着法编码，与 C++ Move 完全一致（bit0-6 目标，bit7-13 起点）。</summary>
public readonly struct Move : IEquatable<Move>
{
    // 打包的 16 位着法编码（bit0-6 目标格，bit7-13 起点）。
    private readonly ushort _data;

    // 由原始 16 位编码构造着法。
    public Move(ushort raw)
    {
        _data = raw;
    }

    // 由起点格与终点格构造着法。
    public Move(Square from, Square to)
    {
        _data = (ushort)(((byte)from << 7) + (byte)to);
    }

    // 创建从 from 到 to 的着法。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Move Make(Square from, Square to)
    {
        return new(from, to);
    }

    // 取着法的起点格。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Square FromSquare()
    {
        return (Square)((_data >> 7) & 0x7F);
    }

    // 取着法的终点格。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Square ToSquare()
    {
        return (Square)(_data & 0x7F);
    }

    // 判断着法是否有效（既非空着法也非空步）。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsOk()
    {
        return _data != 0 && _data != 129;
    }

    // 空着法（编码 0，表示没有着法）。
    public static Move None
    {
        get
        {
            return new(0);
        }
    }
    // 空步/跳过着法（编码 129，用于搜索空着裁剪）。
    public static Move Null
    {
        get
        {
            return new(129);
        }
    }

    // 返回着法的原始 16 位编码。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ushort Raw()
    {
        return _data;
    }

    // 比较两条着法的编码是否相同。
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(Move other)
    {
        return _data == other._data;
    }

    // 装箱相等比较。
    public override bool Equals(object? obj)
    {
        return obj is Move m && _data == m._data;
    }
    // 基于着法编码生成哈希值。
    public override int GetHashCode()
    {
        return unchecked((int)SquareOps.MakeKey(_data));
    }

    // 相等运算符：比较两条着法编码是否一致。
    public static bool operator ==(Move left, Move right)
    {
        return left._data == right._data;
    }
    // 不等运算符：比较两条着法编码是否不同。
    public static bool operator !=(Move left, Move right)
    {
        return left._data != right._data;
    }

    // 输出 UCI 着法字符串（无效着法输出 "0000" 或 "none"）。
    public override string ToString()
    {
        return IsOk()
            ? FromSquare().ToUci() + ToSquare().ToUci()
            : (_data == 129 ? "0000" : "none");
    }
}

/// <summary>
/// 128 位位棋盘（低 64 位 = 0..63 格，高 64 位 = 64..89 格），与 C++ u128 等价。
/// 棋盘 90 个格子每个对应 1 个比特：某格对应的比特为 1 就表示该格“在集合里”（即该格置位 / 被选中），
/// 例如棋子占位图子里值为 1 的格就是该棋子所在的格子，攻击图里值为 1 的格就是被攻击到的格子。
/// </summary>
public readonly struct Bitboard : IEquatable<Bitboard>
{
    /// <summary>低 64 位（0..63 格）。</summary>
    public readonly ulong Lo;
    /// <summary>高 64 位（64..89 格）。</summary>
    public readonly ulong Hi;

    /// <summary>由低/高 64 位构造位棋盘。</summary>
    public Bitboard(ulong lo, ulong hi = 0)
    {
        Lo = lo;
        Hi = hi;
    }

    /// <summary>是否为空（90 个格子里没有任何一格对应比特为 1）。</summary>
    public bool IsZero
    {
        get
        {
            return (Lo | Hi) == 0;
        }
    }
    /// <summary>是否非空（至少有一个格子对应比特为 1）。</summary>
    public bool NonZero
    {
        get
        {
            return (Lo | Hi) != 0;
        }
    }

    /// <summary>生成只标记指定这一格的位棋盘（即仅该格对应比特为 1）。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Bitboard FromSquare(Square s)
    {
        byte b = (byte)s;
        return b < 64 ? new Bitboard(1UL << b, 0) : new Bitboard(0, 1UL << (b - 64));
    }

    /// <summary>检测指定格是否被置位（该格对应比特是否为 1）。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Test(Square s)
    {
        byte b = (byte)s;
        return b < 64 ? ((Lo >> b) & 1) != 0 : ((Hi >> (b - 64)) & 1) != 0;
    }

    /// <summary>共有多少个格子被置位（即值为 1 的比特个数；两半分别 popcount 后相加）。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int PopCount()
    {
        return BitOperations.PopCount(Lo) + BitOperations.PopCount(Hi);
    }

    /// <summary>返回编号最小的被置位格（不修改位棋盘）。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Square Lsb()
    {
        return Lo != 0
            ? (Square)BitOperations.TrailingZeroCount(Lo)
            : (Square)(64 + BitOperations.TrailingZeroCount(Hi));
    }

    /// <summary>取出编号最小的被置位格，并把该格对应比特清 0；直接操作 ref 传入的低/高 64 位。</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Square PopLsb(ref ulong lo, ref ulong hi)
    {
        if (lo != 0)
        {
            int b = BitOperations.TrailingZeroCount(lo);
            lo &= lo - 1;
            return (Square)b;
        }
        int h = BitOperations.TrailingZeroCount(hi);
        hi &= hi - 1;
        return (Square)(64 + h);
    }

    /// <summary>检测位棋盘是否包含指定格，等价于 Test(s)。</summary>
    public static bool operator &(Bitboard b, Square s)
    {
        return b.Test(s);
    }
    /// <summary>把指定格并入位棋盘。</summary>
    public static Bitboard operator |(Bitboard b, Square s)
    {
        return b | FromSquare(s);
    }
    /// <summary>用指定格翻转位棋盘中的对应位。</summary>
    public static Bitboard operator ^(Bitboard b, Square s)
    {
        return b ^ FromSquare(s);
    }
    /// <summary>把指定格并入位棋盘（左操作数形式）。</summary>
    public static Bitboard operator |(Square s, Bitboard b)
    {
        return b | FromSquare(s);
    }
    /// <summary>按位与。</summary>
    public static Bitboard operator &(Bitboard a, Bitboard b)
    {
        return new(a.Lo & b.Lo, a.Hi & b.Hi);
    }
    /// <summary>按位或。</summary>
    public static Bitboard operator |(Bitboard a, Bitboard b)
    {
        return new(a.Lo | b.Lo, a.Hi | b.Hi);
    }
    /// <summary>按位异或。</summary>
    public static Bitboard operator ^(Bitboard a, Bitboard b)
    {
        return new(a.Lo ^ b.Lo, a.Hi ^ b.Hi);
    }
    /// <summary>128 位无符号加法，低位进位到高位（模 2^128）。</summary>
    public static Bitboard operator +(Bitboard a, Bitboard b)
    {
        ulong lo = unchecked(a.Lo + b.Lo);
        ulong hi = unchecked(a.Hi + b.Hi + (lo < a.Lo ? 1UL : 0UL));
        return new Bitboard(lo, hi);
    }
    /// <summary>128 位无符号减法，低位借位到高位（模 2^128）。</summary>
    public static Bitboard operator -(Bitboard a, Bitboard b)
    {
        ulong lo = unchecked(a.Lo - b.Lo);
        ulong hi = unchecked(a.Hi - b.Hi - (a.Lo < b.Lo ? 1UL : 0UL));
        return new Bitboard(lo, hi);
    }
    /// <summary>按位取反。</summary>
    public static Bitboard operator ~(Bitboard a)
    {
        return new(~a.Lo, ~a.Hi);
    }
    /// <summary>左移；shift ≤ 0 原样返回，shift ≥ 128 返回空位棋盘。</summary>
    public static Bitboard operator <<(Bitboard a, int shift)
    {
        if (shift <= 0) return a;
        if (shift >= 128) return default;
        return shift < 64
            ? new Bitboard(a.Lo << shift, (a.Hi << shift) | (a.Lo >> (64 - shift)))
            : new Bitboard(0, a.Lo << (shift - 64));
    }
    /// <summary>右移；shift ≤ 0 原样返回，shift ≥ 128 返回空位棋盘。</summary>
    public static Bitboard operator >>(Bitboard a, int shift)
    {
        if (shift <= 0) return a;
        if (shift >= 128) return default;
        return shift < 64
            ? new Bitboard((a.Lo >> shift) | (a.Hi << (64 - shift)), a.Hi >> shift)
            : new Bitboard(a.Hi >> (shift - 64), 0);
    }
    /// <summary>逻辑非：是否为空位棋盘。</summary>
    public static bool operator !(Bitboard a)
    {
        return a.IsZero;
    }
    /// <summary>允许把 Square 隐式当作只含该格的位棋盘使用。</summary>
    public static implicit operator Bitboard(Square s)
    {
        return FromSquare(s);
    }
    /// <summary>相等比较：低/高 64 位都相同。</summary>
    public static bool operator ==(Bitboard a, Bitboard b)
    {
        return a.Lo == b.Lo && a.Hi == b.Hi;
    }
    /// <summary>不等比较：任一半不同即不等。</summary>
    public static bool operator !=(Bitboard a, Bitboard b)
    {
        return !(a == b);
    }
    /// <summary>结构体相等实现。</summary>
    public bool Equals(Bitboard other)
    {
        return this == other;
    }
    /// <summary>装箱相等实现。</summary>
    public override bool Equals(object? obj)
    {
        return obj is Bitboard b && this == b;
    }
    /// <summary>哈希值由低/高两半组合。</summary>
    public override int GetHashCode()
    {
        return HashCode.Combine(Lo, Hi);
    }

    /// <summary>按编号升序枚举所有被置位的格子（即对应比特为 1 的格，与 C++ pop_lsb 迭代顺序一致）。</summary>
    public IEnumerable<Square> Squares()
    {
        ulong lo = Lo, hi = Hi;
        while (lo != 0)
        {
            int b = BitOperations.TrailingZeroCount(lo);
            yield return (Square)b;
            lo &= lo - 1;
        }
        while (hi != 0)
        {
            int b = BitOperations.TrailingZeroCount(hi);
            yield return (Square)(64 + b);
            hi &= hi - 1;
        }
    }
}

/// <summary>着法造成的棋子变化（供 NNUE 增量更新）。</summary>
public struct DirtyPiece
{
    // 移动的棋子。
    public Piece Pc;
    // 移动起点格。
    public Square From;
    // 移动终点格。
    public Square To;
    // 被吃掉棋子所在格（无吃子时无效）。
    public Square RemoveSq;
    // 被吃掉的棋子。
    public Piece RemovePc;
}

/// <summary>着法造成的威胁关系变化，打包成 32 位。</summary>
public readonly struct DirtyThreat
{
    // 移动棋子所在格在打包位中的偏移。
    public const int PcSqOffset = 0;
    // 被威胁格在打包位中的偏移。
    public const int ThreatenedSqOffset = 8;
    // 被威胁棋子在打包位中的偏移。
    public const int ThreatenedPcOffset = 16;
    // 移动棋子在打包位中的偏移。
    public const int PcOffset = 20;
    // 威胁新增/移除标志在打包位中的偏移。
    public const int AddOffset = 31;

    // 打包后的 32 位威胁变化数据。
    private readonly uint _data;

    // 由棋子、格子及新增标志构造一条威胁变化记录。
    public DirtyThreat(Piece pc, Piece threatenedPc, Square pcSq, Square threatenedSq, bool add)
    {
        _data = ((add ? 1u : 0u) << AddOffset)
              | ((uint)(byte)pc << PcOffset)
              | ((uint)(byte)threatenedPc << ThreatenedPcOffset)
              | ((uint)(byte)threatenedSq << ThreatenedSqOffset)
              | ((uint)(byte)pcSq << PcSqOffset);
    }

    // 发起威胁的移动棋子。
    public Piece Pc
    {
        get
        {
            return (Piece)((_data >> PcOffset) & 0xF);
        }
    }
    // 受到威胁的棋子。
    public Piece ThreatenedPc
    {
        get
        {
            return (Piece)((_data >> ThreatenedPcOffset) & 0xF);
        }
    }
    // 受到威胁的格子。
    public Square ThreatenedSq
    {
        get
        {
            return (Square)((_data >> ThreatenedSqOffset) & 0xFF);
        }
    }
    // 发起威胁的棋子所在格。
    public Square PcSq
    {
        get
        {
            return (Square)((_data >> PcSqOffset) & 0xFF);
        }
    }
    // 是否为新增威胁（false 表示威胁移除）。
    public bool Add
    {
        get
        {
            return (_data >> AddOffset) != 0;
        }
    }
    // 返回原始 32 位打包值。
    public uint Raw
    {
        get
        {
            return _data;
        }
    }
}

//[InlineArray(96)] 的核心用处是：
//在栈上（或嵌入其他类型内部）获得一块固定大小、连续布局的内存，从而完全避免堆分配和 GC 压力。
[InlineArray(96)]
public struct DirtyThreatArray
{
    // 内联数组的首元素占位（由编译器展开为 96 个 DirtyThreat）。
    private DirtyThreat _element0;
}

/// <summary>固定 32 个 ushort 的内联数组。</summary>
[InlineArray(32)]
public struct IndexArray32
{
    // 内联数组的首元素占位（由编译器展开为 32 个 ushort）。
    private ushort _element0;
}

/// <summary>固定 64 个 ushort 的内联数组。</summary>
[InlineArray(64)]
public struct IndexArray64
{
    // 内联数组的首元素占位（由编译器展开为 64 个 ushort）。
    private ushort _element0;
}

/// <summary>对应 C++ ValueList&lt;T, MaxSize&gt; 的固定容量、零分配列表。</summary>
public struct IndexList
{
    // 存放索引值的固定 64 元素存储区。
    private IndexArray64 _values;
    // 当前已存储的元素个数。
    private int _count;

    // 当前元素个数。
    public int Count
    {
        get
        {
            return _count;
        }
    }
    // 以 Span 暴露的 64 元素存储区。
    public Span<ushort> Values
    {
        get
        {
            return MemoryMarshal.CreateSpan(ref Unsafe.As<IndexArray64, ushort>(ref _values), 64);
        }
    }
    // 按索引读取元素值。
    public ushort this[int i]
    {
        get
        {
            return Values[i];
        }
    }

    // 清空列表（仅重置计数）。
    public void Clear()
    {
        _count = 0;
    }

    // 追加一个值到列表末尾并递增计数。
    public void Push(ushort value)
    {
        Values[_count++] = value;
    }

    // 写入当前槽位，仅当 value 小于 max 时才保留并递增计数。
    public void PushIfLt(ushort value, ushort max)
    {
        Values[_count] = value;
        if (value < max) _count++;
    }
}

/// <summary>固定容量 96 的威胁变化列表（供 NNUE 增量更新使用）。</summary>
public struct DirtyThreats
{
    // 存放威胁变化的固定 96 元素存储区。
    private DirtyThreatArray _values;
    // 当前已记录的威胁变化条数。
    private int _count;

    // 当前威胁变化条数。
    public int Count
    {
        get
        {
            return _count;
        }
    }
    // 以 Span 暴露的 96 元素存储区。
    public Span<DirtyThreat> List
    {
        get
        {
            return MemoryMarshal.CreateSpan(ref Unsafe.As<DirtyThreatArray, DirtyThreat>(ref _values), 96);
        }
    }

    // 清空威胁变化列表（仅重置计数）。
    public void Clear()
    {
        _count = 0;
    }

    // 追加一条威胁变化记录并递增计数。
    public void Push(DirtyThreat value)
    {
        List[_count++] = value;
    }
}

/// <summary>一步着法引起的完整增量变化（棋子移动与威胁关系）。</summary>
public struct Dirties
{
    // 棋子位置变化信息。
    public DirtyPiece DirtyPiece;
    // 威胁关系变化列表。
    public DirtyThreats DirtyThreats;
}
