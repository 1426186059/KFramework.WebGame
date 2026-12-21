using System;
using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 象棋规则层基础类型（移植自 pikafish-js/packages/rules/src/types.ts）。
    /// 坐标约定：Board[rank, file]，rank 0 是红方底线，rank 9 是黑方底线；file 0 对应 UCCI 'a'。
    /// FEN 第一段从 rank 9 开始写，与 UCCI 一致。颜色枚举命名为 Side，避免与 KFramework.MonoGame.Side 冲突。
    /// </summary>
    public enum Side
    {
        Red = 'w',
        Black = 'b',
    }

    public enum PieceType
    {
        King = 'k',
        Advisor = 'a',
        Bishop = 'b',
        Knight = 'n',
        Rook = 'r',
        Cannon = 'c',
        Pawn = 'p',
    }

    public readonly record struct Piece(Side Side, PieceType Type);

    public readonly record struct Square(int File, int Rank);

    public readonly record struct Move(Square From, Square To);

    public sealed class Position
    {
        public Piece?[,] Board { get; set; }
        public Side Turn { get; set; }
        public int Halfmove { get; set; }
        public int Fullmove { get; set; }

        public Position(Piece?[,] board, Side turn, int halfmove, int fullmove)
        {
            Board = board;
            Turn = turn;
            Halfmove = halfmove;
            Fullmove = fullmove;
        }

        public Position Clone()
        {
            return new Position(BoardUtil.CloneBoard(Board), Turn, Halfmove, Fullmove);
        }
    }

    public sealed class RulesError : Exception
    {
        public string Code { get; }

        public RulesError(string message, string code = "RULES_ERROR") : base(message)
        {
            Code = code;
        }
    }

    public static class RulesTypes
    {
        public const string Files = "abcdefghi";
        public const Side RED = Side.Red;
        public const Side BLACK = Side.Black;
        public const string START_FEN = "rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C5C1/9/RNBAKABNR w - - 0 1";

        public static readonly Dictionary<PieceType, (string Red, string Black)> PieceNames =
            new Dictionary<PieceType, (string Red, string Black)>
            {
                { PieceType.King, ("帅", "将") },
                { PieceType.Advisor, ("仕", "士") },
                { PieceType.Bishop, ("相", "象") },
                { PieceType.Knight, ("马", "马") },
                { PieceType.Rook, ("车", "车") },
                { PieceType.Cannon, ("炮", "炮") },
                { PieceType.Pawn, ("兵", "卒") },
            };

        public static Side Opposite(Side color)
        {
            return color == Side.Red ? Side.Black : Side.Red;
        }

        public static bool InBounds(Square square)
        {
            return square.File >= 0 && square.File <= 8 && square.Rank >= 0 && square.Rank <= 9;
        }

        public static bool SameSquare(Square a, Square b)
        {
            return a.File == b.File && a.Rank == b.Rank;
        }

        public static string SquareName(Square square)
        {
            return square.File >= 0 && square.File < Files.Length
                ? $"{Files[square.File]}{square.Rank}"
                : "?";
        }

        public static Square? ParseSquare(string value)
        {
            if (value == null || value.Length != 2) return null;
            char fileChar = char.ToLowerInvariant(value[0]);
            char rankChar = value[1];
            int file = Files.IndexOf(fileChar);
            if (file < 0 || rankChar < '0' || rankChar > '9') return null;
            return new Square(file, rankChar - '0');
        }

        public static string MoveToUcci(Move move)
        {
            return SquareName(move.From) + SquareName(move.To);
        }

        public static Move? ParseUcci(string value)
        {
            if (value == null) return null;
            string text = value.Trim().ToLowerInvariant();
            if (text.Length != 4) return null;
            Square? from = ParseSquare(text.Substring(0, 2));
            Square? to = ParseSquare(text.Substring(2, 2));
            if (!from.HasValue || !to.HasValue) return null;
            return new Move(from.Value, to.Value);
        }

        public static bool IsRedPiece(Piece? piece)
        {
            return piece.HasValue && piece.Value.Side == Side.Red;
        }

        public static char PieceToFen(Piece piece)
        {
            return piece.Side == Side.Red
                ? char.ToUpperInvariant((char)piece.Type)
                : char.ToLowerInvariant((char)piece.Type);
        }

        public static string PieceName(Piece piece)
        {
            return piece.Side == Side.Red ? PieceNames[piece.Type].Red : PieceNames[piece.Type].Black;
        }

        public static PieceType? PieceTypeFromChar(char ch)
        {
            char lower = char.ToLowerInvariant(ch);
            if (lower == 'k' || lower == 'a' || lower == 'b' || lower == 'n'
                || lower == 'r' || lower == 'c' || lower == 'p')
            {
                return (PieceType)lower;
            }
            return null;
        }
    }

    /// <summary>棋盘数组工具，供 Position 与规则层复用。</summary>
    public static class BoardUtil
    {
        public static Piece?[,] EmptyBoard()
        {
            return new Piece?[10, 9];
        }

        public static Piece?[,] CloneBoard(Piece?[,] board)
        {
            return (Piece?[,])board.Clone();
        }

        public static Piece? PieceAt(Piece?[,] board, Square square)
        {
            if (!RulesTypes.InBounds(square)) return null;
            return board[square.Rank, square.File];
        }

        public static void SetPiece(Piece?[,] board, Square square, Piece? piece)
        {
            if (!RulesTypes.InBounds(square))
                throw new RulesError($"Square out of bounds: {square.File},{square.Rank}");
            board[square.Rank, square.File] = piece;
        }
    }
}
