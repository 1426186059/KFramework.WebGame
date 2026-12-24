// 移植自 Pikafish/src/movepick.h、movepick.cpp（分阶段着法排序与部分插入排序）
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>与 C++ MovePicker 完全一致的分阶段着法选择器（值类型，栈上分配）。</summary>
public unsafe struct MovePicker
{
    /// <summary>着法选择阶段。</summary>
    private enum Stage : sbyte
    {
        // 置换表着法阶段
        TT,
        // 初始化首个阶段
        INIT_FIRST_STAGE,
        // 好的吃子着法
        GOOD_CAPTURE,
        // 好的安静着法
        GOOD_QUIET,
        // 剩余（差）着法
        BAD_MOVES,
        // 静态搜索阶段
        QSEARCH,
        // 应将阶段
        EVASION,
        // 概率剪枝阶段
        PROBCUT,
    }

    // 当前搜索局面
    private readonly Position _pos;
    // 历史启发容器
    private readonly History _history;
    // 置换表给出的优先着法
    private readonly Move _ttMove;
    // 当前搜索深度
    private readonly int _depth;
    // 当前搜索层数（ply）
    private readonly int _ply;
    // ProbCut 的 SEE 阈值
    private readonly int _threshold;
    // continuationHistory 指针索引：ch0=(ss-1)、ch1=(ss-2)、ch2=(ss-3)、ch3=(ss-4)、ch5=(ss-6)
    private readonly int _ch0, _ch1, _ch2, _ch3, _ch5;
    // 当前选择阶段
    private Stage _stage;
    // 初始化后的首个阶段
    private Stage _firstStage;
    // 是否跳过安静着法
    private bool _skipQuiets;
    // 当前读取位置
    // 当前阶段着法结束位置
    // 差吃子着法区的结束位置
    // 差着法区的结束位置
    private int _cur, _endCur, _endBadCaptures, _endBadMoves;
    // 候选着法编码缓存
    private fixed ushort _moveRaw[Values.MaxMoves];
    // 候选着法排序分值缓存
    private fixed int _value[Values.MaxMoves];

    /// <summary>主搜索与静态搜索构造函数，对应 movepick.cpp 第一个构造函数。</summary>
    public MovePicker(Position pos, History history, Move ttMove, int depth, int ply,
                      int ch0, int ch1, int ch2, int ch3, int ch5)
    {
        _pos = pos;
        _history = history;
        _ttMove = ttMove;
        _depth = depth;
        _ply = ply;
        _threshold = 0;
        _ch0 = ch0;
        _ch1 = ch1;
        _ch2 = ch2;
        _ch3 = ch3;
        _ch5 = ch5;
        _skipQuiets = false;
        _cur = _endCur = _endBadCaptures = _endBadMoves = 0;
        _firstStage = pos.Checkers().NonZero ? Stage.EVASION
                    : depth > 0 ? Stage.GOOD_CAPTURE : Stage.QSEARCH;
        // C++: ttm && pos.legal(ttm)
        _stage = ttMove.Raw() != 0 && pos.Legal(ttMove) ? Stage.TT : Stage.INIT_FIRST_STAGE;
    }

    /// <summary>ProbCut 构造函数：按 SEE 阈值筛选吃子。</summary>
    public MovePicker(Position pos, History history, Move ttMove, int threshold)
    {
        _pos = pos;
        _history = history;
        _ttMove = ttMove;
        _depth = 0;
        _ply = 0;
        _threshold = threshold;
        _ch0 = _ch1 = _ch2 = _ch3 = _ch5 = 0;
        _skipQuiets = false;
        _cur = _endCur = _endBadCaptures = _endBadMoves = 0;
        _firstStage = Stage.PROBCUT;
        _stage = ttMove.Raw() != 0 && pos.Capture(ttMove) && pos.Legal(ttMove)
            ? Stage.TT : Stage.INIT_FIRST_STAGE;
    }

    /// <summary>对应 C++ MovePicker::skip_quiet_moves()。</summary>
    public void SkipQuietMoves()
    {
        _skipQuiets = true;
        if (_stage == Stage.BAD_MOVES || _stage == Stage.GOOD_QUIET)
            _endCur = _endBadMoves = _endBadCaptures;
    }

