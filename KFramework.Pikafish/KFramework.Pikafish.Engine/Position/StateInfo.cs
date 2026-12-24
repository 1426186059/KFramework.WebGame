using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Board;

/// <summary>局面历史状态，保存可继承与重算的哈希键、位棋盘和规则计数。</summary>
public sealed class StateInfo
{
    // 走子时继承的字段
    // 兵种哈希键。
    public ulong PawnKey;
    // 轻子哈希键。
    public ulong MinorPieceKey;
    // 双方非兵子力哈希键。
    public ulong[] NonPawnKey = new ulong[2];
    // 双方大子子力价值之和。
    public int[] MajorMaterial = new int[2];
    // 双方连续将军次数。
    public short[] Check10 = new short[2];
    // 60 步规则计数。
    public int Rule60;
    // 重复局面检测窗口长度。
    public ushort RepWindow;

    // 重新计算的字段
    // 完整局面 Zobrist 键。
    public ulong Key;
    // 当前正在将军一方的棋子位棋盘。
    public Bitboard CheckersBB;
    // 各颜色王的受牵制阻挡棋子位棋盘。
    public Bitboard[] BlockersForKing = new Bitboard[2];
    // 各颜色牵制对方王的棋子位棋盘。
    public Bitboard[] Pinners = new Bitboard[2];
    // 各兵种可将军对方王的格子位棋盘。
    public Bitboard[] CheckSquares = new Bitboard[(int)PieceType.PieceTypeNb];
    // 各兵种受威胁的格子位棋盘。
    public Bitboard[] Threats = new Bitboard[(int)PieceType.PieceTypeNb];
    // 上一步被吃掉的棋子。
    public Piece CapturedPiece;
    // 到达该状态所走的着法。
    public Move Move;
    // 压缩存储的棋盘布局，用于快速比较局面重复。
    public byte[] PiecePlacement = new byte[(int)Square.SquareNb / 2];

    /// <summary>从上一状态继承哈希键、子力价值和规则计数。</summary>
    public void CopyInheritedFrom(StateInfo other)
    {
        PawnKey = other.PawnKey;
        MinorPieceKey = other.MinorPieceKey;
        NonPawnKey[0] = other.NonPawnKey[0];
        NonPawnKey[1] = other.NonPawnKey[1];
        MajorMaterial[0] = other.MajorMaterial[0];
        MajorMaterial[1] = other.MajorMaterial[1];
        Check10[0] = other.Check10[0];
        Check10[1] = other.Check10[1];
        Rule60 = other.Rule60;
        RepWindow = other.RepWindow;
    }
}