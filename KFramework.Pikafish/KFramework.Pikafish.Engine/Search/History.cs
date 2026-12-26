// 移植自 Pikafish/src/history.h（StatsEntry 重力更新、Main/LowPly/Capture/PieceTo 续延/Pawn/Correction 历史）
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>
/// 与 C++ SharedHistories / Worker 历史表布局逐项一致的统计容器（单线程）。
/// 所有表项均为 i16，更新使用 <see cref="GravityUpdate"/> 与 C++ StatsEntry::operator&lt;&lt; 等价。
/// </summary>
public sealed class History
{
    // 与 history.h 常量保持一致
    public const int PawnHistoryBaseSize = 8192;      // 2^13
    public const int Uint16HistorySize = 65536;       // u16 max + 1
    public const int CorrHistBaseSize = 2 * Uint16HistorySize; // 131072
    // 修正历史重力更新上限
    public const int CorrectionHistoryLimit = 1024;
    // 低层历史表覆盖的层数
    public const int LowPlyHistorySize = 5;

    // 重力更新上限 D
    public const int ButterflyLimit = 7183;
    // 吃子历史重力更新上限
    public const int CaptureLimit = 10692;
    // 续延历史重力更新上限
    public const int PieceToLimit = 30000;
    // 兵历史重力更新上限
    public const int PawnHistoryLimit = 8192;
    // 置换表着法历史重力更新上限
    public const int TTMoveHistoryLimit = 8192;
    // 修正历史重力更新上限（同 CorrectionHistoryLimit）
    public const int CorrectionLimit = CorrectionHistoryLimit;

    // 单线程下的索引掩码（DynStats 分配 threadCount * SizeMultiplier）
    public const int PawnHistoryMask = PawnHistoryBaseSize - 1;   // 8191
    public const int CorrHistMask = CorrHistBaseSize - 1;         // 131071

    // 棋子编码总数
    public const int PieceNb = 16;
    // 棋盘格数
    public const int SquareNb = 90;
    // 棋子类型总数
    public const int PieceTypeNb = 8;
    public const int PieceSquareSize = PieceNb * SquareNb;        // 1440
    public const int CorrBundleSize = 5;                          // pawn[2] + minor + nonPawnWhite + nonPawnBlack

    private const int ContinuationBlockCount = 2 * 2 * PieceNb * SquareNb; // [inCheck][capture][pc][to] = 5760
    private const int ContinuationCorrectionBlockCount = PieceNb * SquareNb; // [pc][to] = 1440

    // ButterflyHistory[COLOR_NB][65536]
    private readonly short[] _mainHistory = new short[2 * Uint16HistorySize];
    // LowPlyHistory[5][65536]
    private readonly short[] _lowPlyHistory = new short[LowPlyHistorySize * Uint16HistorySize];
    // CapturePieceToHistory[16][90][2][8]
    private readonly short[] _captureHistory = new short[PieceNb * SquareNb * 2 * PieceTypeNb];
    // ContinuationHistory[2][2] 每个为 [16][90] x [16][90]
    private readonly short[] _continuationHistory = new short[ContinuationBlockCount * PieceSquareSize];
    // PawnHistory[8192] 每个为 [16][90]
    private readonly short[] _pawnHistory = new short[PawnHistoryBaseSize * PieceSquareSize];
    // UnifiedCorrectionHistory[131072] 每个 CorrectionBundle(5 个 i16)
    private readonly short[] _correctionHistory = new short[CorrHistBaseSize * CorrBundleSize];
    // ContinuationCorrectionHistory[16][90] 每个 [16][90]
    private readonly short[] _continuationCorrectionHistory =
        new short[ContinuationCorrectionBlockCount * PieceSquareSize];

    /// <summary>与 C++ Worker::clear() 相同的初始填充。</summary>
    public void Clear()
    {
        Array.Fill(_mainHistory, (short)-5);
        Array.Fill(_captureHistory, (short)-604);
        Array.Fill(_correctionHistory, (short)-6);
        Array.Fill(_pawnHistory, (short)-1262);
        Array.Fill(_continuationHistory, (short)-440);
        Array.Fill(_continuationCorrectionHistory, (short)7);
    }

    /// <summary>将低层历史表整体填充为指定值。</summary>
    public void FillLowPly(short value)
    {
        Array.Fill(_lowPlyHistory, value);
    }

    /// <summary>IterativeDeepening 开始时 mainHistory[c][i] = mainHistory[c][i] * 747 / 1024。</summary>
    public void DecayMainHistory()
    {
        for (int i = 0; i < _mainHistory.Length; ++i)
            _mainHistory[i] = (short)(_mainHistory[i] * 747 / 1024);
    }

