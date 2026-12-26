using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 着法生成与合法性判定（移植自 pikafish-js/packages/rules/src/movegen.ts）。
    /// 覆盖飞将、九宫、塞象眼、蹩马腿、炮隔山打、过河兵横走。
    /// </summary>
    public static class MoveGen
    {
        /// <summary>四个直线方向增量（上下左右），车/炮/将帅使用。</summary>
        private static readonly (int DF, int DR)[] Orthogonal =
        {
            (1, 0), (-1, 0), (0, 1), (0, -1),
        };

        /// <summary>四个斜线方向增量，仕/士与相/象使用。</summary>
        private static readonly (int DF, int DR)[] Diagonal =
        {
            (1, 1), (1, -1), (-1, 1), (-1, -1),
        };

        /// <summary>马的八个“日”字走法，同时带对应蹩马腿位置增量（LF/LR）。</summary>
        private static readonly (int DF, int DR, int LF, int LR)[] Knight =
        {
            (1, 2, 0, 1), (-1, 2, 0, 1), (1, -2, 0, -1), (-1, -2, 0, -1),
            (2, 1, 1, 0), (2, -1, 1, 0), (-2, 1, -1, 0), (-2, -1, -1, 0),
        };

        /// <summary>尝试向目标格添加着法：越界或目标为己方棋子则跳过。</summary>
        private static void AddMove(Piece?[,] board, List<Move> moves, Square from, Piece piece, int file, int rank)
        {
            Square to = new Square(file, rank);
            if (!RulesTypes.InBounds(to)) return;
            Piece? target = BoardUtil.PieceAt(board, to);
            if (target.HasValue && target.Value.Side == piece.Side) return;
            moves.Add(new Move(from, to));
        }

        /// <summary>判断坐标是否在指定阵营的九宫（3~5 列、红 0~2 行/黑 7~9 行）内。</summary>
        private static bool InPalace(Square square, Side color)
        {
            bool fileOk = square.File >= 3 && square.File <= 5;
            bool rankOk = color == Side.Red
                ? square.Rank >= 0 && square.Rank <= 2
                : square.Rank >= 7 && square.Rank <= 9;
            return fileOk && rankOk;
        }

        /// <summary>判断指定阵营的该格是否已过河（红方 rank>=5，黑方 rank<=4）。</summary>
        private static bool CrossedRiver(Square square, Side color)
        {
            return color == Side.Red ? square.Rank >= 5 : square.Rank <= 4;
        }

        /// <summary>生成指定棋子的全部伪合法着法（不检查走后己方是否被将军），覆盖各兵种走法规则。</summary>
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
                    // 将/帅：沿上下左右在九宫内走一步。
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
                    // 仕/士：沿四条斜线在九宫内走一步。
                    foreach (var (df, dr) in Diagonal)
                    {
                        Square to = new Square(from.File + df, from.Rank + dr);
                        if (InPalace(to, piece.Side)) AddMove(board, moves, from, piece, to.File, to.Rank);
                    }
                    break;
                }
                case PieceType.Bishop:
                {
                    // 相/象：沿四条斜线走“田”字（2×2），不得过河，且田字中心（象眼）须为空。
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
                    // 马：走“日”字，八个方向，起跳方向相邻的“马腿”格须为空。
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
                    // 车：沿上下左右直线滑行，遇首个棋子可吃（敌方）或停止（己方）。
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
                    // 炮：沿直线滑行；不吃子时需经过空格，吃子时须恰好隔一个棋子（炮架）且目标为敌方。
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
                    // 兵/卒：始终可向前走一步；过河后还可左右横走一步，不可后退。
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

        /// <summary>生成当前行棋方所有棋子的伪合法着法。</summary>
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

        /// <summary>判断双方将帅是否同列且中间无子（“将帅照面”非法局面）。</summary>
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

        /// <summary>判断目标格是否被指定阵营的任意棋子攻击（用伪合法着法覆盖）。</summary>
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

        /// <summary>判断指定阵营的将/帅是否被将军（含将帅照面）。</summary>
        public static bool IsKingInCheck(Position position, Side color)
        {
            Square? king = BoardTools.FindKing(position.Board, color);
            if (!king.HasValue) return true;
            if (KingsFacing(position.Board)) return true;
            return IsAttacked(position.Board, king.Value, RulesTypes.Opposite(color));
        }

        /// <summary>执行着法并返回新局面的不可变拷贝：移动棋子、清除被吃子、翻转行棋方并更新计数。</summary>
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

        /// <summary>判断着法是否为当前行棋方的伪合法着法（不检查走后自将）。</summary>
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

        /// <summary>判断着法是否合法：先伪合法，再试走确认己方将帅不被将军。</summary>
        public static bool IsLegalMove(Position position, Move move)
        {
            if (!IsPseudoLegalMove(position, move)) return false;
            Position next = ApplyMove(position, move);
            return !IsKingInCheck(next, position.Turn);
        }

        /// <summary>生成当前行棋方的全部合法着法（过滤走后自将/照面）。</summary>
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

        /// <summary>生成指定格子棋子的全部合法着法。</summary>
        public static List<Move> LegalMovesFrom(Position position, Square from)
        {
            List<Move> result = new List<Move>();
            foreach (Move move in GenerateLegalMoves(position))
            {
                if (move.From.File == from.File && move.From.Rank == from.Rank) result.Add(move);
            }
            return result;
        }

        /// <summary>把着法转为 UCCI 文本。</summary>
        public static string MoveText(Move move)
        {
            return RulesTypes.MoveToUcci(move);
        }

        /// <summary>解析 UCCI 文本并校验为当前局面合法着法；非法返回 null。</summary>
        public static Move? MoveFromText(Position position, string text)
        {
            Move? parsed = RulesTypes.ParseUcci(text);
            if (!parsed.HasValue) return null;
            return IsLegalMove(position, parsed.Value) ? parsed : null;
        }
    }
}
