// 移植自 Pikafish/src/search.cpp、search.h 与 evaluate.h
// 包含迭代加深、aspiration window、PVS、LMR、空着裁剪、ProbCut、单一着法扩展、
// 静态搜索、历史重力更新，以及结构化 InfoShort/InfoFull/InfoIteration/Bestmove 回调。
using KFramework.Pikafish.Engine.Board;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.NNUE;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>与 C++ SearchManager::UpdateContext 对应的结构化搜索事件回调。</summary>
public sealed class SearchCallbacks
{
    // 无合法着法时回调，上报简短搜索信息
    public Action<InfoShort>? OnUpdateNoMoves;
    // 搜索过程中回调完整 PV 信息
    public Action<InfoFull>? OnUpdateFull;
    // 达到节点输出阈值后回调当前迭代着法信息
    public Action<InfoIteration>? OnIter;
    // 搜索结束时回调最优着法与 ponder 着法
    public Action<BestmoveInfo>? OnBestmove;
    // 搜索开始前回调
    public Action? OnStart;
}

/// <summary>变长主变序列，对应 C++ PVMoves。</summary>
public sealed class PvMoves
{
    // 存储主变着法的固定容量数组
    private readonly Move[] _moves = new Move[Values.MaxPly + 1];
    // 当前主变长度
    public int Length;

    // 按索引获取主变中的着法
    public Move this[int i]
    {
        get
        {
            return _moves[i];
        }
    }
    // 主变是否为空
    public bool Empty
    {
        get
        {
            return Length == 0;
        }
    }
    // 清空主变长度
    public void Clear()
    {
        Length = 0;
    }
    // 在末尾追加一个着法
    public void Push(Move m)
    {
        _moves[Length++] = m;
    }

    // 用着法 m 拼接子节点主变生成新主变
    public void Update(Move m, PvMoves? child)
    {
        Length = child?.Length ?? 0;
        if (child != null)
            Array.Copy(child._moves, 0, _moves, 1, Length);
        _moves[0] = m;
        ++Length;
    }

    // 从着法列表复制主变
    public void AssignFrom(List<Move> source)
    {
        Length = Math.Min(source.Count, Values.MaxPly);
        for (int i = 0; i < Length; ++i) _moves[i] = source[i];
    }

    // 将主变复制到目标列表
    public void CopyToList(List<Move> target)
    {
        target.Clear();
        for (int i = 0; i < Length; ++i) target.Add(_moves[i]);
    }

    // 将主变格式化为空格分隔的字符串
    public string Format()
    {
        if (Length == 0) return "";
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < Length; ++i)
        {
            if (i != 0) sb.Append(' ');
            sb.Append(_moves[i].ToString());
        }
        return sb.ToString();
    }
}

/// <summary>按 ply 索引的搜索栈帧，对应 C++ Stack。</summary>
public sealed class SearchStack
{
    /// <summary>该层用于收集主变的 PvMoves 对象。</summary>
    public PvMoves? Pv;
    /// <summary>续着历史表块编号。</summary>
    public int ContHistBlock;
    /// <summary>续着校正历史表块编号。</summary>
    public int ContCorrBlock;
    /// <summary>吃子历史表扁平索引（仅吃子时写入）。</summary>
    public int CaptureIdx = -1;
    /// <summary>当前搜索层数（根节点为 0）。</summary>
    public int Ply;
    /// <summary>到达本层所走的着法。</summary>
    public Move CurrentMove;
    /// <summary>奇异扩展中排除验证的着法。</summary>
    public Move ExcludedMove;
    /// <summary>经校正后的静态评估值。</summary>
    public int StaticEval;
    /// <summary>着法排序统计分。</summary>
    public int StatScore;
    /// <summary>本层已搜索的着法数。</summary>
    public int MoveCount;
    /// <summary>本层局面是否被将军。</summary>
    public bool InCheck;
    /// <summary>该局面是否为 PV 节点。</summary>
    public bool TtPv;
    /// <summary>置换表是否命中该局面。</summary>
    public bool TtHit;
    /// <summary>是否沿上一迭代主变继续搜索。</summary>
    public bool FollowPV;
    /// <summary>子节点发生剪枝的计数。</summary>
    public int CutoffCnt;
    /// <summary>上一层施加的 LMR 降深。</summary>
    public int Reduction;
    /// <summary>空着裁剪高分失败的前置累计次数。</summary>
    public int PriorNMPFailHigh;
    /// <summary>记录用于判断评估提升的父层评估差。</summary>
    public int EvalRecord;
}

/// <summary>根节点着法信息，对应 C++ RootMove。</summary>
public sealed class RootMove
{
    // 根着法本身
    public readonly Move Move;
    // 该着法对应的当前主变
    public List<Move> Pv = new();
    // 上一迭代保存的主变
    public List<Move> PreviousPv = new();
    // 累计搜索该着法消耗的节点数
    public ulong Effort;
    // 当前迭代得分
    public int Score = -Values.Infinite;
    // 上一迭代得分
    public int PreviousScore = -Values.Infinite;
    // 历史加权平均得分
    public int AverageScore = -Values.Infinite;
    // 历史加权平均得分平方（用于估计波动）
    public int MeanSquaredScore = -Values.Infinite * Values.Infinite;
    // 上报 UCI 的得分（裁剪到搜索窗口内）
    public int UciScore = -Values.Infinite;
    // 得分上/下界不精确标记及上一得分是否精确
    public bool InexactLower, InexactUpper, PreviousScoreExact;
    // 该根着法达到的选择深度
    public int SelDepth;

    // 初始化为仅含该着法自身的主变
    public RootMove(Move m)
    {
        Move = m;
        Pv.Add(m);
        PreviousPv.Add(m);
    }

    // 得分是否因窗口裁剪而不精确
    public bool IsInexact
    {
        get
        {
            return InexactLower || InexactUpper;
        }
    }
    // 是否为确定被杀死的负分
    public bool IsExactLoss
    {
        get
        {
            return Score != -Values.Infinite && Values.IsLoss(Score) && !IsInexact;
        }
    }
    // 清除上下界不精确标记
    public void UnsetInexact()
    {
        InexactLower = InexactUpper = false;
    }

    // 更新得分、UCI 得分、选择深度与主变
    public void UpdatePv(int value, int alpha, int beta, int selectiveDepth, PvMoves childPv)
    {
        Score = value;
        UciScore = Math.Clamp(value, alpha, beta);
        InexactLower = value >= beta;
        InexactUpper = value <= alpha;
        SelDepth = selectiveDepth;
        Pv.Clear();
        Pv.Add(Move);
        for (int i = 0; i < childPv.Length; ++i) Pv.Add(childPv[i]);
    }

    // 按搜索消耗加权更新平均分与平方分统计
    public void UpdateStatistics(int value, ulong nodesSearched)
    {
        ulong previousEffort = Math.Max(1UL, Effort);
        Effort += nodesSearched;
        const ulong Scale = 32, ChiNumerator = 3, ChiDenominator = 2, MinWeight = 12, MaxWeight = 24;
        ulong w = Math.Clamp((Scale * nodesSearched * ChiDenominator) /
                             (nodesSearched * ChiDenominator + ChiNumerator * previousEffort),
                             MinWeight, MaxWeight);
        ulong wMss = Math.Min(w, 16UL);
        long v2 = (long)value * Math.Abs(value);

        if (AverageScore == -Values.Infinite)
            AverageScore = value;
        else
        {
            // 与 C++ 无符号乘法/除法语义逐位一致
            unchecked
            {
                ulong sum = (ulong)(long)value * w + (ulong)(long)AverageScore * (Scale - w);
                AverageScore = (int)(sum / Scale);
            }
        }

        if (MeanSquaredScore == -Values.Infinite * Values.Infinite)
            MeanSquaredScore = value * Math.Abs(value);
        else
        {
            unchecked
            {
                ulong sum = (ulong)v2 * wMss + (ulong)(long)MeanSquaredScore * (Scale - wMss);
                MeanSquaredScore = (int)(sum / Scale);
            }
        }
    }
}

/// <summary>单线程搜索器，完整移植 Pikafish 的搜索算法与结构化输出。</summary>
public sealed class SearchWorker
{
    // 节点数输出阈值，超过后周期性上报搜索信息
    private const ulong NodesLimitOutput = 10_000_000;
    // 栈上已搜索着法列表容量
    private const int SearchedListCapacity = 32;
    // 搜索栈起始偏移，用于保留负层哨兵
    private const int StackOffset = 7;

    // 预计算的 LMR 基础降深表
    private static readonly int[] Reductions = CreateReductions();
    // 预计算的 LMR 历史降深乘数表
    private static readonly int[] LmrMultipliers = CreateLmrMultipliers();

    // 被搜索的棋盘局面
    private readonly Position _pos;
    // 各类历史启发数据表
    private readonly History _history;
    // 置换表
    private readonly TranspositionTable _tt;
    // NNUE 评估网络
    private readonly Network _network;
    // NNUE 累加器栈
    private readonly AccumulatorStack _accumulatorStack = new();
    // NNUE 累加器刷新缓存
    private readonly AccumulatorCaches _refreshTable;
    // UCI 搜索选项
    private readonly UciOptions _options;
    // 结构化搜索事件回调集合
    private readonly SearchCallbacks _callbacks;
    // 按 ply 索引的搜索栈帧数组
    private readonly SearchStack[] _stack = new SearchStack[Values.MaxPly + 10];
    // 根节点主变
    private readonly PvMoves _rootPv = new();