    /// <summary>对应 C++ MovePicker::next_move()。</summary>
    public Move NextMove()
    {
        while (true)
        {
            switch (_stage)
            {
                case Stage.TT:
                    _stage = Stage.INIT_FIRST_STAGE;
                    return _ttMove;

                case Stage.INIT_FIRST_STAGE:
                    _cur = _endBadMoves = 0;
                    _endCur = _firstStage == Stage.EVASION
                        ? GenerateAndScore(GenType.Evasions)
                        : GenerateAndScore(GenType.Captures);
                    PartialInsertionSort(_cur, _endCur, int.MinValue);
                    _stage = _firstStage;
                    continue;

                case Stage.GOOD_CAPTURE:
                {
                    Move move = SelectGoodCapture();
                    if (move.Raw() != 0) return move;

                    _endBadCaptures = _endBadMoves;

                    if (!_skipQuiets)
                    {
                        _cur = _endBadMoves;
                        _endCur = GenerateAndScore(GenType.Quiets);
                        PartialInsertionSort(_cur, _endCur, -3330 * _depth);
                        _stage = Stage.GOOD_QUIET;

                        move = SelectGoodQuiet();
                        if (move.Raw() != 0) return move;
                    }

                    _cur = 0;
                    _endCur = _endBadMoves;
                    _stage = Stage.BAD_MOVES;
                    return SelectAll();
                }

                case Stage.GOOD_QUIET:
                {
                    Move move = SelectGoodQuiet();
                    if (move.Raw() != 0) return move;
                    _cur = 0;
                    _endCur = _endBadMoves;
                    _stage = Stage.BAD_MOVES;
                    return SelectAll();
                }

                case Stage.BAD_MOVES:
                case Stage.QSEARCH:
                case Stage.EVASION:
                    return SelectAll();

                case Stage.PROBCUT:
                    return SelectProbCut();

                default:
                    return Move.None;
            }
        }
    }

    // 选出满足 SEE 阈值的吃子着法，否则归入差着法区
    private Move SelectGoodCapture()
    {
        for (; _cur < _endCur; ++_cur)
        {
            Move m = new Move(_moveRaw[_cur]);
            if (m == _ttMove) continue;
            int value = _value[_cur];
            if (_pos.SeeGe(m, -value / 18))
            {
                ++_cur;
                return m;
            }
            _moveRaw[_endBadMoves] = _moveRaw[_cur];
            _value[_endBadMoves] = value;
            ++_endBadMoves;
        }
        return Move.None;
    }

    // 选出排序分值高于阈值的安静着法，否则归入差着法区
    private Move SelectGoodQuiet()
    {
        for (; _cur < _endCur; ++_cur)
        {
            Move m = new Move(_moveRaw[_cur]);
            if (m == _ttMove) continue;
            int value = _value[_cur];
            // goodQuietThreshold = -14000
            if (value > -14000)
            {
                ++_cur;
                return m;
            }
            _moveRaw[_endBadMoves] = _moveRaw[_cur];
            _value[_endBadMoves] = value;
            ++_endBadMoves;
        }
        return Move.None;
    }

    // 按当前排序顺序返回下一个剩余着法
    private Move SelectAll()
    {
        for (; _cur < _endCur; ++_cur)
        {
            Move m = new Move(_moveRaw[_cur]);
            if (m == _ttMove) continue;
            ++_cur;
            return m;
        }
        return Move.None;
    }

    // 选出满足 ProbCut SEE 阈值的吃子着法
    private Move SelectProbCut()
    {
        for (; _cur < _endCur; ++_cur)
        {
            Move m = new Move(_moveRaw[_cur]);
            if (m == _ttMove) continue;
            if (_pos.SeeGe(m, _threshold))
            {
                ++_cur;
                return m;
            }
        }
        return Move.None;
    }

    /// <summary>与 C++ partial_insertion_sort 标量分支逐行等价（稳定、阈值内降序）。</summary>
    private void PartialInsertionSort(int begin, int end, int limit)
    {
        if (end - begin <= 1) return;

        if (end - begin == 2)
        {
            if (_value[begin + 1] >= limit && _value[begin] < _value[begin + 1])
            {
                (int a, int b) = (_value[begin], _value[begin + 1]);
                _value[begin] = b;
                _value[begin + 1] = a;
                (ushort ma, ushort mb) = (_moveRaw[begin], _moveRaw[begin + 1]);
                _moveRaw[begin] = mb;
                _moveRaw[begin + 1] = ma;
            }
            return;
        }

        int sortedEnd = begin;
        for (int p = begin; p < end; ++p)
        {
            if (_value[p] >= limit)
            {
                ushort tmpMove = _moveRaw[p];
                int tmpVal = _value[p];
                _moveRaw[p] = _moveRaw[sortedEnd];
                _value[p] = _value[sortedEnd];
                int q = sortedEnd++;
                while (q != begin && _value[q - 1] < tmpVal)
                {
                    _moveRaw[q] = _moveRaw[q - 1];
                    _value[q] = _value[q - 1];
                    --q;
                }
                _moveRaw[q] = tmpMove;
                _value[q] = tmpVal;
            }
        }
    }

