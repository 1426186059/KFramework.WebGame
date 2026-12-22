using System.Collections.Generic;
using System.Linq;

namespace KFramework.Pikafish.WebClient2.Game.Model
{
    /// <summary>
    /// 终局裁决与对局状态机（移植自 pikafish-js/packages/rules/src/adjudicate.ts）。
    /// 裁决优先级：认输 → 将死/困毙（困毙判负）→ 子力不足 → 120 半回合 → 三次重复/长将。
    /// </summary>
    public enum GameResult
    {
        Red,
        Black,
        Draw,
        None,
    }

    public enum GameReason
    {
        Checkmate,
        Stalemate,
        Repetition,
        PerpetualCheck,
        SixtyMove,
        Insufficient,
        Resign,
        Timeout,
        None,
    }

    public sealed class GameStatus
    {
        public bool Over { get; set; }
        public GameResult Result { get; set; }
        public GameReason Reason { get; set; }
        public bool InCheck { get; set; }
        public int LegalMoves { get; set; }
    }

    public sealed class MoveRecord
    {
        public Move Move { get; set; }
        public string Ucci { get; set; } = string.Empty;
        public Piece Piece { get; set; }
        public Piece? Captured { get; set; }
        public string FenBefore { get; set; } = string.Empty;
        public string FenAfter { get; set; } = string.Empty;
        public bool Check { get; set; }
        public string Notation { get; set; } = string.Empty;
    }

    public static class Adjudicate
    {
        public static bool InsufficientMaterial(Position position)
        {
            Dictionary<Side, Dictionary<PieceType, int>> counts = BoardTools.CountPieces(position.Board);
            foreach (Side color in new[] { Side.Red, Side.Black })
            {
                Dictionary<PieceType, int> c = counts[color];
                int Get(PieceType t) => c.TryGetValue(t, out int n) ? n : 0;
                if (Get(PieceType.Rook) > 0 || Get(PieceType.Knight) > 0
                    || Get(PieceType.Cannon) > 0 || Get(PieceType.Pawn) > 0)
                {
                    return false;
                }
            }
            return true;
        }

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

        public static GameStatus StatusForFen(string fen)
        {
            return EvaluatePosition(BoardTools.ParseFen(fen));
        }

        public static bool KingsFacingInFen(string fen)
        {
            return MoveGen.KingsFacing(BoardTools.ParseFen(fen).Board);
        }

        public static Square? KingSquare(string fen, Side color)
        {
            return BoardTools.FindKing(BoardTools.ParseFen(fen).Board, color);
        }
    }

    public sealed class Game
    {
        private Position _current;
        private readonly List<MoveRecord> _records = new List<MoveRecord>();
        private readonly List<string> _keys = new List<string>();
        private Side? _resigned;
        private int _version;
        private GameStatus? _statusCache;
        private int _statusVersion = -1;

        public Game(string fen = RulesTypes.START_FEN)
        {
            _current = BoardTools.ParseFen(fen);
            _keys.Add(BoardTools.BoardKey(_current));
        }

        public static Game FromFen(string fen)
        {
            return new Game(fen);
        }

        public Position Position => _current;

        public string Fen => BoardTools.ToFen(_current);

        public Side Turn => _current.Turn;

        public Piece?[,] Board => BoardUtil.CloneBoard(_current.Board);

        public IReadOnlyList<MoveRecord> History => _records;

        public MoveRecord? LastMove => _records.Count > 0 ? _records[_records.Count - 1] : null;

        public List<Move> LegalMoves()
        {
            return MoveGen.GenerateLegalMoves(_current);
        }

        public List<Move> LegalMovesFrom(Square square)
        {
            return MoveGen.LegalMovesFrom(_current, square);
        }

        public bool IsLegal(Move move)
        {
            return MoveGen.IsLegalMove(_current, move);
        }

        public bool IsCheck(Side? color = null)
        {
            return MoveGen.IsKingInCheck(_current, color ?? _current.Turn);
        }

        public bool Checkmate()
        {
            GameStatus status = Status();
            return status.Over && status.Reason == GameReason.Checkmate;
        }

        public GameStatus Status()
        {
            if (_statusCache != null && _statusVersion == _version) return _statusCache;
            GameStatus status = ComputeStatus();
            _statusCache = status;
            _statusVersion = _version;
            return status;
        }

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

        public int RepetitionCount()
        {
            string key = BoardTools.BoardKey(_current);
            return _keys.Count(candidate => candidate == key);
        }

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

        public MoveRecord MoveUcci(string text)
        {
            Move? move = MoveGen.MoveFromText(_current, text);
            if (!move.HasValue) throw new RulesError($"Illegal or malformed UCCI move: {text}", "ILLEGAL_MOVE");
            return Move(move.Value);
        }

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

        public void Resign(Side color)
        {
            _resigned = color;
            _version += 1;
        }

        public Game Clone()
        {
            Game game = new Game(Fen);
            foreach (MoveRecord record in _records) game.Move(record.Move);
            return game;
        }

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