    // 当前搜索限制（时间、深度、节点数等）
    private SearchLimits _limits = new();
    // 时间管理器
    private readonly TimeManagement _tm = new();

    // 按得分排序的根着法列表
    private List<RootMove> _rootMoves = new();
    // 当前迭代深度
    private int _rootDepth;
    // 本次迭代达到的最大选择深度
    private int _selDepth;
    // 空着裁剪校验启用前的最小 ply
    private int _nmpMinPly;
    // 置换表着法历史记录
    private short _ttMoveHistory;
    // 是否处于寻找杀棋状态
    private bool _seekMate;
    // 已搜索节点数
    private long _nodes;
    // 当前迭代最优着法变化次数
    private long _bestMoveChanges;
    // 当前 MultiPV 索引与已排序根着法区间右边界
    private int _pvIdx, _pvLast;
    // 上一迭代当前 MultiPV 的主变
    private PvMoves? _lastIterationIdxPv;
    // 循环记录迭代得分的索引
    private int _iterIdx;
    // 当前时间削减系数
    private double _timeReduction = 1.0;
    // 衰减累计的最优着法变化次数
    private double _totBestMoveChanges;
    // 原始时间调整量
    private double _originalTimeAdjust = -1.0;
    // 上一轮迭代使用的时间削减系数
    private double _previousTimeReduction = 0.85;
    // 上一轮搜索的最优得分基准
    private int _bestPreviousScore = Values.Infinite;
    // 上一轮搜索的最优平均得分基准
    private int _bestPreviousAverageScore = Values.Infinite;
    // 最近四次迭代的最优得分
    private int[] _iterValue = new int[4];
    // ponder 命中时是否停止搜索
    private bool _stopOnPonderhit;
    // 距离下次时间检查的调用计数
    private int _callsCnt;
    // 上次输出搜索信息的时间戳
    private long _lastInfoTime;

    // 外部请求停止搜索的标志
    public volatile bool Stop;
    // 是否处于 ponder 搜索模式
    public bool Ponder;
    // 下一迭代是否加深搜索
    public bool IncreaseDepth = true;
    // 当前已搜索节点数
    public long Nodes
    {
        get
        {
            return _nodes;
        }
    }
    // 被搜索的局面
    public Position Position
    {
        get
        {
            return _pos;
        }
    }
    // 置换表
    public TranspositionTable Tt
    {
        get
        {
            return _tt;
        }
    }
    // 当前迭代深度
    public int RootDepth
    {
        get
        {
            return _rootDepth;
        }
    }
    // 根着法列表
    public List<RootMove> RootMoves
    {
        get
        {
            return _rootMoves;
        }
    }
    // 时间管理器
    public TimeManagement TimeManager
    {
        get
        {
            return _tm;
        }
    }

    // 初始化搜索器并绑定共享组件
    public SearchWorker(Position pos, History history, TranspositionTable tt, Network network,
                        UciOptions options, SearchCallbacks callbacks)
    {
        _pos = pos;
        _history = history;
        _tt = tt;
        _network = network;
        _refreshTable = new AccumulatorCaches(network.FeatureTransformer);
        _options = options;
        _callbacks = callbacks;
        for (int i = 0; i < _stack.Length; ++i) _stack[i] = new SearchStack();
        Clear();
    }

    // 生成基于自然对数的 LMR 基础降深表
    private static int[] CreateReductions()
    {
        var table = new int[Values.MaxPly + 10];
        for (int i = 1; i < table.Length; ++i)
            table[i] = (int)(1713 / 128.0 * Math.Log(i));
        return table;
    }

    // 生成基于二次分母的 LMR 历史乘数表
    private static int[] CreateLmrMultipliers()
    {
        var table = new int[17];
        const long Scale = 1L << 32;
        for (int d = 0; d <= 16; ++d)
        {
            int divisor = 3000 + 7 * (d - 9) * (d - 8);
            table[d] = (int)((Scale + divisor - 1) / divisor);
        }
        return table;
    }

    // 按相对层数偏移访问搜索栈帧
    private SearchStack Ss(int index)
    {
        return _stack[StackOffset + index];
    }

    // 重置历史表、缓存与搜索状态
    public void Clear()
    {
        _history.Clear();
        _refreshTable.Clear(_network.FeatureTransformer);
        _ttMoveHistory = 0;
        _bestPreviousScore = Values.Infinite;
        _bestPreviousAverageScore = Values.Infinite;
        _originalTimeAdjust = -1.0;
        _previousTimeReduction = 0.85;
        _callsCnt = 0;
        _tm.Clear();
    }

    // 设置搜索限制并记录起始时间
    public void SetLimits(SearchLimits limits)
    {
        _limits = limits;
        _limits.StartTime = Environment.TickCount64;
        if (_limits.StartTime == 0) _limits.StartTime = 1;
    }

    /// <summary>开始一次搜索，完成后通过 callbacks.OnBestmove 输出最优着法。</summary>
    public void StartSearching()
    {
        Stop = false;
        _accumulatorStack.Reset();
        _nodes = 0;
        _bestMoveChanges = 0;
        _rootDepth = 0;
        _lastInfoTime = Environment.TickCount64;

        _tm.Init(_limits, _pos.SideToMove, _pos.GamePly, _options, ref _originalTimeAdjust);
        _tt.NewSearch();
        _callbacks.OnStart?.Invoke();

        BuildRootMoves();
        if (_rootMoves.Count == 0)
        {
            _callbacks.OnUpdateNoMoves?.Invoke(new InfoShort(0, ScoreUtil.MakeScore(-Values.Mate, _pos)));
            _callbacks.OnBestmove?.Invoke(new BestmoveInfo(Move.None, null));
            return;
        }

        bool uciPvSent = IterativeDeepening();
        Stop = true;

        if (Ponder || _limits.Infinite)
        {
            // 无限/ponder 模式由外部请求 Stop，此处已收到停止则直接结束
        }

        _bestPreviousScore = _rootMoves[0].Score;
        _bestPreviousAverageScore = _rootMoves[0].AverageScore;

        if (_rootMoves[0].Pv.Count == 1 && _rootMoves[0].ExtractPonderFromTt(_tt, _pos))
            uciPvSent = false;

        if (!uciPvSent)
            OutputPv(_rootDepth);

        Move best = _rootMoves[0].Pv.Count > 0 ? _rootMoves[0].Pv[0] : Move.None;
        Move? ponder = _rootMoves[0].Pv.Count > 1 ? _rootMoves[0].Pv[1] : null;
        _callbacks.OnBestmove?.Invoke(new BestmoveInfo(best, ponder));
    }

    // 生成并过滤合法根着法
    private void BuildRootMoves()
    {
        _rootMoves.Clear();
        Span<Move> moves = stackalloc Move[Values.MaxMoves];
        int n = Movegen.Generate(_pos, GenType.All, moves);
        for (int i = 0; i < n; ++i)
        {
            Move m = moves[i];
            if (!_pos.Legal(m)) continue;
            if (_limits.SearchMoves.Count > 0 && !_limits.SearchMoves.Contains(m)) continue;
            _rootMoves.Add(new RootMove(m));
        }
    }

