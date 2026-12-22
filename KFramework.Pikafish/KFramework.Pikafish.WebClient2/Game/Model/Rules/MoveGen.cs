using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2.Game.Model
{
    /// <summary>
    /// 着法生成与合法性判定（移植自 pikafish-js/packages/rules/src/movegen.ts）。
    /// 覆盖飞将、九宫、塞象眼、蹩马腿、炮隔山打、过河兵横走。
    /// </summary>
    public static class MoveGen
    {
        private static readonly (int DF, int DR)[] Orthogonal =
        {
            (1, 0), (-1, 0), (0, 1), (0, -1),
        };

        private static readonly (int DF, int DR)[] Diagonal =
        {
            (1, 1), (1, -1), (-1, 1), (-1, -1),
        };

        private static readonly (int DF, int DR, int LF, int LR)[] Knight =
        {
            (1, 2, 0, 1), (-1, 2, 0, 1), (1, -2, 0, -1), (-1, -2, 0, -1),
            (2, 1, 1, 0), (2, -1, 1, 0), (-2, 1, -1, 0), (-2, -1, -1, 0),
        };

        private static void AddMove(Piece?[,] board, List<Move> moves, Square from, Piece piece, int file, int rank)
        {
            Square to = new Square(file, rank);
            if (!RulesTypes.InBounds(to)) return;
            Piece? target = BoardUtil.PieceAt(board, to);
            if (target.HasValue && target.Value.Side == piece.Side) return;
            moves.Add(new Move(from, to));
        }

        private static bool InPalace(Square square, Side color)
        {
            bool fileOk = square.File >= 3 && square.File <= 5;
            bool rankOk = color == Side.Red
                ? square.Rank >= 0 && square.Rank <= 2
                : square.Rank >= 7 && square.Rank <= 9;
            return fileOk && rankOk;
        }

        private static bool CrossedRiver(Square square, Side color)
        {
            return color == Side.Red ? square.Rank >= 5 : square.Rank <= 4;
        }

        public static List<Move> PseudoMovesFrom(Piece?[,] board, Square from)
        {
            List<Move> moves = new List<Move>();
            Piece? pieceValue = BoardUtil.PieceAt(board, from);
            if (!pieceValue.HasValue) return moves;
            Piece piece = pieceValue.Value;
            int forward = piece.Side == Side.Red ? 1 : -1;

            switch (piece.Type)
            {
                case PieceType.King:
                {
                    foreach (var (df, dr) in Orthogonal)
                    {
                        Square to = new Square(from.File + df, from.Rank + dr);
                        if (InPalace(to, piece.Side)) AddMove(board, moves, from, piece, to.File, to.Rank);
                    }
                    // 飞将：同列无子时可吃对方将帅。
                    foreach (int dr in new[] { 1, -1 })
                    {
                        for (int rank = from.Rank + dr; rank >= 0 && rank <= 9; rank += dr)
                        {
                            Piece? target = BoardUtil.PieceAt(board, new Square(from.File, rank));
                            if (!target.HasValue) continue;
                            if (target.Value.Type == PieceType.King && target.Value.Side != piece.Side)
                            {
                                moves.Add(new Move(from, new Square(from.File, rank)));
                            }
                            break;
                        }
                    }
                    break;
                }
                case PieceType.Advisor:
                {
                    foreach (var (df, dr) in Diagonal)
                    {
                        Square to = new Square(from.File + df, from.Rank + dr);
                        if (InPalace(to, piece.Side)) AddMove(board, moves, from, piece, to.File, to.Rank);
                    }
                    break;
                }
                case PieceType.Bishop:
                {
                    foreach (var (df, dr) in Diagonal)
                    {
                        Square to = new Square(from.File + df * 2, from.Rank + dr * 2);
                        if (!RulesTypes.InBounds(to)) continue;
                        if (piece.Side == Side.Red ? to.Rank > 4 : to.Rank < 5) continue;
                        Square eye = new Square(from.File + df, from.Rank + dr);
                        if (BoardUtil.PieceAt(board, eye).HasValue) continue;
                        AddMove(board, moves, from, piece, to.File, to.Rank);
                    }
                    break;
                }
                case PieceType.Knight:
                {
                    foreach (var (df, dr, lf, lr) in Knight)
                    {
                        Square leg = new Square(from.File + lf, from.Rank + lr);
                        if (BoardUtil.PieceAt(board, leg).HasValue) continue;
                        AddMove(board, moves, from, piece, from.File + df, from.Rank + dr);
                    }
                    break;
                }
                case PieceType.Rook:
                {
                    foreach (var (df, dr) in Orthogonal)
                    {
                        for (int step = 1; step < 10; step++)
                        {
                            Square to = new Square(from.File + df * step, from.Rank + dr * step);
                            if (!RulesTypes.InBounds(to)) break;
                            Piece? target = BoardUtil.PieceAt(board, to);
                            if (!target.HasValue)
                            {
                                moves.Add(new Move(from, to));
                                continue;
                            }
                            if (target.Value.Side != piece.Side) moves.Add(new Move(from, to));
                            break;
                        }
                    }
                    break;
                }
                case PieceType.Cannon:
                {
                    foreach (var (df, dr) in Orthogonal)
                    {
                        bool screen = false;
                        for (int step = 1; step < 10; step++)
                        {
                            Square to = new Square(from.File + df * step, from.Rank + dr * step);
                            if (!RulesTypes.InBounds(to)) break;
                            Piece? target = BoardUtil.PieceAt(board, to);
                            if (!screen)
                            {
                                if (!target.HasValue)
                                {
                                    moves.Add(new Move(from, to));
                                }
                                else
                                {
                                    screen = true;
                                }
                                continue;
                            }
                            if (target.HasValue)
                            {
                                if (target.Value.Side != piece.Side) moves.Add(new Move(from, to));
                                break;
                            }
                        }
                    }
                    break;
                }
                case PieceType.Pawn:
                {
                    AddMove(board, moves, from, piece, from.File, from.Rank + forward);
                    if (CrossedRiver(from, piece.Side))
                    {
                        AddMove(board, moves, from, piece, from.File + 1, from.Rank);
                        AddMove(board, moves, from, piece, from.File - 1, from.Rank);
                    }
                    break;
                }
            }
            return moves;
        }

        public static List<Move> GeneratePseudoMoves(Position position)
        {
            List<Move> moves = new List<Move>();
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = position.Board[rank, file];
                    if (piece.HasValue && piece.Value.Side == position.Turn)
                    {
                        moves.AddRange(PseudoMovesFrom(position.Board, new Square(file, rank)));
                    }
                }
            }
            return moves;
        }

        public static bool KingsFacing(Piece?[,] board)
        {
            Square? red = BoardTools.FindKing(board, Side.Red);
            Square? black = BoardTools.FindKing(board, Side.Black);
            if (!red.HasValue || !black.HasValue || red.Value.File != black.Value.File) return false;
            int from = System.Math.Min(red.Value.Rank, black.Value.Rank) + 1;
            int to = System.Math.Max(red.Value.Rank, black.Value.Rank);
            for (int rank = from; rank < to; rank++)
            {
                if (BoardUtil.PieceAt(board, new Square(red.Value.File, rank)).HasValue) return false;
            }
            return true;
        }

        public static bool IsAttacked(Piece?[,] board, Square target, Side byColor)
        {
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = board[rank, file];
                    if (!piece.HasValue || piece.Value.Side != byColor) continue;
                    List<Move> attacks = PseudoMovesFrom(board, new Square(file, rank));
                    foreach (Move move in attacks)
                    {
                        if (move.To.File == target.File && move.To.Rank == target.Rank) return true;
                    }
                }
            }
            return false;
        }

        public static bool IsKingInCheck(Position position, Side color)
        {
            Square? king = BoardTools.FindKing(position.Board, color);
            if (!king.HasValue) return true;
            if (KingsFacing(position.Board)) return true;
            return IsAttacked(position.Board, king.Value, RulesTypes.Opposite(color));
        }

        public static Position ApplyMove(Position position, Move move)
        {
            Piece? piece = BoardUtil.PieceAt(position.Board, move.From);
            if (!piece.HasValue)
                throw new RulesError($"No piece at {move.From.File},{move.From.Rank}");
            Piece? target = BoardUtil.PieceAt(position.Board, move.To);
            if (target.HasValue && target.Value.Side == piece.Value.Side)
                throw new RulesError("Cannot capture own piece");

            Piece?[,] board = BoardUtil.CloneBoard(position.Board);
            BoardUtil.SetPiece(board, move.From, null);
            BoardUtil.SetPiece(board, move.To, piece);

            return new Position(
                board,
                RulesTypes.Opposite(position.Turn),
                piece.Value.Type == PieceType.Pawn || target.HasValue ? 0 : position.Halfmove + 1,
                position.Turn == Side.Black ? position.Fullmove + 1 : position.Fullmove);
        }

        public static bool IsPseudoLegalMove(Position position, Move move)
        {
            Piece? piece = BoardUtil.PieceAt(position.Board, move.From);
            if (!piece.HasValue || piece.Value.Side != position.Turn) return false;
            List<Move> candidates = PseudoMovesFrom(position.Board, move.From);
            foreach (Move candidate in candidates)
            {
                if (candidate.To.File == move.To.File && candidate.To.Rank == move.To.Rank) return true;
            }
            return false;
        }

        public static bool IsLegalMove(Position position, Move move)
        {
            if (!IsPseudoLegalMove(position, move)) return false;
            Position next = ApplyMove(position, move);
            return !IsKingInCheck(next, position.Turn);
        }

        public static List<Move> GenerateLegalMoves(Position position)
        {
            List<Move> result = new List<Move>();
            foreach (Move move in GeneratePseudoMoves(position))
            {
                Position next = ApplyMove(position, move);
                if (!IsKingInCheck(next, position.Turn)) result.Add(move);
            }
            return result;
        }

        public static List<Move> LegalMovesFrom(Position position, Square from)
        {
            List<Move> result = new List<Move>();
            foreach (Move move in GenerateLegalMoves(position))
            {
                if (move.From.File == from.File && move.From.Rank == from.Rank) result.Add(move);
            }
            return result;
        }

        public static string MoveText(Move move)
        {
            return RulesTypes.MoveToUcci(move);
        }

        public static Move? MoveFromText(Position position, string text)
        {
            Move? parsed = RulesTypes.ParseUcci(text);
            if (!parsed.HasValue) return null;
            return IsLegalMove(position, parsed.Value) ? parsed : null;
        }
    }
}
