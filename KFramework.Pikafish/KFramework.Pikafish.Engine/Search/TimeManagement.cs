// 移植自 Pikafish/src/timeman.h、timeman.cpp
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Search;

/// <summary>根据时限、增量、步数、节点速度计算最优/最大思考时间。</summary>
public sealed class TimeManagement
{
    // 未设置时间限制时的哨兵值
    public const long NoBound = long.MaxValue / 2;

    // 搜索开始时间（TickCount64）
    private long _startTime;
    // 本步最优思考时间
    private long _optimumTime = NoBound;
    // 本步最大可用思考时间
    private long _maximumTime = NoBound;
    // 是否按节点数换算时间（nodestime）
    private bool _useNodesTime;
    // 按节点计时的剩余可用节点数
    private long _availableNodes = -1;
    // 上次记录的 MovesToGo，用于循环加时
    private int _previousMovesToGo;
    // 按节点计时时每个周期的预算节点数
    private long _cyclicBudget;

    /// <summary>返回本步最优思考时间。</summary>
    public long Optimum()
    {
        return _optimumTime;
    }
    /// <summary>返回本步最大思考时间。</summary>
    public long Maximum()
    {
        return _maximumTime;
    }
    /// <summary>返回自搜索开始以来的实际耗时（毫秒）。</summary>
    public long ElapsedTime()
    {
        return Environment.TickCount64 - _startTime;
    }
    /// <summary>返回已用时间：节点计时模式取节点数，否则取实际耗时。</summary>
    public long Elapsed(Func<long> nodes)
    {
        return _useNodesTime ? nodes() : ElapsedTime();
    }

    /// <summary>重置按节点计时的周期状态。</summary>
    public void Clear()
    {
        _availableNodes = -1;
        _previousMovesToGo = 0;
    }

    /// <summary>从可用节点时间预算中扣除已搜索节点。</summary>
    public void AdvanceNodesTime(long nodes)
    {
        _availableNodes = Math.Max(0, _availableNodes - nodes);
    }

    /// <summary>根据时限、增量、步数与选项计算最优/最大思考时间。</summary>
    public void Init(SearchLimits limits, Color us, int ply, UciOptions options, ref double originalTimeAdjust)
    {
        long npmsec = options.Nodestime;
        _startTime = limits.StartTime;
        _useNodesTime = npmsec != 0;

        if (_useNodesTime)
            limits.MoveTime *= npmsec;

        if (limits.Time[(byte)us] == 0)
        {
            _optimumTime = _maximumTime = NoBound;
            return;
        }

        long moveOverhead = options.MoveOverhead;
        double optScale, maxScale;

        if (_useNodesTime)
        {
            if (_availableNodes == -1)
            {
                _availableNodes = npmsec * limits.Time[(byte)us];
                _cyclicBudget = npmsec * (limits.Time[(byte)us] - limits.Inc[(byte)us]);
            }
            else if (limits.MovesToGo > 0 && limits.MovesToGo > _previousMovesToGo && _cyclicBudget > 0)
                _availableNodes += _cyclicBudget;

            _previousMovesToGo = limits.MovesToGo;
            limits.Time[(byte)us] = _availableNodes;
            limits.Inc[(byte)us] *= npmsec;
            limits.Npmsec = npmsec;
            moveOverhead *= npmsec;
        }

        long scaleFactor = _useNodesTime ? npmsec : 1;
        long scaledTime = Math.Max(1, limits.Time[(byte)us] / scaleFactor);
        int mtg = limits.MovesToGo != 0 ? Math.Min(limits.MovesToGo, 50) : 50;
        if (scaledTime < 1000 && limits.MovesToGo == 0)
            mtg = (int)(scaledTime * 0.05);

        long timeLeft = Math.Max(1, limits.Time[(byte)us] + limits.Inc[(byte)us] * (mtg - 1)
                                    - moveOverhead * (2 + mtg));

        if (limits.MovesToGo == 0)
        {
            if (originalTimeAdjust < 0)
                originalTimeAdjust = 0.3356 * Math.Log10((double)timeLeft / scaleFactor) - 0.4903;

            double logTimeInSec = Math.Log10(scaledTime / 1000.0);
            double optConstant = Math.Min(0.0034013 + 0.00020657 * logTimeInSec, 0.004536);
            double maxConstant = Math.Max(3.7803 + 2.8003 * logTimeInSec, 2.5470);

            optScale = Math.Min(0.017244 + Math.Pow(ply + 2.71111, 0.43433) * optConstant,
                                0.20577 * limits.Time[(byte)us] / timeLeft) * originalTimeAdjust;
            maxScale = Math.Min(7.002, maxConstant + ply / 13.184);
        }
        else
        {
            optScale = Math.Min((0.88 + ply / 116.4) / mtg, 0.88 * limits.Time[(byte)us] / timeLeft);
            maxScale = 1.3 + 0.11 * mtg;
        }

        if (!_useNodesTime && limits.MovesToGo != 1)
        {
            double timeAdvantage = (limits.Time[(byte)us] - limits.Time[(byte)us.Flip()]) /
                                   (1.0 + limits.Time[(byte)us] + limits.Time[(byte)us.Flip()]);
            optScale *= 1 + 0.9 * Math.Min(timeAdvantage, 0.0);
        }

        _optimumTime = (long)Math.Max(1.0, optScale * timeLeft);
        _maximumTime = (long)Math.Max(_optimumTime,
            Math.Min(0.8237 * limits.Time[(byte)us] - moveOverhead, maxScale * _optimumTime));

        if (options.Ponder)
            _optimumTime += _optimumTime / 4;
    }
}