    // 迭代加深主循环，驱动 aspiration 窗口、MultiPV 与时间管理
    private bool IterativeDeepening()
    {
        if (_bestPreviousScore == Values.Infinite)
            Array.Fill(_iterValue, Values.Zero);
        else
            Array.Fill(_iterValue, _bestPreviousScore);

        int multiPV = Math.Min(_options.MultiPV, _rootMoves.Count);
        int searchAgainCounter = 0;
        ulong totalEffort = 0;
        bool uciPvSent = false;
        List<Move> lastBestMovePv = new();
        int lastBestMoveDepth = 0;
        int lastBestMoveScore = -Values.Infinite;

        for (int i = 1; i <= StackOffset; ++i)
        {
            // 哨兵：continuationHistory[0][0][NO_PIECE][0] 与 continuationCorrectionHistory[NO_PIECE][0]
            Ss(-i).ContHistBlock = 0;
            Ss(-i).ContCorrBlock = 0;
            Ss(-i).StaticEval = Values.None;
        }
        for (int i = 0; i <= Values.MaxPly + 2; ++i)
            Ss(i).Ply = i;
        Ss(0).Pv = _rootPv;

        _history.FillLowPly(99);
        _history.DecayMainHistory();

        while (_rootDepth + 1 < Values.MaxPly && !Stop
               && !(_limits.Depth != 0 && _rootDepth >= _limits.Depth))
        {
            ++_rootDepth;
            int seekMateThreshold = 750 + 220000 / (_rootDepth * _rootDepth);
            uciPvSent = false;

            for (int i = 0; i < _rootMoves.Count; ++i)
            {
                _rootMoves[i].PreviousScore = _rootMoves[i].Score;
                _rootMoves[i].PreviousPv = new List<Move>(_rootMoves[i].Pv);
                _rootMoves[i].PreviousScoreExact = i < multiPV;
            }

            int pvFirst = 0;
            _pvLast = _rootMoves.Count;
            if (!IncreaseDepth) ++searchAgainCounter;

            int pvIdx = 0;
            for (; pvIdx < multiPV; ++pvIdx)
            {
                _pvIdx = pvIdx;
                _lastIterationIdxPv = new PvMoves();
                _lastIterationIdxPv.AssignFrom(_rootMoves[pvIdx].PreviousPv);
                _selDepth = 0;
                _seekMate = _rootMoves[pvIdx].PreviousScore != -Values.Infinite
                         && Math.Abs(_rootMoves[pvIdx].PreviousScore) >= seekMateThreshold;

                SearchAspirationWindow(searchAgainCounter);

                if (Stop && pvIdx != 0)
                    RecoverAbortedMultiPv(_rootMoves, pvIdx, multiPV);

                SortRange(_rootMoves, pvFirst, pvIdx + 1 - pvFirst);

                if (!Stop && (pvIdx + 1 == multiPV || _nodes > (long)NodesLimitOutput))
                {
                    OutputPv(_rootDepth);
                    uciPvSent = pvIdx + 1 == multiPV;
                }
                if (pvIdx == 0) totalEffort = (ulong)_nodes;
                if (Stop) break;
            }

            bool forgottenMate = lastBestMoveScore != -Values.Infinite && Values.IsDecisive(lastBestMoveScore)
                && (Math.Abs(_rootMoves[0].Score) < Math.Abs(lastBestMoveScore) || _rootMoves[0].IsInexact);

            if (!Stop)
            {
                if (lastBestMovePv.Count == 0 || lastBestMovePv[0] != _rootMoves[0].Pv[0])
                    lastBestMoveDepth = _rootDepth;
                if (!forgottenMate)
                {
                    lastBestMovePv = new List<Move>(_rootMoves[0].Pv);
                    lastBestMoveScore = _rootMoves[0].Score;
                }
            }

            bool abortedLossSearch = Stop && pvIdx == 0 && _rootMoves[0].IsExactLoss;
            if (abortedLossSearch || (_rootMoves[0].Score != -Values.Infinite && forgottenMate))
            {
                if (lastBestMovePv.Count > 0)
                {
                    int idx = _rootMoves.FindIndex(rm => rm.Move == lastBestMovePv[0]);
                    if (idx > 0)
                    {
                        RootMove tmp = _rootMoves[idx];
                        _rootMoves.RemoveAt(idx);
                        _rootMoves.Insert(0, tmp);
                    }
                    _rootMoves[0].Score = _rootMoves[0].UciScore = lastBestMoveScore;
                    _rootMoves[0].Pv = new List<Move>(lastBestMovePv);
                    _rootMoves[0].UnsetInexact();
                    uciPvSent = false;
                }
                else if (abortedLossSearch)
                    _rootMoves[0].InexactLower = true;
            }

            if (_limits.Mate != 0 && !Stop && Values.IsDecisive(_rootMoves[0].Score)
                && Values.Mate - Math.Abs(_rootMoves[0].Score) <= 2 * _limits.Mate)
                Stop = true;

            if (_limits.UseTimeManagement && !Stop && !_stopOnPonderhit)
            {
                ulong nodesEffort = _rootMoves[0].Effort * 100000 / Math.Max(1UL, totalEffort);
                double fallingEval = (16.93 + 2.73 * (_bestPreviousAverageScore - _rootMoves[0].Score)
                                      + 0.8 * (_iterValue[_iterIdx] - _rootMoves[0].Score)) / 100.0;
                fallingEval = Math.Clamp(fallingEval, 0.610, 1.860);
                _timeReduction = Math.Clamp(Interpolate(_rootDepth - lastBestMoveDepth, 8.00, 17.00, 0.670, 1.440), 0.670, 1.440);
                double reduction = (2.100 + _previousTimeReduction) / (2.480 * _timeReduction);
                _totBestMoveChanges /= 2;
                _totBestMoveChanges += _bestMoveChanges;
                _bestMoveChanges = 0;
                double bestMoveInstability = 0.960 + 1.630 * _totBestMoveChanges;
                double highBestMoveEffort = Math.Clamp(Interpolate((long)nodesEffort, 78000L, 94000L, 0.960, 0.740), 0.740, 0.960);
                double totalTime = _tm.Optimum() * fallingEval * reduction * bestMoveInstability * highBestMoveEffort;
                if (_rootMoves.Count == 1) Stop = true;
                long elapsed = Elapsed();
                if (elapsed > Math.Min(totalTime, (double)_tm.Maximum())
                    || _rootMoves[multiPV - 1].Score >= Values.MateIn(3)
                    || _rootMoves[0].Score == Values.MatedIn(2))
                {
                    if (Ponder) _stopOnPonderhit = true;
                    else Stop = true;
                }
                else
                    IncreaseDepth = Ponder || elapsed <= totalTime * 0.26;
            }

            _iterValue[_iterIdx] = _rootMoves[0].Score;
            _iterIdx = (_iterIdx + 1) & 3;
        }

        _previousTimeReduction = _timeReduction;
        return uciPvSent;
    }

    // 根着法排序比较：得分高优先，同分按上一得分
    private static int CompareRootMoves(RootMove a, RootMove b)
    {
        return a.Score != b.Score ? b.Score.CompareTo(a.Score) : b.PreviousScore.CompareTo(a.PreviousScore);
    }

    /// <summary>稳定插入排序，对应 C++ std::stable_sort 的部分区间排序。</summary>
    private static void SortRange(List<RootMove> moves, int start, int count)
    {
        for (int i = start + 1; i < start + count; ++i)
        {
            RootMove current = moves[i];
            int j = i - 1;
            while (j >= start && CompareRootMoves(current, moves[j]) < 0)
            {
                moves[j + 1] = moves[j];
                --j;
            }
            moves[j + 1] = current;
        }
    }

    // 按 double 横坐标做线性插值
    private static double Interpolate(double x, double x1, double x2, double y1, double y2)
    {
        return y1 + (y2 - y1) * (x - x1) / (x2 - x1);
    }

    // 按 long 横坐标做线性插值
    private static double Interpolate(long x, long x1, long x2, double y1, double y2)
    {
        return y1 + (y2 - y1) * (x - x1) / (double)(x2 - x1);
    }

    // 以历史平均分为中心的 aspiration window 搜索循环
    private void SearchAspirationWindow(int searchAgainCounter)
    {
        RootMove rm = _rootMoves[_pvIdx];
        int delta = 10 + Math.Abs(rm.MeanSquaredScore) / 39201;
        int alpha = Math.Max(rm.AverageScore - delta, -Values.Infinite);
        int beta = Math.Min(rm.AverageScore + delta, Values.Infinite);
        int failedHighCnt = 0;

        while (true)
        {
            int adjustedDepth = Math.Max(1, _rootDepth - failedHighCnt - 3 * (searchAgainCounter + 1) / 4);
            int bestValue = Search(NodeType.Root, 0, alpha, beta, adjustedDepth, false);
            SortRange(_rootMoves, _pvIdx, _pvLast - _pvIdx);

            if (Stop || (bestValue > alpha && bestValue < beta)) return;
            if (_options.MultiPV == 1 && _nodes > (long)NodesLimitOutput)
                OutputPv(_rootDepth);

            if (bestValue <= alpha)
            {
                beta = alpha;
                alpha = Math.Max(bestValue - delta, -Values.Infinite);
                failedHighCnt = 0;
                _stopOnPonderhit = false;
            }
            else
            {
                alpha = Math.Max(beta - delta, alpha);
                beta = Math.Min(bestValue + delta, Values.Infinite);
                ++failedHighCnt;
            }
            delta += 44 * delta / 128;
        }
    }

    // 计算兵、子力、非兵及续延校正综合值
    private int CorrectionValue(int ssIdx)
    {
        Move m = Ss(ssIdx - 1).CurrentMove;
        int pcv = _history.PawnCorrection(_pos, _pos.Pieces(PieceType.Rook).NonZero);
        int micv = _history.MinorCorrection(_pos);
        int wnpcv = _history.NonPawnCorrection(_pos, Color.White);
        int bnpcv = _history.NonPawnCorrection(_pos, Color.Black);
        int cntcv;
        if (m.IsOk())
        {
            Square to = m.ToSquare();
            Piece pc = _pos.PieceOn(to);
            cntcv = 8006 * _history.ContinuationCorrectionAt(Ss(ssIdx - 2).ContCorrBlock, pc, to)
                  + 8006 * _history.ContinuationCorrectionAt(Ss(ssIdx - 4).ContCorrBlock, pc, to)
                  + 6403 * _history.ContinuationCorrectionAt(Ss(ssIdx - 6).ContCorrBlock, pc, to);
        }
        else
            cntcv = 90287;
        return 4136 * pcv + 3448 * micv + 7512 * (wnpcv + bnpcv) + cntcv;
    }

    // 将校正值应用到静态评估并限制在合法范围内
    private static int ToCorrectedStaticEval(int v, int cv)
    {
        return Math.Clamp(v + cv / 131072, Values.MatedInMaxPly + 1, Values.MateInMaxPly - 1);
    }

