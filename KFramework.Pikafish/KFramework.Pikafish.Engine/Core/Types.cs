// 移植自 Pikafish/src/types.h、misc.h（ValueList / DirtyThreat 等）
// 使用与 C++ 完全一致的编码：Square=0..89，Piece=(color<<3)|type，Move=(from<<7)|to。
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace KFramework.Pikafish.Engine.Core;

public enum Color : byte
{
    White = 0,
    Black = 1,
    ColorNb = 2,
}

public enum Bound : byte
{
    None = 0,
    Upper = 1,
    Lower = 2,
    Exact = Upper | Lower,
}

/// <summary>搜索分值类型别名，与 C++ Value = int 保持一致。</summary>
public enum Value : int
{
    Zero = 0,
    Draw = 0,
    None = 32002,
    Infinite = 32001,
    Mate = 32000,
}

public static class Values
{
    public const int Zero = 0;
    public const int Draw = 0;
    public const int None = 32002;
    public const int Infinite = 32001;
    public const int Mate = 32000;
    public const int MateInMaxPly = Mate - MaxPly;
    public const int MatedInMaxPly = -MateInMaxPly;

    public const int MaxMoves = 128;
    public const int MaxPly = 246;
    public const int MaxHist = 512; // 必须是 2 的幂

    public const int RookValue = 1305;
    public const int AdvisorValue = 219;
    public const int CannonValue = 773;
    public const int PawnValue = 144;
    public const int KnightValue = 720;
    public const int BishopValue = 187;

    public const int DepthQs = 0;
    public const int DepthUnsearched = -2;
    public const int DepthNone = -3;

    public static readonly int[] PieceValue =
    {
        Zero, RookValue, AdvisorValue, CannonValue, PawnValue, KnightValue, BishopValue, Zero,
        Zero, RookValue, AdvisorValue, CannonValue, PawnValue, KnightValue, BishopValue, Zero,
    };

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsValid(int value) => value != None;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsWin(int value) => value >= MateInMaxPly;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsLoss(int value) => value <= MatedInMaxPly;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsDecisive(int value) => IsWin(value) || IsLoss(value);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int MateIn(int ply) => Mate - ply;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int MatedIn(int ply) => -Mate + ply;
}

public enum PieceType : byte
{
    NoPieceType = 0,
    Rook = 1,
    Advisor = 2,
    Cannon = 3,
    Pawn = 4,
    Knight = 5,
    Bishop = 6,
    King = 7,
    KnightTo = 8,
    PawnTo = 9,
    AllPieces = 0,
    PieceTypeNb = 8,
}

public enum Piece : byte
{
    NoPiece = 0,
    W_Rook = 1,
    W_Advisor = 2,
    W_Cannon = 3,
    W_Pawn = 4,
    W_Knight = 5,
    W_Bishop = 6,
    W_King = 7,
    B_Rook = 9,
    B_Advisor = 10,
    B_Cannon = 11,
    B_Pawn = 12,
    B_Knight = 13,
    B_Bishop = 14,
    B_King = 15,
    PieceNb = 16,
}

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
    SQ_NONE = 90,
    SquareNb = 90,
}

public enum Direction : sbyte
{
    North = 9,
    East = 1,
    South = -North,
    West = -East,
    NorthEast = North + East,
    SouthEast = South + East,
    SouthWest = South + West,
    NorthWest = North + West,
}

public enum File : byte
{
    FileA, FileB, FileC, FileD, FileE, FileF, FileG, FileH, FileI, FileNb,
}

public enum Rank : byte
{
    Rank0, Rank1, Rank2, Rank3, Rank4, Rank5, Rank6, Rank7, Rank8, Rank9, RankNb,
}