    /// <summary>与 C++ MovePicker::generate_and_score&lt;Type&gt; 逐行等价。</summary>
    private int GenerateAndScore(GenType type)
    {
        Color us = _pos.SideToMove;

        Span<Bitboard> threatByLesser = stackalloc Bitboard[(int)PieceType.King + 1];
        if (type == GenType.Quiets)
        {
            threatByLesser[(int)PieceType.Pawn] = default;
            Bitboard pawnThreats = _pos.ThreatsBy(PieceType.Pawn);
            threatByLesser[(int)PieceType.Advisor] = threatByLesser[(int)PieceType.Bishop] = pawnThreats;
            Bitboard knightCannon =
                _pos.ThreatsBy(PieceType.Advisor) | _pos.ThreatsBy(PieceType.Bishop) | pawnThreats;
            threatByLesser[(int)PieceType.Knight] = threatByLesser[(int)PieceType.Cannon] = knightCannon;
            threatByLesser[(int)PieceType.Rook] =
                _pos.ThreatsBy(PieceType.Knight)
                | _pos.XAttacksBy(PieceType.Cannon, us.Flip(), _pos.Pieces())
                | knightCannon;
            threatByLesser[(int)PieceType.King] = default;
        }

        Span<Move> list = stackalloc Move[Values.MaxMoves];
        int count = Movegen.Generate(_pos, type, list);

        Bitboard threats = type == GenType.Captures && count > 0
            ? _pos.ThreatsBy(PieceType.AllPieces) : default;

        int pawnBase = type == GenType.Quiets ? History.PawnHistoryBase(_pos.PawnKey()) : 0;

        int write = _cur;
        for (int i = 0; i < count; ++i)
        {
            Move move = list[i];
            Square from = move.FromSquare();
            Square to = move.ToSquare();
            Piece pc = _pos.MovedPiece(move);
            PieceType pt = pc.TypeOf();
            int value;

            if (type == GenType.Captures)
            {
                Piece capturedPiece = _pos.PieceOn(to);
                value = _history.CaptureValue(_pos, move, threats)
                      + 7 * Values.PieceValue[(byte)capturedPiece];
            }
            else if (type == GenType.Quiets)
            {
                int raw = move.Raw();
                value = 2 * _history.MainHistory(us, raw);
                value += 2 * _history.PawnAt(pawnBase, pc, to);
                value += _history.ContinuationAt(_ch0, pc, to);
                value += _history.ContinuationAt(_ch1, pc, to);
                value += _history.ContinuationAt(_ch2, pc, to);
                value += _history.ContinuationAt(_ch3, pc, to);
                value += _history.ContinuationAt(_ch5, pc, to);

                // 走到被更小子力攻击的格惩罚，逃离则奖励
                int delta = (threatByLesser[(int)pt].Test(from) ? 1 : 0)
                          - (threatByLesser[(int)pt].Test(to) ? 1 : 0);
                value += 20 * Values.PieceValue[(int)pt] * delta;

                if (_ply < History.LowPlyHistorySize)
                    value += 8 * _history.LowPlyHistory(_ply, raw) / (1 + _ply);

                // 检查奖励
                Bitboard checkSquares = pt == PieceType.Cannon
                    ? _pos.CheckSquares(pt) & ~Attacks.LineBb(from, _pos.KingSquare(us.Flip()))
                    : _pos.CheckSquares(pt);
                if (checkSquares.Test(to) && _pos.SeeGe(move, -75))
                    value += 16384;
            }
            else // EVASIONS
            {
                if (_pos.Capture(move))
                    value = Values.PieceValue[(byte)_pos.PieceOn(to)] + (1 << 28);
                else
                    value = _history.MainHistory(us, move.Raw())
                          + _history.ContinuationAt(_ch0, pc, to);
            }

            _moveRaw[write] = move.Raw();
            _value[write] = value;
            ++write;
        }
        return write;
    }
}
