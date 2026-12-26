using System.Collections.Generic;
using System.Linq;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>对局胜负结果。</summary>
    public enum GameResult
    {
        /// <summary>红方胜。</summary>
        Red,
        /// <summary>黑方胜。</summary>
        Black,
        /// <summary>和棋。</summary>
        Draw,
        /// <summary>对局尚未结束。</summary>
        None,
    }

    /// <summary>对局结束原因。</summary>
    public enum GameReason
    {
        /// <summary>将死。</summary>
        Checkmate,
        /// <summary>困毙（无子可动判负）。</summary>
        Stalemate,
        /// <summary>三次重复局面判和。</summary>
        Repetition,
        /// <summary>长将判负。</summary>
        PerpetualCheck,
        /// <summary>60 回合（120 半回合）自然限着判和。</summary>
        SixtyMove,
        /// <summary>子力不足判和。</summary>
        Insufficient,
        /// <summary>认输。</summary>
        Resign,
        /// <summary>超时。</summary>
        Timeout,
        /// <summary>未结束/无原因。</summary>
        None,
    }

    /// <summary>局面裁决结果快照。</summary>
    public sealed class GameStatus
    {
        /// <summary>对局是否已结束。</summary>
        public bool Over { get; set; }
        /// <summary>胜负结果（Red/Black/Draw/None）。</summary>
        public GameResult Result { get; set; }
        /// <summary>结束原因（对局进行中为 None）。</summary>
        public GameReason Reason { get; set; }
        /// <summary>行棋方当前是否被将军。</summary>
        public bool InCheck { get; set; }
        /// <summary>当前行棋方的合法着法数量。</summary>
        public int LegalMoves { get; set; }
    }

    /// <summary>一步已走着的完整记录，供棋谱、悔棋与重复局面判定使用。</summary>
    public sealed class MoveRecord
    {
        /// <summary>着法坐标（起点 → 终点）。</summary>
        public Move Move { get; set; }
        /// <summary>着法的 UCCI 文本表示。</summary>
        public string Ucci { get; set; } = string.Empty;
        /// <summary>走动的棋子（含所属方与类型）。</summary>
        public Piece Piece { get; set; }
        /// <summary>被吃掉的棋子；未吃子时为 null。</summary>
        public Piece? Captured { get; set; }
        /// <summary>走子前的局面 FEN。</summary>
        public string FenBefore { get; set; } = string.Empty;
        /// <summary>走子后的局面 FEN。</summary>
        public string FenAfter { get; set; } = string.Empty;
        /// <summary>该着是否形成将军。</summary>
        public bool Check { get; set; }
        /// <summary>该着的中文记谱（含 +/# 后缀）。</summary>
        public string Notation { get; set; } = string.Empty;
    }

    /// <summary>
    /// 终局裁决纯函数（移植自 pikafish-js/packages/rules/src/adjudicate.ts）：根据局面计算将死/困毙、子力不足与 120 半回合自然限着。
    /// 对局级裁决优先级（认输 → 将死/困毙 → 子力不足 → 自然限着 → 三次重复/长将）由 <see cref="Game.ComputeStatus"/> 处理。
    /// </summary>
    public static class Adjudicate
    {
        /// <summary>判断是否双方均已无车/马/炮/兵等进攻子力（子力不足判和）。</summary>
        public static bool InsufficientMaterial(Position position)
        {
            Dictionary<Side, Dictionary<PieceType, int>> counts = BoardTools.CountPieces(position.Board);
            foreach (Side color in new[] { Side.Red, Side.Black })
            {
                Dictionary<PieceType, int> c = counts[color];
                int Get(PieceType t)
                {
                    return c.TryGetValue(t, out int n) ? n : 0;
                }
                if (Get(PieceType.Rook) > 0 || Get(PieceType.Knight) > 0
                    || Get(PieceType.Cannon) > 0 || Get(PieceType.Pawn) > 0)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>评估局面状态：无合法着法（将死/困毙）优先，其次子力不足与 120 半回合限着。</summary>
        public static GameStatus EvaluatePosition(Position position)
        {
            int legalCount = MoveGen.GenerateLegalMoves(position).Count;
            bool inCheck = MoveGen.IsKingInCheck(position, position.Turn);

            if (legalCount == 0)
            {
                GameResult winner = position.Turn == Side.Red ? GameResult.Black : GameResult.Red;
                return new GameStatus
                {
                    Over = true,
                    Result = winner,
                    Reason = inCheck ? GameReason.Checkmate : GameReason.Stalemate,
                    InCheck = inCheck,
                    LegalMoves = 0,
                };
            }

            if (InsufficientMaterial(position))
            {
                return new GameStatus
                {
                    Over = true,
                    Result = GameResult.Draw,
                    Reason = GameReason.Insufficient,
                    InCheck = inCheck,
                    LegalMoves = legalCount,
                };
            }

            if (position.Halfmove >= 120)
            {
                return new GameStatus
                {
                    Over = true,
                    Result = GameResult.Draw,
                    Reason = GameReason.SixtyMove,
                    InCheck = inCheck,
                    LegalMoves = legalCount,
                };
            }

            return new GameStatus
            {
                Over = false,
                Result = GameResult.None,
                Reason = GameReason.None,
                InCheck = inCheck,
                LegalMoves = legalCount,
            };
        }

        /// <summary>解析 FEN 并立即评估其局面状态。</summary>
        public static GameStatus StatusForFen(string fen)
        {
            return EvaluatePosition(BoardTools.ParseFen(fen));
        }

        /// <summary>判断给定 FEN 局面是否存在将帅照面。</summary>
        public static bool KingsFacingInFen(string fen)
        {
            return MoveGen.KingsFacing(BoardTools.ParseFen(fen).Board);
        }

        /// <summary>获取给定 FEN 局面中指定阵营将/帅的坐标。</summary>
        public static Square? KingSquare(string fen, Side color)
        {
            return BoardTools.FindKing(BoardTools.ParseFen(fen).Board, color);
        }
    }

    /// <summary>对局状态机：维护当前局面、着法历史、重复局面键与认输状态，并提供走子、悔棋与状态查询。</summary>
    public sealed class Game
    {
        /// <summary>当前局面。</summary>
        private Position _current;
        /// <summary>全部历史着法记录（按时间顺序）。</summary>
        private readonly List<MoveRecord> _records = new List<MoveRecord>();
        /// <summary>每步着法后的局面键列表，用于重复局面计数。</summary>
        private readonly List<string> _keys = new List<string>();
        /// <summary>认输方；无人认输时为 null。</summary>
        private Side? _resigned;
        /// <summary>状态版本号：每次走子/悔棋/认输递增，用于失效状态缓存。</summary>
        private int _version;
        /// <summary>最近一次计算的裁决结果缓存。</summary>
        private GameStatus? _statusCache;
        /// <summary>状态缓存对应的版本号。</summary>
        private int _statusVersion = -1;

        /// <summary>按 FEN 创建对局（默认初始局面），并记录初始局面键。</summary>
        public Game(string fen = RulesTypes.START_FEN)
        {
            _current = BoardTools.ParseFen(fen);
            _keys.Add(BoardTools.BoardKey(_current));
        }

        /// <summary>从 FEN 创建对局实例。</summary>
        public static Game FromFen(string fen)
        {
            return new Game(fen);
        }

        /// <summary>当前局面对象。</summary>
        public Position Position
        {
            get
            {
                return _current;
            }
        }

        /// <summary>当前局面的 FEN 文本。</summary>
        public string Fen
        {
            get
            {
                return BoardTools.ToFen(_current);
            }
        }

        /// <summary>当前轮到行棋的一方。</summary>
        public Side Turn
        {
            get
            {
                return _current.Turn;
            }
        }

        /// <summary>当前棋盘数组的克隆（外部修改不影响内部状态）。</summary>
        public Piece?[,] Board
        {
            get
            {
                return BoardUtil.CloneBoard(_current.Board);
            }
        }

        /// <summary>只读的着法历史列表。</summary>
        public IReadOnlyList<MoveRecord> History
        {
            get
            {
                return _records;
            }
        }

        /// <summary>最近一步着法记录；尚无走子时为 null。</summary>
        public MoveRecord? LastMove
        {
            get
            {
                return _records.Count > 0 ? _records[_records.Count - 1] : null;
            }
        }

        /// <summary>生成当前行棋方的全部合法着法。</summary>
        public List<Move> LegalMoves()
        {
            return MoveGen.GenerateLegalMoves(_current);
        }

        /// <summary>生成指定格子棋子的全部合法着法。</summary>
        public List<Move> LegalMovesFrom(Square square)
        {
            return MoveGen.LegalMovesFrom(_current, square);
        }

        /// <summary>判断着法在当前局面是否合法。</summary>
        public bool IsLegal(Move move)
        {
            return MoveGen.IsLegalMove(_current, move);
        }

        /// <summary>判断指定方（默认当前行棋方）是否被将军。</summary>
        public bool IsCheck(Side? color = null)
        {
            return MoveGen.IsKingInCheck(_current, color ?? _current.Turn);
        }

        /// <summary>判断当前局面是否为将死终局。</summary>
        public bool Checkmate()
        {
            GameStatus status = Status();
            return status.Over && status.Reason == GameReason.Checkmate;
        }

        /// <summary>获取当前裁决状态（带版本缓存，避免重复生成着法）。</summary>
        public GameStatus Status()
        {
            if (_statusCache != null && _statusVersion == _version) return _statusCache;
            GameStatus status = ComputeStatus();
            _statusCache = status;
            _statusVersion = _version;
            return status;
        }

        /// <summary>计算裁决状态：认输优先，其次将死/困毙/子力/限着，最后处理重复局面与长将判负。</summary>
        private GameStatus ComputeStatus()
        {
            if (_resigned.HasValue)
            {
                return new GameStatus
                {
                    Over = true,
                    Result = _resigned.Value == Side.Red ? GameResult.Black : GameResult.Red,
                    Reason = GameReason.Resign,
                    InCheck = MoveGen.IsKingInCheck(_current, _current.Turn),
                    LegalMoves = 0,
                };
            }

            GameStatus baseStatus = Adjudicate.EvaluatePosition(_current);
            if (!baseStatus.Over && RepetitionCount() >= 3)
            {
                Side? perpetual = PerpetualCheckSide();
                if (perpetual.HasValue)
                {
                    return new GameStatus
                    {
                        Over = true,
                        Result = perpetual.Value == Side.Red ? GameResult.Black : GameResult.Red,
                        Reason = GameReason.PerpetualCheck,
                        InCheck = baseStatus.InCheck,
                        LegalMoves = baseStatus.LegalMoves,
                    };
                }
                return new GameStatus
                {
                    Over = true,
                    Result = GameResult.Draw,
                    Reason = GameReason.Repetition,
                    InCheck = baseStatus.InCheck,
                    LegalMoves = baseStatus.LegalMoves,
                };
            }
            return baseStatus;
        }

        /// <summary>统计当前局面键在历史中出现过的次数（含当前局面）。</summary>
        public int RepetitionCount()
        {
            string key = BoardTools.BoardKey(_current);
            return _keys.Count(candidate => candidate == key);
        }

        /// <summary>走一步合法着法：更新局面与历史、生成中文记谱与 FEN 快照，非法或终局时抛出 RulesError。</summary>
        public MoveRecord Move(Move move)
        {
            GameStatus status = Status();
            if (status.Over) throw new RulesError($"Game is over: {status.Reason}");
            if (!IsLegal(move)) throw new RulesError($"Illegal move: {RulesTypes.MoveToUcci(move)}", "ILLEGAL_MOVE");

            Position before = _current;
            Piece? piece = BoardUtil.PieceAt(before.Board, move.From);
            if (!piece.HasValue)
                throw new RulesError($"No piece at {move.From.File},{move.From.Rank}");
            Piece? captured = BoardUtil.PieceAt(before.Board, move.To);
            Position after = MoveGen.ApplyMove(before, move);
            bool check = MoveGen.IsKingInCheck(after, after.Turn);
            GameStatus nextStatus = Adjudicate.EvaluatePosition(after);
            string notation = Notation.MoveWithCheckSuffix(
                Notation.ToChineseNotation(before, move),
                check,
                nextStatus.Over && nextStatus.Reason == GameReason.Checkmate);

            MoveRecord record = new MoveRecord
            {
                Move = move,
                Ucci = RulesTypes.MoveToUcci(move),
                Piece = piece.Value,
                Captured = captured,
                FenBefore = BoardTools.ToFen(before),
                FenAfter = BoardTools.ToFen(after),
                Check = check,
                Notation = notation,
            };

            _records.Add(record);
            _current = after;
            _keys.Add(BoardTools.BoardKey(after));
            _version += 1;
            return record;
        }

        /// <summary>解析 UCCI 文本并走子；非法格式或非法着法抛出 RulesError(ILLEGAL_MOVE)。</summary>
        public MoveRecord MoveUcci(string text)
        {
            Move? move = MoveGen.MoveFromText(_current, text);
            if (!move.HasValue) throw new RulesError($"Illegal or malformed UCCI move: {text}", "ILLEGAL_MOVE");
            return Move(move.Value);
        }

        /// <summary>撤销最后一步着法并恢复走子前局面；无棋可悔时返回 null。</summary>
        public MoveRecord? Undo()
        {
            if (_records.Count == 0) return null;
            MoveRecord record = _records[_records.Count - 1];
            _records.RemoveAt(_records.Count - 1);
            _keys.RemoveAt(_keys.Count - 1);
            _current = BoardTools.ParseFen(record.FenBefore);
            _resigned = null;
            _version += 1;
            return record;
        }

        /// <summary>指定阵营认输，立即结束对局。</summary>
        public void Resign(Side color)
        {
            _resigned = color;
            _version += 1;
        }

        /// <summary>克隆当前对局（重放全部历史着法得到独立实例）。</summary>
        public Game Clone()
        {
            Game game = new Game(Fen);
            foreach (MoveRecord record in _records) game.Move(record.Move);
            return game;
        }

        /// <summary>检测最近 12 步内是否只有一方持续将军，返回长将方；无法判定返回 null。</summary>
        private Side? PerpetualCheckSide()
        {
            List<MoveRecord> recent = _records.Skip(System.Math.Max(0, _records.Count - 12)).ToList();
            List<MoveRecord> redMoves = recent.Where(r => r.Piece.Side == Side.Red).ToList();
            List<MoveRecord> blackMoves = recent.Where(r => r.Piece.Side == Side.Black).ToList();
            bool redAlwaysChecks = redMoves.Count >= 2 && redMoves.All(r => r.Check);
            bool blackAlwaysChecks = blackMoves.Count >= 2 && blackMoves.All(r => r.Check);
            if (redAlwaysChecks && !blackAlwaysChecks) return Side.Red;
            if (blackAlwaysChecks && !redAlwaysChecks) return Side.Black;
            return null;
        }
    }
}