public static class SquareOps
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Color Flip(this Color c) => (Color)((byte)c ^ 1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Piece Flip(this Piece pc) => (Piece)((byte)pc ^ 8);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square MakeSquare(File f, Rank r) => (Square)((byte)r * (byte)File.FileNb + (byte)f);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Piece MakePiece(Color c, PieceType pt) => (Piece)(((byte)c << 3) + (byte)pt);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static PieceType TypeOf(this Piece pc) => (PieceType)((byte)pc & 7);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Color ColorOf(this Piece pc) => (Color)((byte)pc >> 3);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsOk(this Square s) => s <= Square.SQ_I9;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static File FileOf(this Square s) => (File)((byte)s % (byte)File.FileNb);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Rank RankOf(this Square s) => (Rank)((byte)s / (byte)File.FileNb);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square FlipRank(this Square s) => MakeSquare(s.FileOf(), (Rank)((byte)Rank.Rank9 - (byte)s.RankOf()));

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square FlipFile(this Square s) => MakeSquare((File)((byte)File.FileI - (byte)s.FileOf()), s.RankOf());

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ulong MakeKey(ulong seed) => unchecked(seed * 6364136223846793005UL + 1442695040888963407UL);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square Add(this Square s, Direction d) => (Square)((byte)s + (sbyte)d);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Square Sub(this Square s, Direction d) => (Square)((byte)s - (sbyte)d);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Direction Neg(this Direction d) => (Direction)(-(sbyte)d);

    public static string ToUci(this Square s) => $"{(char)('a' + (byte)s.FileOf())}{(byte)s.RankOf()}";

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
    private readonly ushort _data;

    public Move(ushort raw) => _data = raw;

    public Move(Square from, Square to) => _data = (ushort)(((byte)from << 7) + (byte)to);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Move Make(Square from, Square to) => new(from, to);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Square FromSquare() => (Square)((_data >> 7) & 0x7F);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Square ToSquare() => (Square)(_data & 0x7F);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsOk() => _data != 0 && _data != 129;

    public static Move None => new(0);
    public static Move Null => new(129);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ushort Raw() => _data;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool Equals(Move other) => _data == other._data;

    public override bool Equals(object? obj) => obj is Move m && _data == m._data;
    public override int GetHashCode() => unchecked((int)SquareOps.MakeKey(_data));

    public static bool operator ==(Move left, Move right) => left._data == right._data;
    public static bool operator !=(Move left, Move right) => left._data != right._data;

    public override string ToString() => IsOk()
        ? FromSquare().ToUci() + ToSquare().ToUci()
        : (_data == 129 ? "0000" : "none");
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
    public bool IsZero => (Lo | Hi) == 0;
    /// <summary>是否非空（至少有一个格子对应比特为 1）。</summary>
    public bool NonZero => (Lo | Hi) != 0;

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
    public int PopCount() => BitOperations.PopCount(Lo) + BitOperations.PopCount(Hi);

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
    public static bool operator &(Bitboard b, Square s) => b.Test(s);
    /// <summary>把指定格并入位棋盘。</summary>
    public static Bitboard operator |(Bitboard b, Square s) => b | FromSquare(s);
    /// <summary>用指定格翻转位棋盘中的对应位。</summary>
    public static Bitboard operator ^(Bitboard b, Square s) => b ^ FromSquare(s);
    /// <summary>把指定格并入位棋盘（左操作数形式）。</summary>
    public static Bitboard operator |(Square s, Bitboard b) => b | FromSquare(s);
    /// <summary>按位与。</summary>
    public static Bitboard operator &(Bitboard a, Bitboard b) => new(a.Lo & b.Lo, a.Hi & b.Hi);
    /// <summary>按位或。</summary>
    public static Bitboard operator |(Bitboard a, Bitboard b) => new(a.Lo | b.Lo, a.Hi | b.Hi);
    /// <summary>按位异或。</summary>
    public static Bitboard operator ^(Bitboard a, Bitboard b) => new(a.Lo ^ b.Lo, a.Hi ^ b.Hi);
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
    public static Bitboard operator ~(Bitboard a) => new(~a.Lo, ~a.Hi);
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
    public static bool operator !(Bitboard a) => a.IsZero;
    /// <summary>允许把 Square 隐式当作只含该格的位棋盘使用。</summary>
    public static implicit operator Bitboard(Square s) => FromSquare(s);
    /// <summary>相等比较：低/高 64 位都相同。</summary>
    public static bool operator ==(Bitboard a, Bitboard b) => a.Lo == b.Lo && a.Hi == b.Hi;
    /// <summary>不等比较：任一半不同即不等。</summary>
    public static bool operator !=(Bitboard a, Bitboard b) => !(a == b);
    /// <summary>结构体相等实现。</summary>
    public bool Equals(Bitboard other) => this == other;
    /// <summary>装箱相等实现。</summary>
    public override bool Equals(object? obj) => obj is Bitboard b && this == b;
    /// <summary>哈希值由低/高两半组合。</summary>
    public override int GetHashCode() => HashCode.Combine(Lo, Hi);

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
    public Piece Pc;
    public Square From;
    public Square To;
    public Square RemoveSq;
    public Piece RemovePc;
}