    // 判断置换表得分是否可用于修正静态评估
    private static bool SupportsEvalAdjustment(TTData ttData, int staticEval)
    {
        return Values.IsValid(ttData.Value) &&
            (ttData.Bound & (ttData.Value > staticEval ? Bound.Lower : Bound.Upper)) != 0;
    }

    // 将搜索得分转换为置换表存储值（胜负分按 ply 调整）
    private static int ValueToTt(int v, int ply)
    {
        return Values.IsWin(v) ? v + ply : Values.IsLoss(v) ? v - ply : v;
    }

    // 将置换表得分还原为当前 ply 的得分
    private static int ValueFromTt(int v, int ply, int r60c)
    {
        if (!Values.IsValid(v)) return Values.None;
        if (Values.IsWin(v))
            return Values.Mate - v > 120 - r60c ? Values.MateInMaxPly - 1 : v - ply;
        if (Values.IsLoss(v))
            return Values.Mate + v > 120 - r60c ? Values.MatedInMaxPly + 1 : v + ply;
        return v;
    }

    // 返回带节点奇偶微差的和棋分
    private static int ValueDraw(long nodes)
    {
        return Values.Draw - 1 + (int)(nodes & 0x2);
    }

    // 按当前深度缩放历史值用于 LMR 调整
    private static int LmrHistory(int history, int depth)
    {
        return (int)((long)history * LmrMultipliers[Math.Min(depth, 16)] / (1L << 32));
    }

    // 计算 LMR 基础降深（未改进时加大降深）
    private static int Reduction(bool improving, int d, int mn)
    {
        uint reductionScale = (uint)(Reductions[Math.Min(d, Reductions.Length - 1)] *
                                     Reductions[Math.Min(mn, Reductions.Length - 1)]);
        return (int)(reductionScale + (improving ? 0 : reductionScale * 165 / 512) + 1931);
    }

    // 判断是否为连续往返的洗牌式着法
    private bool IsShuffling(Move move, int ssIdx)
    {
        if (_pos.Capture(move) || _pos.Rule60Count() < 10) return false;
        if (_pos.RepWindow() < 6 || Ss(ssIdx).Ply < 20) return false;
        return move.FromSquare() == Ss(ssIdx - 2).CurrentMove.ToSquare()
            && Ss(ssIdx - 2).CurrentMove.FromSquare() == Ss(ssIdx - 4).CurrentMove.ToSquare();
    }

    // 调用 NNUE 评估当前局面静态分
    private int Evaluate()
    {
        return Evaluator.Evaluate(_network, _pos, _accumulatorStack, _refreshTable);
    }

    // 获取已用搜索时间（毫秒）
    private long Elapsed()
    {
        return _tm.Elapsed(() => _nodes);
    }

    // 周期性检查时间与节点限制并决定是否停止
    private void CheckTime()
    {
        if (--_callsCnt > 0) return;
        _callsCnt = _limits.Nodes != 0 ? (int)Math.Min(512, _limits.Nodes / 1024) : 512;
        long elapsed = Elapsed();
        long tick = _limits.StartTime + elapsed;
        if (tick - _lastInfoTime >= 1000) _lastInfoTime = tick;

        if (Ponder) return;
        if ((_limits.UseTimeManagement && (elapsed > _tm.Maximum() || _stopOnPonderhit))
            || (_limits.MoveTime != 0 && elapsed >= _limits.MoveTime)
            || (_limits.Nodes != 0 && (ulong)_nodes >= _limits.Nodes))
            Stop = true;
    }

    // 执行着法并更新搜索栈与 NNUE 累加器
    private void DoMove(Move move, bool givesCheck, bool capture, int ssIdx)
    {
        Piece pc = _pos.MovedPiece(move);
        Square to = move.ToSquare();
        if (capture)
            Ss(ssIdx).CaptureIdx = _history.CaptureIndex(_pos, move, _pos.ThreatsBy(PieceType.AllPieces));
        ++_nodes;
        ref Dirties dirties = ref _accumulatorStack.Push(_pos);
        _pos.DoMove(move, givesCheck, ref dirties);
        SearchStack ss = Ss(ssIdx);
        ss.CurrentMove = move;
        ss.ContHistBlock = History.ContinuationBlock(ss.InCheck, capture, pc, to);
        ss.ContCorrBlock = History.ContinuationCorrectionBlock(pc, to);
    }

    // 撤销着法并弹出 NNUE 累加器
    private void UndoMove(Move move)
    {
        _pos.UndoMove(move);
        _accumulatorStack.Pop();
    }

    // 执行空着并重置对应搜索栈历史块
    private void DoNullMove(int ssIdx)
    {
        _pos.DoNullMove();
        SearchStack ss = Ss(ssIdx);
        ss.CurrentMove = Move.Null;
        ss.ContHistBlock = 0;
        ss.ContCorrBlock = 0;
    }

    // 撤销空着
    private void UndoNullMove()
    {
        _pos.UndoNullMove();
    }

