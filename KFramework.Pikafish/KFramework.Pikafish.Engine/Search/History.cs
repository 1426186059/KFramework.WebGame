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
    public const int CorrectionHistoryLimit = 1024;
    public const int LowPlyHistorySize = 5;

    // 重力更新上限 D
    public const int ButterflyLimit = 7183;
    public const int CaptureLimit = 10692;
    public const int PieceToLimit = 30000;
    public const int PawnHistoryLimit = 8192;
    public const int TTMoveHistoryLimit = 8192;
    public const int CorrectionLimit = CorrectionHistoryLimit;

    // 单线程下的索引掩码（DynStats 分配 threadCount * SizeMultiplier）
    public const int PawnHistoryMask = PawnHistoryBaseSize - 1;   // 8191
    public const int CorrHistMask = CorrHistBaseSize - 1;         // 131071

    public const int PieceNb = 16;
    public const int SquareNb = 90;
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

    public void FillLowPly(short value) => Array.Fill(_lowPlyHistory, value);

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
    private static int MainIndex(Color c, int raw) => ((byte)c << 16) + raw;
    public short MainHistory(Color c, int raw) => _mainHistory[MainIndex(c, raw)];
    public void UpdateMain(Color c, int raw, int bonus)
    {
        int idx = MainIndex(c, raw);
        _mainHistory[idx] = GravityUpdate(_mainHistory[idx], bonus, ButterflyLimit);
    }

    // ---------------- LowPlyHistory ----------------
    public short LowPlyHistory(int ply, int raw) => _lowPlyHistory[ply * Uint16HistorySize + raw];
    public void UpdateLowPly(int ply, int raw, int bonus)
    {
        int idx = ply * Uint16HistorySize + raw;
        _lowPlyHistory[idx] = GravityUpdate(_lowPlyHistory[idx], bonus, ButterflyLimit);
    }

    // ---------------- CapturePieceToHistory ----------------
    public int CaptureIndex(Position pos, Move m, Bitboard threats)
    {
        Square to = m.ToSquare();
        Piece pc = pos.MovedPiece(m);
        PieceType captured = pos.PieceOn(to).TypeOf();
        int threat = threats.Test(to) ? 1 : 0;
        return ((((int)pc * SquareNb + (byte)to) * 2 + threat) * PieceTypeNb) + (int)captured;
    }

    public short CaptureAt(int index) => _captureHistory[index];

    public void UpdateCaptureAt(int index, int bonus) =>
        _captureHistory[index] = GravityUpdate(_captureHistory[index], bonus, CaptureLimit);

    public short CaptureValue(Position pos, Move m, Bitboard threats) => CaptureAt(CaptureIndex(pos, m, threats));

    public void UpdateCapture(Position pos, Move m, Bitboard threats, int bonus) =>
        UpdateCaptureAt(CaptureIndex(pos, m, threats), bonus);

    // ---------------- ContinuationHistory ----------------
    /// <summary>C++ continuationHistory[inCheck][capture][pc][to] 的块编号。</summary>
    public static int ContinuationBlock(bool inCheck, bool capture, Piece pc, Square to) =>
        (((inCheck ? 1 : 0) * 2 + (capture ? 1 : 0)) * PieceNb + (byte)pc) * SquareNb + (byte)to;

    public static int ContinuationCorrectionBlock(Piece pc, Square to) =>
        (int)pc * SquareNb + (byte)to;

    private static int ContinuationIndex(int block, Piece pc, Square to) =>
        block * PieceSquareSize + (int)pc * SquareNb + (byte)to;

    public short ContinuationAt(int block, Piece pc, Square to) =>
        _continuationHistory[ContinuationIndex(block, pc, to)];

    public void UpdateContinuation(int block, Piece pc, Square to, int bonus)
    {
        int idx = ContinuationIndex(block, pc, to);
        _continuationHistory[idx] = GravityUpdate(_continuationHistory[idx], bonus, PieceToLimit);
    }

    // ---------------- ContinuationCorrectionHistory ----------------
    public short ContinuationCorrectionAt(int block, Piece pc, Square to) =>
        _continuationCorrectionHistory[block * PieceSquareSize + (int)pc * SquareNb + (byte)to];

    public void UpdateContinuationCorrection(int block, Piece pc, Square to, int bonus)
    {
        int idx = block * PieceSquareSize + (int)pc * SquareNb + (byte)to;
        _continuationCorrectionHistory[idx] =
            GravityUpdate(_continuationCorrectionHistory[idx], bonus, CorrectionLimit);
    }

    // ---------------- PawnHistory ----------------
    public static int PawnHistoryBase(ulong pawnKey) =>
        (int)((pawnKey >> 1) & PawnHistoryMask) * PieceSquareSize;

    private static int PawnIndex(int baseIndex, Piece pc, Square to) =>
        baseIndex + (int)pc * SquareNb + (byte)to;

    public short PawnAt(int baseIndex, Piece pc, Square to) => _pawnHistory[PawnIndex(baseIndex, pc, to)];

    public void UpdatePawn(int baseIndex, Piece pc, Square to, int bonus)
    {
        int idx = PawnIndex(baseIndex, pc, to);
        _pawnHistory[idx] = GravityUpdate(_pawnHistory[idx], bonus, PawnHistoryLimit);
    }

    public short PawnValue(Position pos, Piece pc, Square to) =>
        PawnAt(PawnHistoryBase(pos.PawnKey()), pc, to);

    public void UpdatePawn(Position pos, Piece pc, Square to, int bonus) =>
        UpdatePawn(PawnHistoryBase(pos.PawnKey()), pc, to, bonus);

    // ---------------- UnifiedCorrectionHistory ----------------
    private static int CorrectionIndex(ulong key, int slot) =>
        (int)(key & CorrHistMask) * CorrBundleSize + slot;

    public short PawnCorrection(Position pos, bool rookExists) =>
        _correctionHistory[CorrectionIndex(pos.PawnKey(), rookExists ? 1 : 0)];

    public void UpdatePawnCorrection(Position pos, bool rookExists, int bonus)
    {
        int idx = CorrectionIndex(pos.PawnKey(), rookExists ? 1 : 0);
        _correctionHistory[idx] = GravityUpdate(_correctionHistory[idx], bonus, CorrectionLimit);
    }

    public short MinorCorrection(Position pos) =>
        _correctionHistory[CorrectionIndex(pos.MinorPieceKey(), 2)];

    public void UpdateMinorCorrection(Position pos, int bonus)
    {
        int idx = CorrectionIndex(pos.MinorPieceKey(), 2);
        _correctionHistory[idx] = GravityUpdate(_correctionHistory[idx], bonus, CorrectionLimit);
    }

    public short NonPawnCorrection(Position pos, Color c) =>
        _correctionHistory[CorrectionIndex(pos.NonPawnKey(c), c == Color.White ? 3 : 4)];

    public void UpdateNonPawnCorrection(Position pos, Color c, int bonus)
    {
        int idx = CorrectionIndex(pos.NonPawnKey(c), c == Color.White ? 3 : 4);
        _correctionHistory[idx] = GravityUpdate(_correctionHistory[idx], bonus, CorrectionLimit);
    }
}