/// <summary>着法造成的威胁关系变化，打包成 32 位。</summary>
public readonly struct DirtyThreat
{
    public const int PcSqOffset = 0;
    public const int ThreatenedSqOffset = 8;
    public const int ThreatenedPcOffset = 16;
    public const int PcOffset = 20;
    public const int AddOffset = 31;

    private readonly uint _data;

    public DirtyThreat(Piece pc, Piece threatenedPc, Square pcSq, Square threatenedSq, bool add)
    {
        _data = ((add ? 1u : 0u) << AddOffset)
              | ((uint)(byte)pc << PcOffset)
              | ((uint)(byte)threatenedPc << ThreatenedPcOffset)
              | ((uint)(byte)threatenedSq << ThreatenedSqOffset)
              | ((uint)(byte)pcSq << PcSqOffset);
    }

    public Piece Pc => (Piece)((_data >> PcOffset) & 0xF);
    public Piece ThreatenedPc => (Piece)((_data >> ThreatenedPcOffset) & 0xF);
    public Square ThreatenedSq => (Square)((_data >> ThreatenedSqOffset) & 0xFF);
    public Square PcSq => (Square)((_data >> PcSqOffset) & 0xFF);
    public bool Add => (_data >> AddOffset) != 0;
    public uint Raw => _data;
}

//[InlineArray(96)] 的核心用处是：
//在栈上（或嵌入其他类型内部）获得一块固定大小、连续布局的内存，从而完全避免堆分配和 GC 压力。
[InlineArray(96)]
public struct DirtyThreatArray
{
    private DirtyThreat _element0;
}

[InlineArray(32)]
public struct IndexArray32
{
    private ushort _element0;
}

[InlineArray(64)]
public struct IndexArray64
{
    private ushort _element0;
}

/// <summary>对应 C++ ValueList&lt;T, MaxSize&gt; 的固定容量、零分配列表。</summary>
public struct IndexList
{
    private IndexArray64 _values;
    private int _count;

    public int Count => _count;
    public Span<ushort> Values => MemoryMarshal.CreateSpan(ref Unsafe.As<IndexArray64, ushort>(ref _values), 64);
    public ushort this[int i] => Values[i];

    public void Clear() => _count = 0;

    public void Push(ushort value)
    {
        Values[_count++] = value;
    }

    public void PushIfLt(ushort value, ushort max)
    {
        Values[_count] = value;
        if (value < max) _count++;
    }
}

public struct DirtyThreats
{
    private DirtyThreatArray _values;
    private int _count;

    public int Count => _count;
    public Span<DirtyThreat> List => MemoryMarshal.CreateSpan(ref Unsafe.As<DirtyThreatArray, DirtyThreat>(ref _values), 96);

    public void Clear() => _count = 0;

    public void Push(DirtyThreat value)
    {
        List[_count++] = value;
    }
}

public struct Dirties
{
    public DirtyPiece DirtyPiece;
    public DirtyThreats DirtyThreats;
}