    /// <summary>alpha-beta 主搜索，对应 C++ Worker::search&lt;nodeType&gt;。</summary>
    private int Search(NodeType nodeType, int ssIdx, int alpha, int beta, int depth, bool cutNode)
    {
        bool pvNode = nodeType != NodeType.NonPv;
        bool rootNode = nodeType == NodeType.Root;
        bool allNode = !(pvNode || cutNode);
        SearchStack ss = Ss(ssIdx);

        if (depth <= 0)
            return QSearch(pvNode ? NodeType.Pv : NodeType.NonPv, ssIdx, alpha, beta);

        depth = Math.Min(depth, Values.MaxPly - 1);
        ss.InCheck = _pos.Checkers().NonZero;
        ss.MoveCount = 0;
        ss.FollowPV = rootNode
            || (Ss(ssIdx - 1).FollowPV && ss.Ply - 1 < (_lastIterationIdxPv?.Length ?? 0)
                && Ss(ssIdx - 1).CurrentMove == _lastIterationIdxPv![ss.Ply - 1]);

        CheckTime();
        if (pvNode && _selDepth < ss.Ply + 1) _selDepth = ss.Ply + 1;

        if (!rootNode)
        {
            int result;
            if (_pos.RuleJudge(out result, ss.Ply))
                return result == Values.Draw ? ValueDraw(_nodes) : result;
            if (result != Values.None)
            {
                if (result > Values.Draw) alpha = Math.Max(alpha, Values.Draw - 1);
                else beta = Math.Min(beta, Values.Draw + 1);
            }
            if (Stop || ss.Ply >= Values.MaxPly)
                return (ss.Ply >= Values.MaxPly && !ss.InCheck) ? Evaluate() : ValueDraw(_nodes);
            alpha = Math.Max(Values.MatedIn(ss.Ply), alpha);
            beta = Math.Min(Values.MateIn(ss.Ply + 1), beta);
            if (alpha >= beta) return alpha;
        }

        Color us = _pos.SideToMove;
        bool priorCapture = _pos.CapturedPiece() != Piece.NoPiece;
        Move excludedMove = ss.ExcludedMove;
        int priorReduction = Ss(ssIdx - 1).Reduction;
        Square prevSq = Ss(ssIdx - 1).CurrentMove.IsOk() ? Ss(ssIdx - 1).CurrentMove.ToSquare() : Square.SQ_NONE;
        Ss(ssIdx - 1).Reduction = 0;
        ss.StatScore = 0;
        Ss(ssIdx + 2).CutoffCnt = 0;
        Ss(ssIdx + 1).PriorNMPFailHigh = 0;
        ss.EvalRecord = Values.None;

        int bestValue = -Values.Infinite, maxValue = Values.Infinite, eval;
        Move bestMove = Move.None;
        int correctionValue = CorrectionValue(ssIdx);

        // Step 4. TT lookup
        ulong posKey = _pos.Key();
        bool ttHit = _tt.Probe(posKey, out TTData ttData, out int clIdx, out int entryIdx);
        ss.TtHit = ttHit;
        if (rootNode) ttData = new TTData(_rootMoves[_pvIdx].Move, ttData.Value, ttData.Eval, ttData.Depth, ttData.Bound, ttData.IsPv);
        ttData = new TTData(ttData.Move, ValueFromTt(ttData.Value, ss.Ply, _pos.Rule60Count()),
                            ttData.Eval, ttData.Depth, ttData.Bound, ttData.IsPv);
        ss.TtPv = excludedMove.IsOk() ? ss.TtPv : pvNode || ttData.IsPv;
        bool ttCapture = ttData.Move.IsOk() && _pos.Capture(ttData.Move);

        // Step 5. Static evaluation
        int unadjustedStaticEval = Values.None;
        if (ss.InCheck)
            ss.StaticEval = eval = Ss(ssIdx - 2).StaticEval;
        else if (excludedMove.IsOk())
            unadjustedStaticEval = eval = ss.StaticEval;
        else
        {
            unadjustedStaticEval = ttHit && Values.IsValid(ttData.Eval) ? ttData.Eval : Evaluate();
            ss.StaticEval = ToCorrectedStaticEval(unadjustedStaticEval, correctionValue);
            eval = ttHit && SupportsEvalAdjustment(ttData, ss.StaticEval) ? ttData.Value : ss.StaticEval;
            if (!ttHit)
                _tt.Write(clIdx, entryIdx, posKey, Values.None, ss.TtPv, Bound.None,
                          Values.DepthUnsearched, Move.None, unadjustedStaticEval);
        }

        int staticEvalDiff = Values.IsValid(Ss(ssIdx - 1).StaticEval) && Values.IsValid(ss.StaticEval)
            ? Ss(ssIdx - 1).StaticEval + ss.StaticEval : 0;
        bool improving = ss.StaticEval > Ss(ssIdx - 2).StaticEval;
        bool opponentWorsening = staticEvalDiff > 0;

        if (priorReduction >= 3 && !opponentWorsening) ++depth;
        if (priorReduction >= 2 && depth >= 2 && staticEvalDiff > 194) --depth;
        if (priorReduction >= 1 && !ss.InCheck && !Ss(ssIdx - 1).InCheck && !Ss(ssIdx - 1).ExcludedMove.IsOk())
        {
            int gain = -staticEvalDiff;
            if (!Values.IsValid(Ss(ssIdx - 1).EvalRecord)) Ss(ssIdx - 1).EvalRecord = gain;
            else if (gain > Ss(ssIdx - 1).EvalRecord)
            {
                Ss(ssIdx - 1).EvalRecord = gain;
                ++depth;
            }
        }

        // Step 6. Early TT cutoff
        if (!pvNode && !excludedMove.IsOk() && Values.IsValid(ttData.Value)
            && ttData.Depth > depth - (ttData.Value <= beta ? 1 : 0))
        {
            if ((ttData.Bound & (ttData.Value >= beta ? Bound.Lower : Bound.Upper)) != 0
                && (cutNode == (ttData.Value >= beta) || depth > 5))
            {
                if (ttData.Move.IsOk() && ttData.Value >= beta)
                {
                    if (!ttCapture)
                        UpdateQuietHistories(ssIdx, ttData.Move, 127 * depth);
                    if (prevSq != Square.SQ_NONE && Ss(ssIdx - 1).MoveCount < 3 && !priorCapture)
                        UpdateContinuationHistories(ssIdx - 1, _pos.PieceOn(prevSq), prevSq, -2222);
                }
                if (_pos.Rule60Count() < 116)
                {
                    if (depth >= 7 && ttData.Move.IsOk() && _pos.Legal(ttData.Move)
                        && !Values.IsDecisive(ttData.Value))
                    {
                        _pos.DoMove(ttData.Move);
                        ulong nextKey = _pos.Key();
                        bool ttHitNext = _tt.Probe(nextKey, out TTData ttDataNext, out _, out _);
                        _pos.UndoMove(ttData.Move);
                        if (!ttHitNext || !Values.IsValid(ttDataNext.Value)) return ttData.Value;
                        if ((ttData.Value >= beta) == (-ttDataNext.Value >= beta)) return ttData.Value;
                    }
                    else return ttData.Value;
                }
            }
            else if (depth > 5)
                _tt.Penalize(clIdx, entryIdx, 1);
        }

        if (ss.InCheck) goto movesLoop;

        if (Ss(ssIdx - 1).CurrentMove.IsOk() && !Ss(ssIdx - 1).InCheck && !priorCapture)
        {
            int evalDiff = Math.Clamp(-staticEvalDiff, -109, 185) + 35;
            _history.UpdateMain(us.Flip(), Ss(ssIdx - 1).CurrentMove.Raw(), evalDiff * 13);
            if (!ttHit && _pos.PieceOn(prevSq).TypeOf() != PieceType.Pawn)
                _history.UpdatePawn(_pos, _pos.PieceOn(prevSq), prevSq, evalDiff * 12);
        }

        // Step 8. Razoring
        if (allNode && eval < alpha - 511 * depth && !_seekMate)
            return QSearch(NodeType.NonPv, ssIdx, alpha, beta);

        // Step 9. Futility pruning
        if (!ss.TtPv && depth < (_seekMate ? 6 : 15) && eval >= beta
            && (!ttData.Move.IsOk() || ttCapture) && !Values.IsLoss(beta) && !Values.IsWin(eval))
        {
            int futilityMult = Math.Min(41 + depth * 4, 127) - 33 * (!ss.TtHit ? 1 : 0);
            int futilityMargin = futilityMult * depth
                - (2500 * (improving ? 1 : 0) + 333 * (opponentWorsening ? 1 : 0)) * futilityMult / 1024
                + Math.Abs(correctionValue) / 133448;
            if (eval - futilityMargin >= beta)
                return (718 * beta + 306 * eval) / 1024;
        }

        // Step 10. Null move pruning with verification
        if (cutNode
            && ss.StaticEval + 50 * ss.PriorNMPFailHigh >= beta - 8 * depth - 51 * (improving ? 1 : 0) + 188
            && !excludedMove.IsOk() && _pos.MajorMaterial(us) != 0 && ss.Ply >= _nmpMinPly && beta >= -2000)
        {
            int R = 8 + depth / 3 + Math.Clamp((ss.StaticEval - beta) / 256, 0, ss.Ply / 2);
            if (_seekMate) R -= R / 2;
            DoNullMove(ssIdx);
            int nullValue = -Search(NodeType.NonPv, ssIdx + 1, -beta, -beta + 1, depth - R, false);
            UndoNullMove();
            if (nullValue >= beta && !Values.IsWin(nullValue))
            {
                if (_nmpMinPly != 0 || depth < 15)
                {
                    ++ss.PriorNMPFailHigh;
                    return nullValue;
                }
                _nmpMinPly = ss.Ply + 3 * (depth - R) / 4;
                int v = Search(NodeType.NonPv, ssIdx, beta - 1, beta, depth - R, false);
                _nmpMinPly = 0;
                if (v >= beta)
                {
                    ++ss.PriorNMPFailHigh;
                    return nullValue;
                }
            }
            else if (nullValue >= beta - 57 && depth >= 2)
                --depth;
        }

        improving |= ss.StaticEval >= beta;
        if (!allNode && depth >= 6 && !ttData.Move.IsOk()) --depth;

        // Step 12. ProbCut
        int probCutBeta = beta + 252 - 66 * (improving ? 1 : 0);
        if (depth >= 3 && !Values.IsDecisive(beta)
            && !(Values.IsValid(ttData.Value) && ttData.Value < probCutBeta))
        {
            MovePicker mp = new MovePicker(_pos, _history, ttData.Move, probCutBeta - ss.StaticEval);
            int probCutDepth = depth - (improving ? 5 : 3);
            Move move;
            while ((move = mp.NextMove()).IsOk())
            {
                if (move == excludedMove) continue;
                DoMove(move, _pos.GivesCheck(move), true, ssIdx);
                int pcValue = -QSearch(NodeType.NonPv, ssIdx + 1, -probCutBeta, -probCutBeta + 1);
                if (pcValue >= probCutBeta && probCutDepth > 0)
                    pcValue = -Search(NodeType.NonPv, ssIdx + 1, -probCutBeta, -probCutBeta + 1, probCutDepth, !cutNode);
                UndoMove(move);
                if (pcValue >= probCutBeta)
                {
                    _tt.Write(clIdx, entryIdx, posKey, ValueToTt(pcValue, ss.Ply), ss.TtPv, Bound.Lower,
                              probCutDepth + 1, move, unadjustedStaticEval);
                    if (!Values.IsDecisive(pcValue)) return pcValue - (probCutBeta - beta);
                }
            }
        }

    movesLoop:
        probCutBeta = beta + 470;
        if ((ttData.Bound & Bound.Lower) != 0 && ttData.Depth >= depth - 4 && ttData.Value >= probCutBeta
            && !Values.IsDecisive(beta) && Values.IsValid(ttData.Value) && !Values.IsDecisive(ttData.Value) && !_seekMate)
            return probCutBeta;

        int ch0 = Ss(ssIdx - 1).ContHistBlock;
        int ch1 = Ss(ssIdx - 2).ContHistBlock;
        int ch2 = Ss(ssIdx - 3).ContHistBlock;
        int ch3 = Ss(ssIdx - 4).ContHistBlock;
        int ch5 = Ss(ssIdx - 6).ContHistBlock;

        MovePicker movePicker = new MovePicker(_pos, _history, ttData.Move, depth, ss.Ply,
                                               ch0, ch1, ch2, ch3, ch5);
        Span<Move> quietsSearched = stackalloc Move[SearchedListCapacity];
        Span<Move> capturesSearched = stackalloc Move[SearchedListCapacity];
        int quietsSearchedCount = 0, capturesSearchedCount = 0;
        int moveCount = 0;
        Move m;
        while ((m = movePicker.NextMove()).IsOk())
        {
            if (m == excludedMove) continue;
            if (rootNode && !RootContainsFrom(_pvIdx, _pvLast, m)) continue;

            ss.MoveCount = ++moveCount;
            if (rootNode && _nodes > (long)NodesLimitOutput)
                _callbacks.OnIter?.Invoke(new InfoIteration(depth, m, moveCount + _pvIdx));
            if (pvNode) Ss(ssIdx + 1).Pv = null;

            int extension = 0;
            bool capture = _pos.Capture(m);
            bool givesCheck = _pos.GivesCheck(m);
            Piece movedPiece = _pos.MovedPiece(m);
            int newDepth = depth - 1;
            int r = Reduction(improving, depth, moveCount);
            if (pvNode) r -= 512;
            if (ss.TtPv) r += 923;

            if (!rootNode && _pos.MajorMaterial(us) != 0 && !Values.IsLoss(bestValue))
            {
                if (moveCount >= (3 + depth * depth) / (2 - (improving ? 1 : 0)))
                    movePicker.SkipQuietMoves();
                int lmrDepth = newDepth - r / 1005;
                if (capture || givesCheck)
                {
                    Piece capturedPiece = _pos.PieceOn(m.ToSquare());
                    int captHist = _history.CaptureValue(_pos, m, _pos.ThreatsBy(PieceType.AllPieces));
                    if (!givesCheck && lmrDepth < 19)
                    {
                        int futilityValue = ss.StaticEval + 322 + 331 * lmrDepth
                            + Values.PieceValue[(byte)capturedPiece.TypeOf()] + 229 * captHist / 1024;
                        if (futilityValue <= alpha) continue;
                    }
                    int margin = 258 * depth + captHist * 34 / 1024;
                    if (!_pos.SeeGe(m, -margin)) continue;
                }
                else if (!ss.FollowPV || !pvNode)
                {
                    int history = (1024 * _history.ContinuationAt(ch0, movedPiece, m.ToSquare())
                        + 1024 * _history.ContinuationAt(ch1, movedPiece, m.ToSquare())
                        + 1024 * _history.PawnValue(_pos, movedPiece, m.ToSquare())) / 1024;
                    if (history < -3020 * depth) continue;
                    history += 74 * _history.MainHistory(us, m.Raw()) / 32;
                    lmrDepth += LmrHistory(history, depth);
                    int futilityValue = ss.StaticEval + 132 * lmrDepth
                        + 107 * (ss.StaticEval > alpha ? 1 : 0) + 313;
                    if (!ss.InCheck && lmrDepth < 10 && futilityValue <= alpha)
                    {
                        if (bestValue <= futilityValue && !Values.IsWin(futilityValue))
                            bestValue = futilityValue;
                        continue;
                    }
                    lmrDepth = Math.Max(lmrDepth, 0);
                    if (!_pos.SeeGe(m, -35 * lmrDepth * lmrDepth)) continue;
                }
            }

            // Step 16. Singular extensions
            if (!rootNode && m == ttData.Move && !excludedMove.IsOk() && depth >= 5 + (ss.TtPv ? 1 : 0)
                && Values.IsValid(ttData.Value) && !Values.IsDecisive(ttData.Value)
                && (ttData.Bound & Bound.Lower) != 0 && ttData.Depth >= depth - 3
                && !IsShuffling(m, ssIdx) && !_seekMate)
            {
                int singularBeta = ttData.Value - (668 * depth + 1069 * (ss.TtPv && !pvNode ? 1 : 0) * depth) / 1024;
                int singularDepth = newDepth / 2;
                ss.ExcludedMove = m;
                int singularValue = Search(NodeType.NonPv, ssIdx, singularBeta - 1, singularBeta, singularDepth, cutNode);
                ss.ExcludedMove = Move.None;

                if (singularValue < singularBeta)
                {
                    int corrValAdj = Math.Abs(correctionValue) / 265717;
                    int doubleMargin = -3 + 230 * (pvNode ? 1 : 0) - 173 * (!ttCapture ? 1 : 0)
                        - corrValAdj - 1079 * _ttMoveHistory / 134272 - (ss.Ply > _rootDepth ? 42 : 0);
                    int tripleMargin = 106 + 300 * (pvNode ? 1 : 0) - 263 * (!ttCapture ? 1 : 0)
                        + 94 * (ss.TtPv ? 1 : 0) - corrValAdj - (ss.Ply > _rootDepth ? 60 : 0);
                    extension = 1 + (singularValue < singularBeta - doubleMargin ? 1 : 0)
                                  + (singularValue < singularBeta - tripleMargin ? 1 : 0);
                    ++depth;
                }
                else if (singularValue >= beta && !Values.IsDecisive(singularValue))
                {
                    _ttMoveHistory = History.GravityUpdate(_ttMoveHistory, -396 - 104 * depth, History.TTMoveHistoryLimit);
                    if (!ss.InCheck && singularValue > ss.StaticEval)
                    {
                        int bonus = Math.Clamp((int)(singularValue - ss.StaticEval) * 660 / 1024,
                            -History.CorrectionLimit / 4, History.CorrectionLimit / 4);
                        UpdateCorrectionHistory(ssIdx, bonus);
                    }
                    return singularValue;
                }
                else if (ttData.Value >= beta || cutNode)
                    extension = -3;
            }

            ulong nodeCount = rootNode ? (ulong)_nodes : 0;
            DoMove(m, givesCheck, capture, ssIdx);
            newDepth += extension;

            // Step 18. LMR
            if (pvNode || depth > 1)
            {
                if (ss.TtPv)
                    r -= 2357 + (pvNode ? 959 : 0)
                        + (Values.IsValid(ttData.Value) && ttData.Value > alpha ? 1114 : 0)
                        + (ttData.Depth >= depth ? 1136 + (cutNode ? 920 : 0) : 0);
                r += 858 - moveCount * 64 - Math.Abs(correctionValue) / 30382;
                if (cutNode) r += 3226 + 1036 * (!ttData.Move.IsOk() ? 1 : 0);
                if (ttCapture) r += 1553;
                if (Ss(ssIdx + 1).CutoffCnt > 1)
                    r += 259 + 1019 * (Ss(ssIdx + 1).CutoffCnt > 2 ? 1 : 0) + 1014 * (allNode ? 1 : 0);
                else if (m == ttData.Move) r -= 2711;

                if (capture)
                    ss.StatScore = (962 * Values.PieceValue[(byte)_pos.CapturedPiece()]
                                  + 128 * _history.CaptureAt(Ss(ssIdx).CaptureIdx)) / 128;
                else
                    ss.StatScore = (2044 * _history.MainHistory(us, m.Raw())
                        + 1142 * _history.ContinuationAt(ch0, movedPiece, m.ToSquare())
                        + 1020 * _history.ContinuationAt(ch1, movedPiece, m.ToSquare())) / 1024;

                r -= ss.StatScore * 956 / 8192;
                if (!capture && !Values.IsDecisive(alpha))
                    r += 3 * Math.Clamp(alpha - eval, -65, 92);
                if (allNode) r += r * 254 / (256 * depth + 255);
                if (_seekMate && r > 0) r += (givesCheck ? -r : r) / 4;
            }

            int value;
            if (depth >= 2 && moveCount > 1)
            {
                int d = Math.Max(1, newDepth + Math.Min(-r / 1024, ss.Ply < 2 * _rootDepth ? 2 : 0)) + (pvNode ? 1 : 0);
                ss.Reduction = newDepth - d;
                value = -Search(NodeType.NonPv, ssIdx + 1, -(alpha + 1), -alpha, d, true);
                ss.Reduction = 0;
                if (value > alpha)
                {
                    bool doDeeperSearch = d < newDepth && value > bestValue + 59;
                    bool doShallowerSearch = value < bestValue + 9;
                    newDepth += (doDeeperSearch ? 1 : 0) - (doShallowerSearch ? 1 : 0);
                    if (newDepth > d)
                        value = -Search(NodeType.NonPv, ssIdx + 1, -(alpha + 1), -alpha, newDepth, !cutNode);
                    UpdateContinuationHistories(ssIdx, movedPiece, m.ToSquare(), 1525);
                }
            }
            else if (!pvNode || moveCount > 1)
            {
                if (!ttData.Move.IsOk()) r += 980;
                value = -Search(NodeType.NonPv, ssIdx + 1, -(alpha + 1), -alpha,
                                newDepth - (r > 3141 ? 1 : 0) - (r > 4874 && newDepth > 2 ? 1 : 0), !cutNode);
            }
            else
                value = bestValue;

            if (pvNode && (moveCount == 1 || value > alpha))
            {
                Ss(ssIdx + 1).Pv = new PvMoves();
                Ss(ssIdx + 1).Pv!.Clear();
                if (rootNode || (m == ttData.Move
                    && ((Values.IsValid(ttData.Value) && Values.IsDecisive(ttData.Value) && ttData.Depth > 0)
                        || ttData.Depth > 1)))
                    newDepth = Math.Max(newDepth, 1);
                value = -Search(NodeType.Pv, ssIdx + 1, -beta, -alpha, newDepth, false);
            }

            UndoMove(m);
            if (Stop) return Values.Zero;

            if (rootNode)
            {
                RootMove rm = _rootMoves.First(x => x.Move == m);
                rm.UpdateStatistics(value, (ulong)_nodes - nodeCount);
                if (moveCount == 1 || value > alpha)
                {
                    rm.UpdatePv(value, alpha, beta, _selDepth, Ss(ssIdx + 1).Pv!);
                    if (moveCount > 1 && _pvIdx == 0) ++_bestMoveChanges;
                }
                else
                    rm.Score = -Values.Infinite;
            }

            int inc = value == bestValue && ss.Ply + 2 >= _rootDepth && (_nodes & 14) == 0
                && !Values.IsWin(Math.Abs(value) + 1) ? 1 : 0;
            if (value + inc > bestValue)
            {
                bestValue = value;
                if (value + inc > alpha)
                {
                    bestMove = m;
                    if (pvNode && !rootNode)
                        ss.Pv?.Update(m, Ss(ssIdx + 1).Pv);
                    if (value < beta)
                    {
                        if (depth > 3 && depth < 11 && !Values.IsDecisive(value)) depth -= 3;
                        alpha = value;
                    }
                    else
                    {
                        ss.CutoffCnt += (extension < 2 || pvNode) ? 1 : 0;
                        break;
                    }
                }
            }

            // 记录未成为最佳着法的已搜索着法，稍后统一降权
            if (m != bestMove && moveCount <= SearchedListCapacity)
            {
                if (capture) capturesSearched[capturesSearchedCount++] = m;
                else quietsSearched[quietsSearchedCount++] = m;
            }
        }

        if (!Values.IsDecisive(bestValue) && bestValue > beta && !Values.IsDecisive(alpha))
            bestValue = (bestValue * depth + beta) / (depth + 1);
        if (moveCount == 0)
            bestValue = excludedMove.IsOk() ? alpha : Values.MatedIn(ss.Ply);
        else if (bestMove.IsOk())
        {
            int statsDepth = depth + (!ss.InCheck && ss.StaticEval <= bestValue ? 1 : 0);
            UpdateAllStats(ssIdx, bestMove, prevSq, quietsSearched, quietsSearchedCount,
                           capturesSearched, capturesSearchedCount, statsDepth, ttData.Move);
            if (!pvNode)
                _ttMoveHistory = History.GravityUpdate(_ttMoveHistory,
                    bestMove == ttData.Move ? 799 : -863, History.TTMoveHistoryLimit);
        }
        else if (!priorCapture && prevSq != Square.SQ_NONE)
        {
            int bonusScale = -231 - Ss(ssIdx - 1).StatScore / 73 + Math.Min(62 * depth, 512)
                + 152 * (Ss(ssIdx - 1).MoveCount > 13 ? 1 : 0)
                + 76 * (!ss.InCheck && bestValue <= ss.StaticEval - 166 ? 1 : 0)
                + 163 * (!Ss(ssIdx - 1).InCheck && bestValue <= -Ss(ssIdx - 1).StaticEval - 109 ? 1 : 0);
            bonusScale = Math.Max(bonusScale, 0);
            int scaledBonus = Math.Min(148 * depth - 86, 2188) * bonusScale;
            UpdateContinuationHistories(ssIdx - 1, _pos.PieceOn(prevSq), prevSq, scaledBonus * 192 / 16384);
            _history.UpdateMain(us.Flip(), Ss(ssIdx - 1).CurrentMove.Raw(), scaledBonus * 216 / 32768);
            if (_pos.PieceOn(prevSq).TypeOf() != PieceType.Pawn)
                _history.UpdatePawn(_pos, _pos.PieceOn(prevSq), prevSq, scaledBonus * 244 / 8192);
        }
        else if (prevSq != Square.SQ_NONE)
            _history.UpdateCaptureAt(Ss(ssIdx - 1).CaptureIdx, 990);

        if (pvNode) bestValue = Math.Min(bestValue, maxValue);
        if (bestValue <= alpha) ss.TtPv = ss.TtPv || Ss(ssIdx - 1).TtPv;
        if (!excludedMove.IsOk() && !(rootNode && _pvIdx != 0))
            _tt.Write(clIdx, entryIdx, posKey, ValueToTt(bestValue, ss.Ply), ss.TtPv,
                      bestValue >= beta ? Bound.Lower : pvNode && bestMove.IsOk() ? Bound.Exact : Bound.Upper,
                      moveCount != 0 ? depth : Math.Min(Values.MaxPly - 1, depth + 6),
                      bestMove, unadjustedStaticEval);

        if (!ss.InCheck && !(bestMove.IsOk() && _pos.Capture(bestMove))
            && (bestValue > ss.StaticEval) == bestMove.IsOk())
        {
            int bonus = Math.Clamp((int)(bestValue - ss.StaticEval) * depth * (bestMove.IsOk() ? 12 : 17) / 128,
                -History.CorrectionLimit / 4, History.CorrectionLimit / 4);
            UpdateCorrectionHistory(ssIdx, 1091 * bonus / 1024);
        }
        return bestValue;
    }

