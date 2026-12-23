namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// 象棋规则层基础类型（移植自 pikafish-js/packages/rules/src/types.ts）。
    /// 坐标约定：Board[rank, file]，rank 0 是红方底线，rank 9 是黑方底线；file 0 对应 UCCI 'a'。
    /// FEN 第一段从 rank 9 开始写，与 UCCI 一致。颜色枚举命名为 Side，避免与 KFramework.MonoGame.Side 冲突。
    /// </summary>
    /// <summary>哪一方行棋/所属：Red 红方（FEN 大写），Black 黑方（FEN 小写）。</summary>
    public enum Side
    {
        Red = 'w',
        Black = 'b',
    }

    /// <summary>棋子类型；字符值与 FEN 记谱一致（红黑共用类型，汉字由 Side 区分）。</summary>
    public enum PieceType
    {
        /// <summary>帅 / 将：红帅、黑将，只能在九宫内直走一格，被将死即告负。</summary>
        King = 'k',
        /// <summary>仕 / 士：红仕、黑士，只能在九宫内斜走一格。</summary>
        Advisor = 'a',
        /// <summary>相 / 象：红相、黑象，走“田”字，被塞象眼则不可走，且不能过河。</summary>
        Bishop = 'b',
        /// <summary>马：走“日”字，被蹩马腿则不可走。</summary>
        Knight = 'n',
        /// <summary>车：横竖直行任意格，不能越子。</summary>
        Rook = 'r',
        /// <summary>炮：不吃子时走法同车，吃子时必须隔且仅隔一子（隔山打）。</summary>
        Cannon = 'c',
        /// <summary>兵 / 卒：红兵、黑卒，过河前只能向前一格，过河后可向前或横走，永不后退。</summary>
        Pawn = 'p',
    }

    /// <summary>一枚棋子：所属方 + 棋子类型。</summary>
    public readonly record struct Piece(Side Side, PieceType Type);

    /// <summary>棋盘坐标：File 0~8（对应 a~i 列），Rank 0~9（0 为红方底线，9 为黑方底线）。</summary>
    public readonly record struct Square(int File, int Rank);

    /// <summary>一步着法：起点格与终点格。</summary>
    public readonly record struct Move(Square From, Square To);

    /// <summary>象棋局面快照：棋盘数组、行棋方与半回合/回合计数（不可变语义由调用方克隆保证）。</summary>
    public sealed class Position
    {
        /// <summary>10×9 棋盘数组，索引为 [rank, file]；null 表示空格。</summary>
        public Piece?[,] Board { get; set; }
        /// <summary>当前轮到行棋的一方。</summary>
        public Side Turn { get; set; }
        /// <summary>半回合计数（用于 60 回合自然限着裁决）。</summary>
        public int Halfmove { get; set; }
        /// <summary>回合数（红黑各走一步为 1 回合）。</summary>
        public int Fullmove { get; set; }

        /// <summary>按棋盘、行棋方与计数构造局面（直接引用传入的棋盘数组）。</summary>
        public Position(Piece?[,] board, Side turn, int halfmove, int fullmove)
        {
            Board = board;
            Turn = turn;
            Halfmove = halfmove;
            Fullmove = fullmove;
        }

        /// <summary>深拷贝局面（复制棋盘数组），用于搜索与试走着法，避免污染原局面。</summary>
        public Position Clone()
        {
            return new Position(BoardUtil.CloneBoard(Board), Turn, Halfmove, Fullmove);
        }
    }

    /// <summary>规则层异常：携带错误码，区分非法 FEN、非法着法等规则错误。</summary>
    public sealed class RulesError : Exception
    {
        /// <summary>错误码（默认 RULES_ERROR）。</summary>
        public string Code { get; }

        /// <summary>创建规则异常并指定错误码。</summary>
        public RulesError(string message, string code = "RULES_ERROR") : base(message)
        {
            Code = code;
        }
    }

    /// <summary>规则基础工具：坐标/着法字符串编解码、棋子命名与 FEN 标记转换。</summary>
    public static class RulesTypes
    {
        /// <summary>棋盘列对应的文件字母（UCCI 列坐标）。</summary>
        public const string Files = "abcdefghi";
        /// <summary>红方常量别名。</summary>
        public const Side RED = Side.Red;
        /// <summary>黑方常量别名。</summary>
        public const Side BLACK = Side.Black;
        /// <summary>象棋初始局面 FEN。</summary>
        public const string START_FEN = "rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C5C1/9/RNBAKABNR w - - 0 1";

        /// <summary>棋子类型到红/黑中文名称的映射表。</summary>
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

        /// <summary>获取对方阵营。</summary>
        public static Side Opposite(Side color)
        {
            return color == Side.Red ? Side.Black : Side.Red;
        }

        /// <summary>判断坐标是否在 9×10 棋盘范围内。</summary>
        public static bool InBounds(Square square)
        {
            return square.File >= 0 && square.File <= 8 && square.Rank >= 0 && square.Rank <= 9;
        }

        /// <summary>判断两个坐标是否为同一格。</summary>
        public static bool SameSquare(Square a, Square b)
        {
            return a.File == b.File && a.Rank == b.Rank;
        }

        /// <summary>把坐标转换为 UCCI 格名（如 e0）；列号越界返回 ?。</summary>
        public static string SquareName(Square square)
        {
            return square.File >= 0 && square.File < Files.Length
                ? $"{Files[square.File]}{square.Rank}"
                : "?";
        }

        /// <summary>解析 UCCI 格名（如 h2）；格式非法返回 null。</summary>
        public static Square? ParseSquare(string value)
        {
            if (value == null || value.Length != 2) return null;
            char fileChar = char.ToLowerInvariant(value[0]);
            char rankChar = value[1];
            int file = Files.IndexOf(fileChar);
            if (file < 0 || rankChar < '0' || rankChar > '9') return null;
            return new Square(file, rankChar - '0');
        }

        /// <summary>把着法转为 UCCI 字符串（起点+终点，如 h2e2）。</summary>
        public static string MoveToUcci(Move move)
        {
            return SquareName(move.From) + SquareName(move.To);
        }

        /// <summary>解析 UCCI 着法字符串；格式非法返回 null。</summary>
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

        /// <summary>判断棋子是否为红方棋子（空格返回 false）。</summary>
        public static bool IsRedPiece(Piece? piece)
        {
            return piece.HasValue && piece.Value.Side == Side.Red;
        }

        /// <summary>把棋子转为 FEN 字符（红方大写、黑方小写）。</summary>
        public static char PieceToFen(Piece piece)
        {
            return piece.Side == Side.Red
                ? char.ToUpperInvariant((char)piece.Type)
                : char.ToLowerInvariant((char)piece.Type);
        }

        /// <summary>获取棋子的中文名称（按红/黑区分帅将、仕士、相象、兵卒等）。</summary>
        public static string PieceName(Piece piece)
        {
            return piece.Side == Side.Red ? PieceNames[piece.Type].Red : PieceNames[piece.Type].Black;
        }

        /// <summary>按 FEN 字符解析棋子类型（大小写均可）；非法字符返回 null。</summary>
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
        /// <summary>创建 10×9 的空棋盘数组。</summary>
        public static Piece?[,] EmptyBoard()
        {
            return new Piece?[10, 9];
        }

        /// <summary>克隆棋盘数组（浅拷贝元素值，棋子为值类型）。</summary>
        public static Piece?[,] CloneBoard(Piece?[,] board)
        {
            return (Piece?[,])board.Clone();
        }

        /// <summary>读取指定格子的棋子；越界返回 null。</summary>
        public static Piece? PieceAt(Piece?[,] board, Square square)
        {
            if (!RulesTypes.InBounds(square)) return null;
            return board[square.Rank, square.File];
        }

        /// <summary>在指定格放置/清除棋子；越界抛出 RulesError。</summary>
        public static void SetPiece(Piece?[,] board, Square square, Piece? piece)
        {
            if (!RulesTypes.InBounds(square))
                throw new RulesError($"Square out of bounds: {square.File},{square.Rank}");
            board[square.Rank, square.File] = piece;
        }
    }
}
