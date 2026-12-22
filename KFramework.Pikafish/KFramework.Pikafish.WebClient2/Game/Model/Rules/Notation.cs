using System.Collections.Generic;

namespace KFramework.Pikafish.WebClient2.Game.Model
{
    /// <summary>
    /// 中文记谱（移植自 pikafish-js/packages/rules/src/notation.ts）。
    /// 红方从右向左用汉字数字，黑方用阿拉伯数字；同线多子用前/后/中区分。
    /// </summary>
    public static class Notation
    {
        private static readonly string[] Numerals = { "一", "二", "三", "四", "五", "六", "七", "八", "九" };

        private static string Numeral(int value)
        {
            return value >= 1 && value <= 9 ? Numerals[value - 1] : value.ToString();
        }

        private static int FileNumber(Side color, int file)
        {
            return color == Side.Red ? 9 - file : file + 1;
        }

        private static List<Square> SameFilePieces(Position position, Square from, Piece piece)
        {
            List<Square> squares = new List<Square>();
            for (int rank = 0; rank < 10; rank++)
            {
                Piece? candidate = BoardUtil.PieceAt(position.Board, new Square(from.File, rank));
                if (candidate.HasValue && candidate.Value.Side == piece.Side && candidate.Value.Type == piece.Type)
                {
                    squares.Add(new Square(from.File, rank));
                }
            }
            squares.Sort((a, b) => piece.Side == Side.Red ? b.Rank.CompareTo(a.Rank) : a.Rank.CompareTo(b.Rank));
            return squares;
        }

        private static string OriginLabel(Position position, Square from, Piece piece)
        {
            List<Square> sameFile = SameFilePieces(position, from, piece);
            if (sameFile.Count <= 1)
            {
                return RulesTypes.PieceName(piece) + Numeral(FileNumber(piece.Side, from.File));
            }

            int index = sameFile.FindIndex(s => s.Rank == from.Rank && s.File == from.File);
            if (sameFile.Count == 2) return (index == 0 ? "前" : "后") + RulesTypes.PieceName(piece);
            if (sameFile.Count == 3)
            {
                string prefix = index == 0 ? "前" : index == 1 ? "中" : "后";
                return prefix + RulesTypes.PieceName(piece);
            }
            string label = index == 0 ? "前" : index == sameFile.Count - 1 ? "后" : Numeral(index + 1);
            return label + RulesTypes.PieceName(piece);
        }

        public static string ToChineseNotation(Position position, Move move)
        {
            Piece? pieceValue = BoardUtil.PieceAt(position.Board, move.From);
            if (!pieceValue.HasValue) return string.Empty;
            Piece piece = pieceValue.Value;

            string origin = OriginLabel(position, move.From, piece);
            int destFile = FileNumber(piece.Side, move.To.File);

            if (move.To.Rank == move.From.Rank)
            {
                return origin + "平" + Numeral(destFile);
            }

            bool forward = piece.Side == Side.Red
                ? move.To.Rank > move.From.Rank
                : move.To.Rank < move.From.Rank;
            string action = forward ? "进" : "退";

            // 仕/相/马记目标路数，其余记进退步数。
            if (piece.Type == PieceType.Advisor || piece.Type == PieceType.Bishop || piece.Type == PieceType.Knight)
            {
                return origin + action + Numeral(destFile);
            }

            int distance = System.Math.Abs(move.To.Rank - move.From.Rank);
            return origin + action + Numeral(distance != 0 ? distance : FileNumber(piece.Side, move.From.File));
        }

        public static string MoveWithCheckSuffix(string notation, bool check, bool mate)
        {
            if (mate) return notation + "#";
            if (check) return notation + "+";
            return notation;
        }
    }
}