    /// <summary>与 C++ StatsEntry::operator&lt;&lt; 完全一致的重力限制更新。</summary>
    public static short GravityUpdate(short current, int bonus, int limit)
    {
        int b = Math.Clamp(bonus, -limit, limit);
        return (short)(current + b - current * Math.Abs(b) / limit);
    }

    // ---------------- ButterflyHistory ----------------
    // 计算主历史表按颜色与着法编码的索引
    private static int MainIndex(Color c, int raw)
    {
        return ((byte)c << 16) + raw;
    }
    /// <summary>读取指定颜色与着法编码的主历史分值。</summary>
    public short MainHistory(Color c, int raw)
    {
        return _mainHistory[MainIndex(c, raw)];
    }
    /// <summary>按重力更新主历史分值。</summary>
    public void UpdateMain(Color c, int raw, int bonus)
    {
        int idx = MainIndex(c, raw);
        _mainHistory[idx] = GravityUpdate(_mainHistory[idx], bonus, ButterflyLimit);
    }

    // ---------------- LowPlyHistory ----------------
    /// <summary>读取指定层数与着法编码的低层历史分值。</summary>
    public short LowPlyHistory(int ply, int raw)
    {
        return _lowPlyHistory[ply * Uint16HistorySize + raw];
    }
    /// <summary>按重力更新低层历史分值。</summary>
    public void UpdateLowPly(int ply, int raw, int bonus)
    {
        int idx = ply * Uint16HistorySize + raw;
        _lowPlyHistory[idx] = GravityUpdate(_lowPlyHistory[idx], bonus, ButterflyLimit);
    }

    // ---------------- CapturePieceToHistory ----------------
    /// <summary>计算吃子历史表索引（动子、目标格、受威胁与被子类型）。</summary>
    public int CaptureIndex(Position pos, Move m, Bitboard threats)
    {
        Square to = m.ToSquare();
        Piece pc = pos.MovedPiece(m);
        PieceType captured = pos.PieceOn(to).TypeOf();
        int threat = threats.Test(to) ? 1 : 0;
        return ((((int)pc * SquareNb + (byte)to) * 2 + threat) * PieceTypeNb) + (int)captured;
    }

    /// <summary>读取指定索引的吃子历史分值。</summary>
    public short CaptureAt(int index)
    {
        return _captureHistory[index];
    }

    /// <summary>按重力更新指定索引的吃子历史分值。</summary>
    public void UpdateCaptureAt(int index, int bonus)
    {
        _captureHistory[index] = GravityUpdate(_captureHistory[index], bonus, CaptureLimit);
    }

    /// <summary>查询局面与着法对应的吃子历史分值。</summary>
    public short CaptureValue(Position pos, Move m, Bitboard threats)
    {
        return CaptureAt(CaptureIndex(pos, m, threats));
    }

    /// <summary>按重力更新局面与着法对应的吃子历史分值。</summary>
    public void UpdateCapture(Position pos, Move m, Bitboard threats, int bonus)
    {
        UpdateCaptureAt(CaptureIndex(pos, m, threats), bonus);
    }

    // ---------------- ContinuationHistory ----------------
    /// <summary>C++ continuationHistory[inCheck][capture][pc][to] 的块编号。</summary>
    public static int ContinuationBlock(bool inCheck, bool capture, Piece pc, Square to)
    {
        return (((inCheck ? 1 : 0) * 2 + (capture ? 1 : 0)) * PieceNb + (byte)pc) * SquareNb + (byte)to;
    }

    /// <summary>计算续延修正历史块编号。</summary>
    public static int ContinuationCorrectionBlock(Piece pc, Square to)
    {
        return (int)pc * SquareNb + (byte)to;
    }

    // 计算续延历史表索引
    private static int ContinuationIndex(int block, Piece pc, Square to)
    {
        return block * PieceSquareSize + (int)pc * SquareNb + (byte)to;
    }

    /// <summary>读取指定续延块、棋子与目标格的续延历史分值。</summary>
    public short ContinuationAt(int block, Piece pc, Square to)
    {
        return _continuationHistory[ContinuationIndex(block, pc, to)];
    }

    /// <summary>按重力更新续延历史分值。</summary>
    public void UpdateContinuation(int block, Piece pc, Square to, int bonus)
    {
        int idx = ContinuationIndex(block, pc, to);
        _continuationHistory[idx] = GravityUpdate(_continuationHistory[idx], bonus, PieceToLimit);
    }