    /// <summary>静态搜索，对应 C++ Worker::qsearch&lt;nodeType&gt;。</summary>
    private int QSearch(NodeType nodeType, int ssIdx, int alpha, int beta)
    {
        bool pvNode = nodeType == NodeType.Pv;
        SearchStack ss = Ss(ssIdx);
        PvMoves? pv = null;
        if (pvNode)
        {
            pv = new PvMoves();
            Ss(ssIdx + 1).Pv = pv;
            ss.Pv?.Clear();
        }

        Move bestMove = Move.None;
        ss.InCheck = _pos.Checkers().NonZero;
        int moveCount = 0;
        if (pvNode && _selDepth < ss.Ply + 1) _selDepth = ss.Ply + 1;

        int result;
        if (_pos.RuleJudge(out result, ss.Ply))
            return result;
        if (result != Values.None)
        {
            if (result > Values.Draw) alpha = Math.Max(alpha, Values.Draw);
            else beta = Math.Min(beta, Values.Draw);
            if (alpha >= beta) return alpha;
        }
        if (ss.Ply >= Values.MaxPly)
            return !ss.InCheck ? Evaluate() : Values.Draw;

        ulong posKey = _pos.Key();
        bool ttHit = _tt.Probe(posKey, out TTData ttData, out int clIdx, out int entryIdx);
        ss.TtHit = ttHit;
        ttData = new TTData(ttData.Move, ValueFromTt(ttData.Value, ss.Ply, _pos.Rule60Count()),
                            ttData.Eval, ttData.Depth, ttData.Bound, ttData.IsPv);
        if (!pvNode && ttData.Depth >= Values.DepthQs && Values.IsValid(ttData.Value)
            && (ttData.Bound & (ttData.Value >= beta ? Bound.Lower : Bound.Upper)) != 0)
            return ttData.Value;

        int unadjustedStaticEval = Values.None;
        int bestValue, futilityBase;
        if (ss.InCheck)
            bestValue = futilityBase = -Values.Infinite;
        else
        {
            int correctionValue = CorrectionValue(ssIdx);
            unadjustedStaticEval = ttHit && Values.IsValid(ttData.Eval) ? ttData.Eval : Evaluate();
            ss.StaticEval = ToCorrectedStaticEval(unadjustedStaticEval, correctionValue);
            bestValue = ttHit && SupportsEvalAdjustment(ttData, ss.StaticEval)
                && !Values.IsDecisive(ttData.Value) ? ttData.Value : ss.StaticEval;
            if (bestValue >= beta)
            {
                bestValue = (464 * bestValue + 560 * beta) / 1024;
                if (!ss.TtHit)
                    _tt.Write(clIdx, entryIdx, posKey, Values.None, false, Bound.None,
                              Values.DepthUnsearched, Move.None, unadjustedStaticEval);
                return bestValue;
            }
            if (bestValue > alpha) alpha = bestValue;
            futilityBase = ss.StaticEval + 219;
        }

        Square prevSq = Ss(ssIdx - 1).CurrentMove.IsOk() ? Ss(ssIdx - 1).CurrentMove.ToSquare() : Square.SQ_NONE;
        int qch0 = Ss(ssIdx - 1).ContHistBlock;
        MovePicker mp = new MovePicker(_pos, _history, ttData.Move, Values.DepthQs, ss.Ply, qch0, 0, 0, 0, 0);
        Move m;
        while ((m = mp.NextMove()).IsOk())
        {
            bool givesCheck = _pos.GivesCheck(m);
            bool capture = _pos.Capture(m);
            ++moveCount;
            if (!Values.IsLoss(bestValue))
            {
                if (!givesCheck && m.ToSquare() != prevSq && !Values.IsLoss(futilityBase))
                {
                    if (moveCount > 2) continue;
                    int futilityValue = futilityBase + Values.PieceValue[(byte)_pos.PieceOn(m.ToSquare()).TypeOf()];
                    if (futilityValue <= alpha)
                    {
                        bestValue = Math.Max(bestValue, futilityValue);
                        continue;
                    }
                    if (!_pos.SeeGe(m, alpha - futilityBase))
                    {
                        bestValue = Math.Max(bestValue, Math.Min(alpha, futilityBase));
                        continue;
                    }
                }
                if (!capture) continue;
                if (!_pos.SeeGe(m, -106)) continue;
            }

            DoMove(m, givesCheck, capture, ssIdx);
            int value = -QSearch(nodeType, ssIdx + 1, -beta, -alpha);
            UndoMove(m);

            if (value > bestValue)
            {
                bestValue = value;
                if (value > alpha)
                {
                    bestMove = m;
                    if (pvNode) ss.Pv?.Update(m, Ss(ssIdx + 1).Pv);
                    if (value < beta) alpha = value;
                    else break;
                }
            }
        }

        if (moveCount == 0 && (ss.InCheck || !_pos.HasAnyLegalMove()))
            return Values.MatedIn(ss.Ply);
        if (!Values.IsDecisive(bestValue) && bestValue > beta)
            bestValue = (477 * bestValue + 547 * beta) / 1024;
        _tt.Write(clIdx, entryIdx, posKey, ValueToTt(bestValue, ss.Ply), ttData.IsPv,
                  bestValue >= beta ? Bound.Lower : Bound.Upper, Values.DepthQs, bestMove, unadjustedStaticEval);
        return bestValue;
    }

