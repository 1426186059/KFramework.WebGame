using System.Text;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// FEN 解析/序列化与棋盘查询（移植自 pikafish-js/packages/rules/src/board.ts）。
    /// 类名用 BoardTools，避免与 Game.Board 属性重名。
    /// </summary>
    public static class BoardTools
    {
        /// <summary>创建 10×9 的空棋盘数组。</summary>
        public static Piece?[,] EmptyBoard()
        {
            return BoardUtil.EmptyBoard();
        }

        /// <summary>克隆棋盘数组。</summary>
        public static Piece?[,] CloneBoard(Piece?[,] board)
        {
            return BoardUtil.CloneBoard(board);
        }

        /// <summary>读取指定格子的棋子；越界返回 null。</summary>
        public static Piece? PieceAt(Piece?[,] board, Square square)
        {
            return BoardUtil.PieceAt(board, square);
        }

        /// <summary>在指定格放置/清除棋子；越界抛出 RulesError。</summary>
        public static void SetPiece(Piece?[,] board, Square square, Piece? piece)
        {
            BoardUtil.SetPiece(board, square, piece);
        }

        /// <summary>在棋盘上查找指定阵营将/帅所在坐标；不存在返回 null。</summary>
        public static Square? FindKing(Piece?[,] board, Side color)
        {
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = board[rank, file];
                    if (piece.HasValue && piece.Value.Side == color && piece.Value.Type == PieceType.King)
                    {
                        return new Square(file, rank);
                    }
                }
            }
            return null;
        }

        /// <summary>解析象棋 FEN 为局面对象；格式非法时抛出带 FEN_INVALID 错误码的 RulesError。</summary>
        public static Position ParseFen(string fen)
        {
            string[] parts = (fen ?? string.Empty).Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 4) throw new RulesError("FEN must contain at least 4 fields", "FEN_INVALID");
            string placement = parts[0];
            string side = parts[1];
            string halfmoveText = parts.Length >= 5 ? parts[4] : string.Empty;
            string fullmoveText = parts.Length >= 6 ? parts[5] : string.Empty;

            string[] rows = placement.Split('/');
            if (rows.Length != 10) throw new RulesError("Xiangqi FEN must have 10 ranks", "FEN_INVALID");

            Piece?[,] board = EmptyBoard();
            for (int displayRank = 0; displayRank < 10; displayRank++)
            {
                string row = rows[displayRank];
                int rank = 9 - displayRank;
                int file = 0;
                foreach (char ch in row)
                {
                    if (ch >= '1' && ch <= '9')
                    {
                        file += ch - '0';
                        continue;
                    }
                    PieceType? type = RulesTypes.PieceTypeFromChar(ch);
                    if (!type.HasValue) throw new RulesError($"Invalid FEN piece: {ch}", "FEN_INVALID");
                    if (file > 8) throw new RulesError("FEN rank has more than 9 files", "FEN_INVALID");
                    Side color = char.IsUpper(ch) ? Side.Red : Side.Black;
                    SetPiece(board, new Square(file, rank), new Piece(color, type.Value));
                    file++;
                }
                if (file != 9)
                    throw new RulesError($"FEN rank {displayRank + 1} does not contain 9 files", "FEN_INVALID");
            }

            if (side != "w" && side != "W" && side != "b" && side != "B" && side != "r" && side != "R")
                throw new RulesError($"Invalid FEN side to move: {side}", "FEN_INVALID");
            Side turn = side == "b" || side == "B" ? Side.Black : Side.Red;

            if (!FindKing(board, Side.Red).HasValue || !FindKing(board, Side.Black).HasValue)
                throw new RulesError("FEN must contain exactly one king per side", "FEN_INVALID");

            int halfmove = 0;
            if (!string.IsNullOrEmpty(halfmoveText))
            {
                if (!int.TryParse(halfmoveText, out halfmove) || halfmove < 0)
                    throw new RulesError("FEN halfmove clock must be a non-negative integer", "FEN_INVALID");
            }
            int fullmove = 1;
            if (!string.IsNullOrEmpty(fullmoveText))
            {
                if (!int.TryParse(fullmoveText, out fullmove) || fullmove < 1)
                    throw new RulesError("FEN fullmove number must be a positive integer", "FEN_INVALID");
            }

            return new Position(board, turn, halfmove, fullmove);
        }

        /// <summary>把局面序列化为标准象棋 FEN 字符串。</summary>
        public static string ToFen(Position position)
        {
            StringBuilder sb = new StringBuilder();
            for (int displayRank = 0; displayRank < 10; displayRank++)
            {
                int rank = 9 - displayRank;
                int empty = 0;
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = position.Board[rank, file];
                    if (!piece.HasValue)
                    {
                        empty++;
                        continue;
                    }
                    if (empty > 0)
                    {
                        sb.Append(empty);
                        empty = 0;
                    }
                    sb.Append(RulesTypes.PieceToFen(piece.Value));
                }
                if (empty > 0) sb.Append(empty);
                if (displayRank < 9) sb.Append('/');
            }
            sb.Append(' ').Append(position.Turn == Side.Red ? 'w' : 'b');
            sb.Append(" - - ").Append(position.Halfmove).Append(' ').Append(position.Fullmove);
            return sb.ToString();
        }

        /// <summary>返回初始局面（由 START_FEN 解析得到）。</summary>
        public static Position StartPosition()
        {
            return ParseFen(RulesTypes.START_FEN);
        }

        /// <summary>生成仅包含棋子摆放与行棋方的局面键，用于重复局面计数。</summary>
        public static string BoardKey(Position position)
        {
            StringBuilder sb = new StringBuilder();
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = position.Board[rank, file];
                    sb.Append(piece.HasValue ? RulesTypes.PieceToFen(piece.Value) : '.');
                }
                if (rank < 9) sb.Append('/');
            }
            sb.Append(' ').Append(position.Turn == Side.Red ? 'w' : 'b');
            return sb.ToString();
        }

        /// <summary>生成包含棋盘、行棋方与回合计数的完整局面键。</summary>
        public static string PositionKey(Position position)
        {
            return BoardKey(position) + " " + position.Halfmove + " " + position.Fullmove;
        }

        /// <summary>统计红黑双方各类型棋子的数量。</summary>
        public static Dictionary<Side, Dictionary<PieceType, int>> CountPieces(Piece?[,] board)
        {
            Dictionary<Side, Dictionary<PieceType, int>> counts = new Dictionary<Side, Dictionary<PieceType, int>>
            {
                { Side.Red, new Dictionary<PieceType, int>() },
                { Side.Black, new Dictionary<PieceType, int>() },
            };
            for (int rank = 0; rank < 10; rank++)
            {
                for (int file = 0; file < 9; file++)
                {
                    Piece? piece = board[rank, file];
                    if (!piece.HasValue) continue;
                    Dictionary<PieceType, int> side = counts[piece.Value.Side];
                    side.TryGetValue(piece.Value.Type, out int n);
                    side[piece.Value.Type] = n + 1;
                }
            }
            return counts;
        }
    }
}