    // ---------------- ContinuationCorrectionHistory ----------------
    /// <summary>读取指定续延块、棋子与目标格的续延修正历史分值。</summary>
    public short ContinuationCorrectionAt(int block, Piece pc, Square to)
    {
        return _continuationCorrectionHistory[block * PieceSquareSize + (int)pc * SquareNb + (byte)to];
    }

    /// <summary>按重力更新续延修正历史分值。</summary>
    public void UpdateContinuationCorrection(int block, Piece pc, Square to, int bonus)
    {
        int idx = block * PieceSquareSize + (int)pc * SquareNb + (byte)to;
        _continuationCorrectionHistory[idx] =
            GravityUpdate(_continuationCorrectionHistory[idx], bonus, CorrectionLimit);
    }

    // ---------------- PawnHistory ----------------
    /// <summary>由兵键计算兵历史表段起始索引。</summary>
    public static int PawnHistoryBase(ulong pawnKey)
    {
        return (int)((pawnKey >> 1) & PawnHistoryMask) * PieceSquareSize;
    }

    // 计算兵历史表索引
    private static int PawnIndex(int baseIndex, Piece pc, Square to)
    {
        return baseIndex + (int)pc * SquareNb + (byte)to;
    }

    /// <summary>读取指定兵历史段、棋子与目标格的分值。</summary>
    public short PawnAt(int baseIndex, Piece pc, Square to)
    {
        return _pawnHistory[PawnIndex(baseIndex, pc, to)];
    }

    /// <summary>按重力更新指定兵历史表项。</summary>
    public void UpdatePawn(int baseIndex, Piece pc, Square to, int bonus)
    {
        int idx = PawnIndex(baseIndex, pc, to);
        _pawnHistory[idx] = GravityUpdate(_pawnHistory[idx], bonus, PawnHistoryLimit);
    }

    /// <summary>查询局面、棋子与目标格对应的兵历史分值。</summary>
    public short PawnValue(Position pos, Piece pc, Square to)
    {
        return PawnAt(PawnHistoryBase(pos.PawnKey()), pc, to);
    }

    /// <summary>按重力更新当前局面兵键对应的兵历史分值。</summary>
    public void UpdatePawn(Position pos, Piece pc, Square to, int bonus)
    {
        UpdatePawn(PawnHistoryBase(pos.PawnKey()), pc, to, bonus);
    }

    // ---------------- UnifiedCorrectionHistory ----------------
    // 计算统一修正历史表索引
    private static int CorrectionIndex(ulong key, int slot)
    {
        return (int)(key & CorrHistMask) * CorrBundleSize + slot;
    }

    /// <summary>读取兵键对应的修正历史分值（区分车是否存在）。</summary>
    public short PawnCorrection(Position pos, bool rookExists)
    {
        return _correctionHistory[CorrectionIndex(pos.PawnKey(), rookExists ? 1 : 0)];
    }

    /// <summary>按重力更新兵键对应的修正历史分值。</summary>
    public void UpdatePawnCorrection(Position pos, bool rookExists, int bonus)
    {
        int idx = CorrectionIndex(pos.PawnKey(), rookExists ? 1 : 0);
        _correctionHistory[idx] = GravityUpdate(_correctionHistory[idx], bonus, CorrectionLimit);
    }

    /// <summary>读取马炮键对应的修正历史分值。</summary>
    public short MinorCorrection(Position pos)
    {
        return _correctionHistory[CorrectionIndex(pos.MinorPieceKey(), 2)];
    }

    /// <summary>按重力更新马炮键对应的修正历史分值。</summary>
    public void UpdateMinorCorrection(Position pos, int bonus)
    {
        int idx = CorrectionIndex(pos.MinorPieceKey(), 2);
        _correctionHistory[idx] = GravityUpdate(_correctionHistory[idx], bonus, CorrectionLimit);
    }

    /// <summary>读取指定方非兵键对应的修正历史分值。</summary>
    public short NonPawnCorrection(Position pos, Color c)
    {
        return _correctionHistory[CorrectionIndex(pos.NonPawnKey(c), c == Color.White ? 3 : 4)];
    }

    /// <summary>按重力更新指定方非兵键对应的修正历史分值。</summary>
    public void UpdateNonPawnCorrection(Position pos, Color c, int bonus)
    {
        int idx = CorrectionIndex(pos.NonPawnKey(c), c == Color.White ? 3 : 4);
        _correctionHistory[idx] = GravityUpdate(_correctionHistory[idx], bonus, CorrectionLimit);
    }
}