    // 判断着法是否位于根着法列表指定区间内
    private bool RootContainsFrom(int from, int to, Move m)
    {
        for (int i = from; i < to; ++i)
            if (_rootMoves[i].Move == m) return true;
        return false;
    }

    // 更新静着相关的主历史、低层历史、续延历史与兵历史
    private void UpdateQuietHistories(int ssIdx, Move move, int bonus)
    {
        Color us = _pos.SideToMove;
        _history.UpdateMain(us, move.Raw(), bonus);
        if (Ss(ssIdx).Ply < History.LowPlyHistorySize)
            _history.UpdateLowPly(Ss(ssIdx).Ply, move.Raw(), bonus * 700 / 1024);

        Piece movedPiece = _pos.MovedPiece(move);
        Square to = move.ToSquare();
        UpdateContinuationHistories(ssIdx, movedPiece, to, bonus * 964 / 1024);
        _history.UpdatePawn(_pos, movedPiece, to, bonus * (bonus > -7 ? 913 : 561) / 1024);
    }

    // 更新多级续延历史表
    private void UpdateContinuationHistories(int ssIdx, Piece pc, Square to, int bonus)
    {
        ReadOnlySpan<(int Index, int Weight)> conthistBonuses = [(1, 538), (2, 319), (3, 146), (4, 260), (6, 221)];
        ReadOnlySpan<int> cmhcMultipliers = [98, 100, 101, 100, 116, 119];
        int positiveCount = 0;
        foreach (var (i, weight) in conthistBonuses)
        {
            // 被将军时只更新前两个续延历史
            if (Ss(ssIdx).InCheck && i > 2) break;
            if (Ss(ssIdx - i).CurrentMove.IsOk())
            {
                int block = Ss(ssIdx - i).ContHistBlock;
                if (_history.ContinuationAt(block, pc, to) > 0)
                    ++positiveCount;
                int multiplier = cmhcMultipliers[positiveCount];
                _history.UpdateContinuation(block, pc, to,
                    bonus * weight * multiplier / 65536 + 83 * (i < 2 ? 1 : 0));
            }
        }
    }

