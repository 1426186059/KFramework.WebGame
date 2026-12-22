namespace KFramework.Pikafish.WebClient2.Game.Model.Events
{
    // 数据层（MatchModel）向视图层发布的领域事件：全部为只读结构体，
    // 由 EventManager 按类型分发；携带视图完成过渡所需的数据快照，避免视图反查或轮询数据层。

    /// <summary>请求播放界面音效：select / move / capture / check / checkmate / invalid / start / end。</summary>
    public readonly struct SoundEvent
    {
        public readonly string Key;
        public SoundEvent(string key) { Key = key; }
    }

    /// <summary>提示条消息（Toast），ExpireMs 为 Environment.TickCount64 时间基准。</summary>
    public readonly struct ToastEvent
    {
        public readonly string Message;
        public readonly long ExpireMs;
        public ToastEvent(string message, long expireMs)
        {
            Message = message;
            ExpireMs = expireMs;
        }
    }

    /// <summary>走子完成（玩家/引擎/随机机器人）：Record 为着法记录，Status 为落子后的局面状态。</summary>
    public readonly struct MoveMadeEvent
    {
        public readonly MoveRecord Record;
        public readonly GameStatus Status;
        public MoveMadeEvent(MoveRecord record, GameStatus status)
        {
            Record = record;
            Status = status;
        }
    }

    /// <summary>对局重置（新开一局 / 悔棋回退）：视图应清除所有在途动画与结算调度。</summary>
    public readonly struct GameResetEvent
    {
        public readonly Game Game;
        public readonly bool FromUndo;
        public GameResetEvent(Game game, bool fromUndo)
        {
            Game = game;
            FromUndo = fromUndo;
        }
    }

    /// <summary>终局发生（将死/困毙/自然限着/重复等）：视图据此延迟弹出终局结算。</summary>
    public readonly struct GameEndedEvent
    {
        public readonly GameStatus Status;
        public readonly int Rounds;
        public readonly Side PlayerColor;
        public readonly string DifficultyLabel;
        public GameEndedEvent(GameStatus status, int rounds, Side playerColor, string difficultyLabel)
        {
            Status = status;
            Rounds = rounds;
            PlayerColor = playerColor;
            DifficultyLabel = difficultyLabel;
        }
    }

    /// <summary>选子变化：新选中一个己方棋子，或清空选择（Selected 为 null）。</summary>
    public readonly struct SelectionChangedEvent
    {
        public readonly Square? Selected;
        public SelectionChangedEvent(Square? selected) { Selected = selected; }
    }

    /// <summary>提示着法变化：Hint 为新的提示着法，或已清除（null / 超时 / 新走子）。</summary>
    public readonly struct HintChangedEvent
    {
        public readonly Move? Hint;
        public HintChangedEvent(Move? hint) { Hint = hint; }
    }

    /// <summary>引擎/机器人思考状态变化。</summary>
    public readonly struct ThinkingChangedEvent
    {
        public readonly bool Thinking;
        public ThinkingChangedEvent(bool thinking) { Thinking = thinking; }
    }

    /// <summary>分析/提示搜索产出一行新的引擎信息；PvText 为按当前局面转换好的中文主变。</summary>
    public readonly struct AnalysisUpdatedEvent
    {
        public readonly int Multipv;
        public readonly AnalysisInfo Info;
        public readonly string PvText;
        public AnalysisUpdatedEvent(int multipv, AnalysisInfo info, string pvText)
        {
            Multipv = multipv;
            Info = info;
            PvText = pvText;
        }
    }

    /// <summary>分析信息全部清空（走子/悔棋/新局/引擎走子前后）。</summary>
    public readonly struct AnalysisClearedEvent
    {
    }
}
