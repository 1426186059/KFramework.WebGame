using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace KFramework.Pikafish.WebClient
{
    /// <summary>
    /// UCI 字符串编解码与校验（移植自 pikafish-js/packages/engine/src/uci.ts）。
    /// 非法 FEN / 着法必须在送入引擎前拦下，否则上游 C++ 会直接退出。
    /// </summary>
    public static class Uci
    {
        /// <summary>解析一行引擎 info 输出；非 info 行返回 null，无法识别的 token 忽略。</summary>
        public static AnalysisInfo? ParseInfoLine(string line)
        {
            string trimmed = (line ?? string.Empty).Trim();
            if (!trimmed.StartsWith("info", StringComparison.Ordinal)) return null;
            string[] tokens = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            AnalysisInfo info = new AnalysisInfo { Raw = trimmed };

            for (int index = 1; index < tokens.Length; index++)
            {
                string token = tokens[index];
                switch (token)
                {
                    case "depth": info.Depth = ToInt(Next(tokens, ref index)); break;
                    case "seldepth": info.Seldepth = ToInt(Next(tokens, ref index)); break;
                    case "multipv": info.Multipv = ToInt(Next(tokens, ref index)); break;
                    case "nodes": info.Nodes = ToInt(Next(tokens, ref index)); break;
                    case "nps": info.Nps = ToInt(Next(tokens, ref index)); break;
                    case "hashfull": info.Hashfull = ToInt(Next(tokens, ref index)); break;
                    case "tbhits": info.Tbhits = ToInt(Next(tokens, ref index)); break;
                    case "time": info.Time = ToInt(Next(tokens, ref index)); break;
                    case "currmove": info.Currmove = RulesTypes.ParseUcci(Next(tokens, ref index) ?? string.Empty); break;
                    case "currmovenumber": info.Currmovenumber = ToInt(Next(tokens, ref index)); break;
                    case "score":
                    {
                        string? type = Next(tokens, ref index);
                        string? valueToken = Next(tokens, ref index);
                        if ((type == "cp" || type == "mate")
                            && int.TryParse(valueToken, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                        {
                            string? boundToken = index + 1 < tokens.Length ? tokens[index + 1] : null;
                            ScoreBound? bound = boundToken == "lowerbound" ? ScoreBound.Lower
                                : boundToken == "upperbound" ? ScoreBound.Upper : null;
                            if (bound != null) index++;
                            info.Score = new ScoreInfo
                            {
                                Type = type == "mate" ? ScoreType.Mate : ScoreType.Cp,
                                Value = value,
                                Bound = bound,
                            };
                        }
                        break;
                    }
                    case "wdl":
                    {
                        int win = ToInt(Next(tokens, ref index));
                        int draw = ToInt(Next(tokens, ref index));
                        int loss = ToInt(Next(tokens, ref index));
                        info.Wdl = new[] { win, draw, loss };
                        break;
                    }
                    case "pv":
                    {
                        List<Move> pv = new List<Move>();
                        for (int i = index + 1; i < tokens.Length; i++)
                        {
                            Move? move = RulesTypes.ParseUcci(tokens[i]);
                            if (move.HasValue) pv.Add(move.Value);
                        }
                        info.Pv = pv;
                        index = tokens.Length;
                        break;
                    }
                    case "string":
                    {
                        StringBuilder sb = new StringBuilder();
                        for (int i = index + 1; i < tokens.Length; i++)
                        {
                            if (i > index + 1) sb.Append(' ');
                            sb.Append(tokens[i]);
                        }
                        info.String = sb.ToString();
                        index = tokens.Length;
                        break;
                    }
                }
            }
            return info;
        }

        /// <summary>解析引擎 bestmove 行，返回最佳着法与可选 ponder 着法；非法行返回 null。</summary>
        public static (Move Bestmove, Move? Ponder)? ParseBestmove(string line)
        {
            string[] tokens = (line ?? string.Empty).Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length < 2 || tokens[0] != "bestmove") return null;
            Move? bestmove = RulesTypes.ParseUcci(tokens[1]);
            if (!bestmove.HasValue) return null;
            Move? ponder = null;
            int ponderIndex = Array.IndexOf(tokens, "ponder");
            if (ponderIndex > 0 && ponderIndex + 1 < tokens.Length) ponder = RulesTypes.ParseUcci(tokens[ponderIndex + 1]);
            return (bestmove.Value, ponder);
        }

        /// <summary>校验 FEN 基本结构（10 行、每行 9 列、合法棋子与行棋方），非法时抛出 PikafishError(InvalidFen)。</summary>
        public static void ValidateFen(string fen)
        {
            string[] parts = (fen ?? string.Empty).Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2)
                throw new PikafishError("FEN must contain at least placement and side to move.", EngineErrorCode.InvalidFen);
            string[] ranks = parts[0].Split('/');
            if (ranks.Length != 10)
                throw new PikafishError("Xiangqi FEN must contain 10 ranks.", EngineErrorCode.InvalidFen);
            foreach (string rank in ranks)
            {
                int files = 0;
                foreach (char ch in rank)
                {
                    if (ch >= '1' && ch <= '9') files += ch - '0';
                    else if (RulesTypes.PieceTypeFromChar(ch).HasValue) files++;
                    else throw new PikafishError($"Invalid FEN piece: {ch}", EngineErrorCode.InvalidFen);
                }
                if (files != 9)
                    throw new PikafishError("Every FEN rank must contain 9 files.", EngineErrorCode.InvalidFen);
            }
            if (parts[1] != "w" && parts[1] != "b")
                throw new PikafishError("FEN side to move must be w or b.", EngineErrorCode.InvalidFen);
        }

        /// <summary>校验 UCCI 着法 DTO 的两个坐标都在棋盘范围内；非法时抛出 PikafishError(InvalidMove)。</summary>
        public static void ValidateMove(Move move)
        {
            if (!RulesTypes.InBounds(move.From) || !RulesTypes.InBounds(move.To))
                throw new PikafishError($"Invalid UCCI move: {RulesTypes.MoveToUcci(move)}", EngineErrorCode.InvalidMove);
        }

        /// <summary>校验 UCCI 着法是否为 4 字符合法坐标；非法时抛出 PikafishError(InvalidMove)。</summary>
        public static void ValidateMove(string move)
        {
            if (move == null || move.Length != 4
                || RulesTypes.ParseSquare(move.Substring(0, 2)) == null
                || RulesTypes.ParseSquare(move.Substring(2, 2)) == null)
            {
                throw new PikafishError($"Invalid UCCI move: {move}", EngineErrorCode.InvalidMove);
            }
        }

        /// <summary>构造引擎 position 命令；会先校验 FEN 与全部着法，避免非法输入导致 WASM 退出。</summary>
        public static string BuildPositionCommand(string fen, List<Move>? moves = null)
        {
            ValidateFen(fen);
            if (moves != null)
            {
                foreach (Move move in moves) ValidateMove(move);
            }
            StringBuilder sb = new StringBuilder("position fen ").Append(fen);
            if (moves != null && moves.Count > 0)
            {
                sb.Append(" moves ");
                for (int i = 0; i < moves.Count; i++)
                {
                    if (i > 0) sb.Append(' ');
                    sb.Append(RulesTypes.MoveToUcci(moves[i]));
                }
            }
            return sb.ToString();
        }

        /// <summary>根据搜索参数构造 go 命令（depth/movetime/nodes/searchmoves，无限制时默认 infinite）。</summary>
        public static string BuildGoCommand(GoParams parameters)
        {
            List<string> parts = new List<string> { "go" };
            if (parameters.Infinite) parts.Add("infinite");
            if (parameters.Depth.HasValue) parts.Add("depth");
            if (parameters.Depth.HasValue) parts.Add(Math.Max(1, parameters.Depth.Value).ToString(CultureInfo.InvariantCulture));
            if (parameters.Movetime.HasValue) parts.Add("movetime");
            if (parameters.Movetime.HasValue) parts.Add(Math.Max(1, parameters.Movetime.Value).ToString(CultureInfo.InvariantCulture));
            if (parameters.Nodes.HasValue) parts.Add("nodes");
            if (parameters.Nodes.HasValue) parts.Add(Math.Max(1, parameters.Nodes.Value).ToString(CultureInfo.InvariantCulture));
            // MultiPV 是 setoption，不是 go 参数，搜索前单独设置。
            if (parameters.SearchMoves != null && parameters.SearchMoves.Count > 0)
            {
                parts.Add("searchmoves");
                foreach (Move move in parameters.SearchMoves) parts.Add(RulesTypes.MoveToUcci(move));
            }
            if (parts.Count == 1) parts.Add("infinite");
            return string.Join(" ", parts);
        }

        /// <summary>构造 setoption 命令，并把 bool 转成 true/false；值含换行时抛出 InvalidOption。</summary>
        public static string FormatOption(string name, object value)
        {
            string normalized = value is bool b ? (b ? "true" : "false") : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            if (normalized.Contains('\r') || normalized.Contains('\n'))
                throw new PikafishError("Option values cannot contain newlines.", EngineErrorCode.InvalidOption);
            return $"setoption name {name} value {normalized}";
        }

        /// <summary>读取下一个 token，并按需推进索引（供 info 行顺序解析使用）。</summary>
        private static string? Next(string[] tokens, ref int index, bool advance = true)
        {
            string? value = index + 1 < tokens.Length ? tokens[index + 1] : null;
            if (advance) index++;
            return value;
        }

        /// <summary>把 token 解析为整数；解析失败返回 0。</summary>
        private static int ToInt(string? value)
        {
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 0;
        }
    }
}