    // 更新兵、子力、非兵及续延校正历史
    private void UpdateCorrectionHistory(int ssIdx, int bonus)
    {
        bool rookExists = _pos.Pieces(PieceType.Rook).NonZero;
        _history.UpdatePawnCorrection(_pos, rookExists, bonus);
        _history.UpdateMinorCorrection(_pos, bonus * 146 / 128);
        _history.UpdateNonPawnCorrection(_pos, Color.White, bonus * 125 / 128);
        _history.UpdateNonPawnCorrection(_pos, Color.Black, bonus * 125 / 128);
        Move m = Ss(ssIdx - 1).CurrentMove;
        if (m.IsOk())
        {
            Square to = m.ToSquare();
            Piece pc = _pos.PieceOn(to);
            _history.UpdateContinuationCorrection(Ss(ssIdx - 2).ContCorrBlock, pc, to, bonus * 131 / 128);
            _history.UpdateContinuationCorrection(Ss(ssIdx - 4).ContCorrBlock, pc, to, bonus * 63 / 128);
            _history.UpdateContinuationCorrection(Ss(ssIdx - 6).ContCorrBlock, pc, to, bonus * 35 / 128);
        }
    }

    // 根据最佳着法及已搜索着法更新全部历史统计
    private void UpdateAllStats(int ssIdx, Move bestMove, Square prevSq,
                                ReadOnlySpan<Move> quietsSearched, int quietsCount,
                                ReadOnlySpan<Move> capturesSearched, int capturesCount,
                                int depth, Move ttMove)
    {
        Bitboard threats = _pos.ThreatsBy(PieceType.AllPieces);
        int bonus = Math.Min(161 * depth - 87, 1608) + 331 * (bestMove == ttMove ? 1 : 0)
            + 32 * Ss(ssIdx - 1).StatScore / 1024;
        int malus = Math.Min(859 * depth - 149, 2041);
        bonus += (int)((long)bonus * (quietsCount + capturesCount) / 256);

        if (!_pos.Capture(bestMove))
        {
            UpdateQuietHistories(ssIdx, bestMove, bonus * 893 / 1024);

            // 对未成为最佳着法的静着降权
            int actualMalus = malus * 1108 / 1024;
            for (int i = 0; i < quietsCount; ++i)
            {
                actualMalus = actualMalus * 955 / 1024;
                UpdateQuietHistories(ssIdx, quietsSearched[i], -actualMalus);
            }
        }
        else
        {
            _history.UpdateCapture(_pos, bestMove, threats, bonus * 1469 / 1024);
        }

        // 上一层的早期静着被反驳时额外惩罚
        if (Ss(ssIdx - 1).MoveCount == 1 + (Ss(ssIdx - 1).TtHit ? 1 : 0)
            && _pos.CapturedPiece() == Piece.NoPiece && prevSq != Square.SQ_NONE)
            UpdateContinuationHistories(ssIdx - 1, _pos.PieceOn(prevSq), prevSq, -malus * 620 / 1024);

        // 对未成为最佳着法的吃子降权
        for (int i = 0; i < capturesCount; ++i)
            _history.UpdateCapture(_pos, capturesSearched[i], threats, -malus * 1467 / 1024);
    }

    // 搜索中断后恢复被中止 MultiPV 的得分与主变
    private void RecoverAbortedMultiPv(List<RootMove> moves, int pvIdx, int multiPV)
    {
        RootMove completed = moves[pvIdx - 1];
        RootMove current = moves[pvIdx];
        bool completedLoss = Values.IsLoss(completed.Score);
        if ((completedLoss && CompareRootMoves(current, completed) < 0) || current.IsExactLoss)
        {
            if (current.PreviousScore != -Values.Infinite && current.PreviousScoreExact
                && current.PreviousScore <= completed.Score)
            {
                current.Score = current.UciScore = current.PreviousScore;
                current.Pv = new List<Move>(current.PreviousPv);
                current.UnsetInexact();
                current.PreviousScore = -Values.Infinite;
            }
            else
            {
                if (completedLoss)
                {
                    current.Score = current.UciScore = completed.Score;
                    current.PreviousScore = -Values.Infinite;
                    if (current.Pv.Count > 1) current.Pv.RemoveRange(1, current.Pv.Count - 1);
                }
                current.InexactUpper = completedLoss;
                current.InexactLower = !completedLoss;
            }
        }
        for (int i = pvIdx + 1; i < multiPV; ++i)
            if (moves[i].IsExactLoss) moves[i].InexactLower = true;
    }

    // 输出各 MultiPV 的完整搜索信息
    private void OutputPv(int depth)
    {
        if (_rootMoves.Count == 0) return;
        int multiPV = Math.Min(_options.MultiPV, _rootMoves.Count);
        long nodes = _nodes;
        for (int i = 0; i < multiPV; ++i)
        {
            RootMove rm = _rootMoves[i];
            bool usePreviousScore = rm.Score == -Values.Infinite;
            if (depth == 1 && usePreviousScore && i > 0) continue;
            int d = usePreviousScore ? Math.Max(1, depth - 1) : depth;
            int v = usePreviousScore ? rm.PreviousScore : rm.UciScore;
            if (v == -Values.Infinite) v = Values.Zero;
            List<Move> pvList = usePreviousScore ? rm.PreviousPv : rm.Pv;
            string pv = string.Join(' ', pvList.Select(m => m.ToString()));
            string wdl = _options.UciShowWdl
                ? string.Join(' ', ScoreUtil.Wdl(v, _pos)) : "";
            string bound = !usePreviousScore
                ? (rm.InexactLower ? "lowerbound" : rm.InexactUpper ? "upperbound" : "") : "";
            long time = Math.Max(1, _tm.ElapsedTime());
            _callbacks.OnUpdateFull?.Invoke(new InfoFull
            {
                Depth = d,
                SelDepth = rm.SelDepth,
                MultiPv = i + 1,
                Score = ScoreUtil.MakeScore(v, _pos),
                Wdl = wdl,
                Bound = bound,
                TimeMs = time,
                Nodes = nodes,
                Nps = nodes * 1000 / time,
                TbHits = 0,
                Pv = pv,
                HashFull = _tt.HashFull(),
            });
        }
    }
}

/// <summary>RootMove 的 TT ponder 提取辅助。</summary>
public static class RootMoveExtensions
{
    // 从置换表尝试提取 ponder 着法并追加到主变
    public static bool ExtractPonderFromTt(this RootMove rm, TranspositionTable tt, Position pos)
    {
        if (rm.Pv.Count != 1 || rm.Pv[0] == Move.None) return false;
        pos.DoMove(rm.Pv[0]);
        bool ok = false;
        if (!pos.RuleJudge(out _, 1) && tt.Probe(pos.Key(), out TTData data, out _, out _)
            && data.Move.IsOk() && pos.Legal(data.Move))
        {
            rm.Pv.Add(data.Move);
            ok = true;
        }
        pos.UndoMove(rm.Pv[0]);
        return ok;
    }
}
