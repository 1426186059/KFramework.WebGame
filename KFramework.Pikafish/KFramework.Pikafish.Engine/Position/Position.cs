// 移植自 Pikafish/src/position.h、position.cpp
// 完整实现棋盘表示、FEN 校验、增量 Zobrist、合法着法判定、将军/牵制位棋盘、
// 以及 NNUE 增量更新所需的 DirtyPiece / DirtyThreats 生成。
using System.Text;
using KFramework.Pikafish.Engine.Core;
using KFramework.Pikafish.Engine.NNUE.Features;
using File = KFramework.Pikafish.Engine.Core.File;

namespace KFramework.Pikafish.Engine.Board;

public sealed class StateInfo
{
    // 走子时继承的字段
    public ulong PawnKey;
    public ulong MinorPieceKey;
    public ulong[] NonPawnKey = new ulong[2];
    public int[] MajorMaterial = new int[2];
    public short[] Check10 = new short[2];
    public int Rule60;
    public ushort RepWindow;

    // 重新计算的字段
    public ulong Key;
    public Bitboard CheckersBB;
    public Bitboard[] BlockersForKing = new Bitboard[2];
    public Bitboard[] Pinners = new Bitboard[2];
    public Bitboard[] CheckSquares = new Bitboard[(int)PieceType.PieceTypeNb];
    public Bitboard[] Threats = new Bitboard[(int)PieceType.PieceTypeNb];
    public Piece CapturedPiece;
    public Move Move;
    public byte[] PiecePlacement = new byte[(int)Square.SquareNb / 2];

    public void CopyInheritedFrom(StateInfo other)
    {
        PawnKey = other.PawnKey;
        MinorPieceKey = other.MinorPieceKey;
        NonPawnKey[0] = other.NonPawnKey[0];
        NonPawnKey[1] = other.NonPawnKey[1];
        MajorMaterial[0] = other.MajorMaterial[0];
        MajorMaterial[1] = other.MajorMaterial[1];
        Check10[0] = other.Check10[0];
        Check10[1] = other.Check10[1];
        Rule60 = other.Rule60;
        RepWindow = other.RepWindow;
    }
}

public unsafe sealed partial class Position
{
    private const string PieceToChar = " RACPNBK racpnbk";
    private static readonly int[] MaxPieces = { 0, 2, 2, 2, 5, 2, 2 };

    public const string StartFen =
        "rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C5C1/9/RNBAKABNR w - - 0 1";

    private readonly Piece[] _board = new Piece[(int)Square.SquareNb];
    private readonly Bitboard[] _byTypeBB = new Bitboard[(int)PieceType.PieceTypeNb];
    private readonly Bitboard[] _byColorBB = new Bitboard[(int)Color.ColorNb];
    private readonly int[] _pieceCount = new int[(int)Piece.PieceNb];
    private readonly ulong[] _midEncoding = new ulong[(int)Color.ColorNb];
    private readonly byte[] _filter = new byte[1 << 14];
    private readonly StateInfo[] _stateInfos = new StateInfo[Values.MaxHist];

    private int _gamePly;
    private Color _sideToMove;
    private int _stateIdx;
    private StateInfo _st = null!;

    public Position()
    {
        for (int i = 0; i < _stateInfos.Length; ++i) _stateInfos[i] = new StateInfo();
        Set(StartFen);
    }

    public Color SideToMove => _sideToMove;
    public int GamePly => _gamePly;
    public StateInfo State => _st;
    public ReadOnlySpan<Piece> PieceArray => _board;
    public ulong MidEncoding(Color c) => _midEncoding[(byte)c];

    public Piece PieceOn(Square s) => _board[(byte)s];
    public bool Empty(Square s) => _board[(byte)s] == Piece.NoPiece;
    public Bitboard Pieces() => _byTypeBB[(int)PieceType.AllPieces];
    public Bitboard Pieces(Color c) => _byColorBB[(byte)c];
    public Bitboard Pieces(PieceType pt) => _byTypeBB[(int)pt];
    public Bitboard Pieces(PieceType pt1, PieceType pt2) => Pieces(pt1) | Pieces(pt2);
    public Bitboard Pieces(Color c, PieceType pt) => Pieces(c) & Pieces(pt);
    public Bitboard Pieces(Color c, PieceType pt1, PieceType pt2) => Pieces(c) & (Pieces(pt1) | Pieces(pt2));
    public Bitboard Checkers() => _st.CheckersBB;
    public Bitboard BlockersForKing(Color c) => _st.BlockersForKing[(byte)c];
    public Bitboard Pinners(Color c) => _st.Pinners[(byte)c];
    public Bitboard CheckSquares(PieceType pt) => _st.CheckSquares[(int)pt];
    public int Rule60Count() => _st.Rule60;
    public int RepWindow() => _st.RepWindow;
    public int MajorMaterial(Color c) => _st.MajorMaterial[(byte)c];
    public int MajorMaterial() => _st.MajorMaterial[0] + _st.MajorMaterial[1];
    public Piece CapturedPiece() => _st.CapturedPiece;
    public Piece MovedPiece(Move m) => _board[(byte)m.FromSquare()];

    public int Count(Piece pc) => _pieceCount[(byte)pc];
    public int Count(Color c, PieceType pt) => _pieceCount[(byte)SquareOps.MakePiece(c, pt)];
    public int Count(PieceType pt) => Count(Color.White, pt) + Count(Color.Black, pt);

    public Square KingSquare(Color c)
    {
        Bitboard bb = Pieces(PieceType.King);
        return c == Color.White
            ? (Square)System.Numerics.BitOperations.TrailingZeroCount(bb.Lo)
            : (Square)(64 + System.Numerics.BitOperations.TrailingZeroCount(bb.Hi));
    }

    public ulong Key()
    {
        ulong k = _st.Rule60 < 14 ? _st.Key
                                  : _st.Key ^ SquareOps.MakeKey((ulong)(_st.Rule60 - 14) / 8) << 1;
        return k ^ (_filter[_st.Key & 0x3FFF] != 0 ? SquareOps.MakeKey(14) << 1 : 0);
    }

    public ulong PawnKey() => _st.PawnKey ^ (byte)_sideToMove;
    public ulong MinorPieceKey() => _st.MinorPieceKey ^ (byte)_sideToMove;
    public ulong NonPawnKey(Color c) => _st.NonPawnKey[(byte)c] ^ (byte)_sideToMove;

    public Bitboard ThreatsBy(PieceType pt)
    {
        if (_st.Threats[(int)PieceType.AllPieces].IsZero)
            ComputeThreats();
        return _st.Threats[(int)pt];
    }

    public bool Capture(Move m) => !Empty(m.ToSquare());

    /// <summary>严格校验并设置 FEN，与 C++ Position::set 规则一致。</summary>
    public string? Set(string fenStr)
    {
        Array.Clear(_board);
        Array.Clear(_byTypeBB);
        Array.Clear(_byColorBB);
        Array.Clear(_pieceCount);
        Array.Clear(_midEncoding);
        Array.Clear(_filter);
        for (int i = 0; i < _stateInfos.Length; ++i)
        {
            _stateInfos[i].CheckersBB = default;
            Array.Clear(_stateInfos[i].BlockersForKing);
            Array.Clear(_stateInfos[i].Pinners);
            Array.Clear(_stateInfos[i].CheckSquares);
            Array.Clear(_stateInfos[i].Threats);
            _stateInfos[i].PiecePlacement = new byte[(int)Square.SquareNb / 2];
        }
        _stateIdx = 0;
        _st = _stateInfos[0];
        _midEncoding[0] = _midEncoding[1] = K6H4.BalanceEncoding;

        string[] parts = fenStr.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 4) return "Invalid FEN. Missing fields.";

        int numPieces = 0, file = (int)File.FileA, rank = (int)Rank.Rank9;
        foreach (char token in parts[0])
        {
            if (token >= '1' && token <= '9')
            {
                file += token - '0';
                if (file > (int)File.FileNb) return "Invalid FEN. Invalid file reached.";
            }
            else if (token == '/')
            {
                if (file != (int)File.FileNb) return "Invalid FEN. Trying to end rank when not at end of it.";
                --rank;
                file = (int)File.FileA;
                if (rank < (int)Rank.Rank0) return "Invalid FEN. Invalid rank reached.";
            }
            else
            {
                if (file >= (int)File.FileNb) return "Invalid FEN. Invalid file reached.";
                int idx = PieceToChar.IndexOf(token);
                if (idx <= 0) return $"Invalid FEN. Invalid piece: {token}";
                if (++numPieces > 32) return "Invalid FEN. More than 32 pieces on the board.";
                PutPiece((Piece)idx, SquareOps.MakeSquare((File)file, (Rank)rank));
                ++file;
            }
        }
        if (rank != (int)Rank.Rank0 || file != (int)File.FileNb)
            return "Invalid FEN. Board state encoding ended but cursor not at end.";
        if (Count(Color.White, PieceType.King) != 1 || Count(Color.Black, PieceType.King) != 1)
            return "Unsupported position. Incorrect number of kings.";

        string[] ptNames = { "", "rook", "advisor", "cannon", "pawn", "knight", "bishop", "king" };
        for (int c = 0; c < 2; ++c)
        {
            for (int pt = (int)PieceType.Rook; pt < (int)PieceType.King; ++pt)
                if (Pieces((Color)c, (PieceType)pt).PopCount() > MaxPieces[pt])
                    return $"Unsupported position. {(c == 0 ? "WHITE" : "BLACK")} has more than {MaxPieces[pt]} {ptNames[pt]}s.";
            foreach (PieceType pt in new[] { PieceType.Advisor, PieceType.Pawn, PieceType.Bishop, PieceType.King })
            {
                Bitboard valid = K6H4.ValidBB[(byte)SquareOps.MakePiece((Color)c, pt)];
                if (c == 0 && pt == PieceType.King)
                    valid = Bitboards.HalfBB[0] & Bitboards.Palace;
                if ((Pieces((Color)c, pt) & ~valid).NonZero)
                    return $"Unsupported position. {(c == 0 ? "WHITE" : "BLACK")} {ptNames[(int)pt]}(s) on invalid positions.";
            }
        }

        if (parts[1] != "w" && parts[1] != "b") return "Invalid FEN. Invalid side to move.";
        _sideToMove = parts[1] == "w" ? Color.White : Color.Black;

        if (!int.TryParse(parts[^2], out int rule60) || rule60 < 0 || rule60 > 119)
            return "Unsupported position. Rule60 counter out of range.";
        if (!int.TryParse(parts[^1], out int fullMove) || fullMove < 0 || fullMove > 100000)
            return "Unsupported position. Game ply out of range.";
        _st.Rule60 = rule60;
        _gamePly = Math.Max(2 * (fullMove - 1), 0) + (_sideToMove == Color.Black ? 1 : 0);

        SetState();
        if (CheckersTo(_sideToMove, KingSquare(_sideToMove.Flip())).NonZero)
            return "Unsupported position. King can be captured.";
        return null;
    }

    public string Fen()
    {
        var sb = new StringBuilder();
        for (int r = (int)Rank.Rank9; r >= 0; --r)
        {
            int emptyCnt = 0;
            for (int f = (int)File.FileA; f <= (int)File.FileI; ++f)
            {
                Square sq = SquareOps.MakeSquare((File)f, (Rank)r);
                if (Empty(sq)) { ++emptyCnt; continue; }
                if (emptyCnt > 0) { sb.Append(emptyCnt); emptyCnt = 0; }
                sb.Append(PieceToChar[(byte)PieceOn(sq)]);
            }
            if (emptyCnt > 0) sb.Append(emptyCnt);
            if (r > (int)Rank.Rank0) sb.Append('/');
        }
        sb.Append(_sideToMove == Color.White ? " w - - " : " b - - ");
        sb.Append(_st.Rule60).Append(' ').Append(1 + (_gamePly - (_sideToMove == Color.Black ? 1 : 0)) / 2);
        return sb.ToString();
    }

    public void PutPiece(Piece pc, Square s, DirtyThreats* dts = null)
    {
        _board[(byte)s] = pc;
        Bitboard bb = Bitboards.SquareBb(s);
        _byTypeBB[(int)PieceType.AllPieces] |= bb;
        _byTypeBB[(byte)pc.TypeOf()] |= bb;
        _byColorBB[(byte)pc.ColorOf()] |= bb;
        _pieceCount[(byte)pc]++;
        _pieceCount[(byte)SquareOps.MakePiece(pc.ColorOf(), PieceType.AllPieces)]++;
        _midEncoding[(byte)pc.ColorOf()] += K6H4.MidMirrorEncoding[(byte)pc, (byte)s];
        if (dts != null) UpdatePieceThreats(true, pc, s, true, dts);
    }

    public void RemovePiece(Square s, DirtyThreats* dts = null)
    {
        Piece pc = _board[(byte)s];
        if (dts != null) UpdatePieceThreats(false, pc, s, true, dts);
        Bitboard bb = Bitboards.SquareBb(s);
        _byTypeBB[(int)PieceType.AllPieces] ^= bb;
        _byTypeBB[(byte)pc.TypeOf()] ^= bb;
        _byColorBB[(byte)pc.ColorOf()] ^= bb;
        _board[(byte)s] = Piece.NoPiece;
        _pieceCount[(byte)pc]--;
        _pieceCount[(byte)SquareOps.MakePiece(pc.ColorOf(), PieceType.AllPieces)]--;
        _midEncoding[(byte)pc.ColorOf()] -= K6H4.MidMirrorEncoding[(byte)pc, (byte)s];
    }

    private void SwapPiece(Square s, Piece pc, DirtyThreats* dts)
    {
        Piece old = _board[(byte)s];
        RemovePiece(s);
        if (dts != null) UpdatePieceThreats(false, old, s, false, dts);
        PutPiece(pc, s);
        if (dts != null) UpdatePieceThreats(true, pc, s, false, dts);
    }

    private void MovePiece(Square from, Square to, DirtyThreats* dts)
    {
        Piece pc = _board[(byte)from];
        Bitboard fromTo = Bitboards.SquareBb(from) | Bitboards.SquareBb(to);
        if (dts != null) UpdatePieceThreats(false, pc, from, true, dts);
        _byTypeBB[(int)PieceType.AllPieces] ^= fromTo;
        _byTypeBB[(byte)pc.TypeOf()] ^= fromTo;
        _byColorBB[(byte)pc.ColorOf()] ^= fromTo;
        _board[(byte)from] = Piece.NoPiece;
        _board[(byte)to] = pc;
        _midEncoding[(byte)pc.ColorOf()] -= K6H4.MidMirrorEncoding[(byte)pc, (byte)from];
        _midEncoding[(byte)pc.ColorOf()] += K6H4.MidMirrorEncoding[(byte)pc, (byte)to];
        if (dts != null) UpdatePieceThreats(true, pc, to, true, dts);
    }

    private static byte[] PackPieces(ReadOnlySpan<Piece> arr)
    {
        var p = new byte[(int)Square.SquareNb / 2];
        for (int k = 0; k < p.Length; ++k)
            p[k] = (byte)((byte)arr[k] | ((byte)arr[k + (int)Square.SquareNb / 2] << 4));
        return p;
    }

    private void SetState()
    {
        _st.Key = (byte)_sideToMove;
        _st.MinorPieceKey = 0;
        _st.NonPawnKey[0] = _st.NonPawnKey[1] = 0;
        _st.PawnKey = 0;
        _st.MajorMaterial[0] = _st.MajorMaterial[1] = 0;
        _st.CheckersBB = CheckersTo(_sideToMove.Flip(), KingSquare(_sideToMove));
        _st.Move = Move.None;
        SetExtraBitboards();

        foreach (Square s in Pieces().Squares())
        {
            Piece pc = PieceOn(s);
            PieceType pt = pc.TypeOf();
            ulong z = Zobrist.Psq[(byte)pc, (byte)s];
            _st.Key ^= z;
            if (pt == PieceType.Pawn)
                _st.PawnKey ^= z;
            else
            {
                _st.NonPawnKey[(byte)pc.ColorOf()] ^= z;
                if (pt != PieceType.King && ((byte)pt & 1) != 0)
                {
                    _st.MajorMaterial[(byte)pc.ColorOf()] += Values.PieceValue[(byte)pc];
                    if (pt != PieceType.Rook)
                        _st.MinorPieceKey ^= z;
                }
            }
        }
        _st.PiecePlacement = PackPieces(_board);
    }

    private void SetExtraBitboards()
    {
        UpdateBlockers(Color.White);
        UpdateBlockers(Color.Black);

        Square ksq = KingSquare(_sideToMove.Flip());
        _st.CheckSquares[(int)PieceType.Pawn] = Attacks.AttacksBb(PieceType.PawnTo, ksq, _sideToMove);
        _st.CheckSquares[(int)PieceType.Knight] = Attacks.AttacksBb(PieceType.KnightTo, ksq, Pieces());
        _st.CheckSquares[(int)PieceType.Cannon] = Attacks.AttacksBb(PieceType.Cannon, ksq, Pieces());
        _st.CheckSquares[(int)PieceType.Rook] = Attacks.AttacksBb(PieceType.Rook, ksq, Pieces());
        _st.CheckSquares[(int)PieceType.King] = _st.CheckSquares[(int)PieceType.Advisor] =
            _st.CheckSquares[(int)PieceType.Bishop] = default;
        _st.Threats[(int)PieceType.AllPieces] = default;

        Bitboard hollowCannons = _st.CheckSquares[(int)PieceType.Rook] & Pieces(_sideToMove, PieceType.Cannon);
        if (hollowCannons.NonZero)
        {
            Bitboard hollowCannonDiscover = default;
            foreach (Square s in hollowCannons.Squares())
                hollowCannonDiscover |= Attacks.BetweenBb(s, ksq);
            for (int pt = (int)PieceType.Rook; pt < (int)PieceType.King; ++pt)
                _st.CheckSquares[pt] |= hollowCannonDiscover;
        }
    }

    private void ComputeThreats()
    {
        Bitboard occ = Pieces() ^ Pieces(_sideToMove, PieceType.King);
        Color them = _sideToMove.Flip();
        _st.Threats[(int)PieceType.Pawn] = XAttacksBy(PieceType.Pawn, them, occ);
        _st.Threats[(int)PieceType.Bishop] = XAttacksBy(PieceType.Bishop, them, occ);
        _st.Threats[(int)PieceType.Advisor] = XAttacksBy(PieceType.Advisor, them, occ);
        _st.Threats[(int)PieceType.Knight] = XAttacksBy(PieceType.Knight, them, occ);
        _st.Threats[(int)PieceType.Cannon] = XAttacksBy(PieceType.Cannon, them, occ);
        _st.Threats[(int)PieceType.Rook] = XAttacksBy(PieceType.Rook, them, occ);
        _st.Threats[(int)PieceType.King] = XAttacksBy(PieceType.King, them, occ);
        _st.Threats[(int)PieceType.AllPieces] =
            _st.Threats[(int)PieceType.Pawn] | _st.Threats[(int)PieceType.Bishop] |
            _st.Threats[(int)PieceType.Advisor] | _st.Threats[(int)PieceType.Knight] |
            _st.Threats[(int)PieceType.Cannon] | _st.Threats[(int)PieceType.Rook] |
            _st.Threats[(int)PieceType.King];
    }

    private void UpdateBlockers(Color c)
    {
        Square ksq = KingSquare(c);
        _st.BlockersForKing[(byte)c] = default;
        _st.Pinners[(byte)(c.Flip())] = default;

        Bitboard snipers = ((Attacks.AttacksBb(PieceType.Rook, ksq) &
                             (Pieces(PieceType.Rook) | Pieces(PieceType.Cannon) | Pieces(PieceType.King)))
                            | (Attacks.AttacksBb(PieceType.Knight, ksq) & Pieces(PieceType.Knight)))
                           & Pieces(c.Flip());
        Bitboard occupancy = Pieces() ^ (snipers & ~Pieces(PieceType.Cannon));
        foreach (Square sniperSq in snipers.Squares())
        {
            bool isCannon = PieceOn(sniperSq).TypeOf() == PieceType.Cannon;
            Bitboard b = Attacks.BetweenBb(ksq, sniperSq) &
                         (isCannon ? Pieces() ^ Bitboards.SquareBb(sniperSq) : occupancy);
            if (b.NonZero && ((!isCannon && !Bitboards.MoreThanOne(b)) || (isCannon && b.PopCount() == 2)))
            {
                _st.BlockersForKing[(byte)c] |= b;
                if ((b & Pieces(c)).NonZero) _st.Pinners[(byte)(c.Flip())] |= sniperSq;
            }
        }
    }

    public Bitboard AttackersTo(Square s) => AttackersTo(s, Pieces());

    public Bitboard AttackersTo(Square s, Bitboard occupied)
    {
        return (Attacks.AttacksBb(PieceType.PawnTo, s, Color.White) & Pieces(Color.White, PieceType.Pawn))
             | (Attacks.AttacksBb(PieceType.PawnTo, s, Color.Black) & Pieces(Color.Black, PieceType.Pawn))
             | (Attacks.AttacksBb(PieceType.KnightTo, s, occupied) & Pieces(PieceType.Knight))
             | (Attacks.AttacksBb(PieceType.Rook, s, occupied) & Pieces(PieceType.Rook))
             | (Attacks.AttacksBb(PieceType.Cannon, s, occupied) & Pieces(PieceType.Cannon))
             | (Attacks.AttacksBb(PieceType.Bishop, s, occupied) & Pieces(PieceType.Bishop))
             | (Attacks.AttacksBb(PieceType.Advisor, s) & Pieces(PieceType.Advisor))
             | (Attacks.AttacksBb(PieceType.King, s) & Pieces(PieceType.King));
    }

    public Bitboard CheckersTo(Color c, Square s) => CheckersTo(c, s, Pieces());

    public Bitboard CheckersTo(Color c, Square s, Bitboard occupied)
    {
        return ((Attacks.AttacksBb(PieceType.PawnTo, s, c) & Pieces(PieceType.Pawn))
                | (Attacks.AttacksBb(PieceType.KnightTo, s, occupied) & Pieces(PieceType.Knight))
                | (Attacks.AttacksBb(PieceType.Rook, s, occupied) & Pieces(PieceType.King, PieceType.Rook))
                | (Attacks.AttacksBb(PieceType.Cannon, s, occupied) & Pieces(PieceType.Cannon)))
             & Pieces(c);
    }

    public Bitboard XAttacksBy(PieceType pt, Color c, Bitboard occupied)
    {
        Bitboard threats = default;
        Bitboard attackers = Pieces(c, pt);
        foreach (Square s in attackers.Squares())
        {
            if (pt == PieceType.Pawn)
                threats |= Attacks.AttacksBb(PieceType.Pawn, s, c);
            else if (pt == PieceType.King)
                threats |= Attacks.AttacksBb(PieceType.King, s) |
                           (Attacks.AttacksBb(PieceType.Rook, s, occupied) & Bitboards.FileBb(s));
            else
                threats |= Attacks.AttacksBb(pt, s, occupied);
        }
        return threats;
    }

    public bool Legal(Move m)
    {
        if (!m.IsOk() || !m.FromSquare().IsOk() || !m.ToSquare().IsOk()) return false;
        Color us = _sideToMove;
        Square from = m.FromSquare(), to = m.ToSquare();
        Piece pc = MovedPiece(m);
        if (pc == Piece.NoPiece || pc.ColorOf() != us) return false;
        if (Pieces(us) & to) return false;

        if (pc.TypeOf() == PieceType.Pawn)
        {
            if (!(Attacks.AttacksBb(PieceType.Pawn, from, us) & to)) return false;
        }
        else if (pc.TypeOf() == PieceType.Cannon && !Capture(m))
        {
            if (!(Attacks.AttacksBb(PieceType.Rook, from, Pieces()) & to)) return false;
        }
        else if (!(Attacks.AttacksBb(pc.TypeOf(), from, Pieces()) & to))
            return false;

        Bitboard occupied = (Pieces() ^ Bitboards.SquareBb(from)) | Bitboards.SquareBb(to);
        if (PieceOn(from).TypeOf() == PieceType.King)
            return !(to & ThreatsBy(PieceType.AllPieces));
        if (!Checkers().NonZero && !(BlockersForKing(us) & from))
        {
            if (Capture(m) || !(Attacks.AttacksBb(PieceType.Rook, KingSquare(us)) & to))
                return true;
            return !(Attacks.AttacksBb(PieceType.Cannon, KingSquare(us), occupied) & Pieces(us.Flip(), PieceType.Cannon));
        }
        return !(CheckersTo(us.Flip(), KingSquare(us), occupied) & ~Bitboards.SquareBb(to));
    }

    public bool GivesCheck(Move m)
    {
        Square from = m.FromSquare(), to = m.ToSquare();
        Square ksq = KingSquare(_sideToMove.Flip());
        PieceType pt = MovedPiece(m).TypeOf();
        if (pt == PieceType.Cannon && (CheckSquares(PieceType.Rook) & from) &&
            Attacks.Aligned(from, to, ksq))
        {
            if (Capture(m) && (Attacks.RayPassBb(ksq, from) & to)) return true;
        }
        else if (CheckSquares(pt) & to)
            return true;

        if ((BlockersForKing(_sideToMove.Flip()) & from) &&
            (!Attacks.Aligned(from, to, ksq) || Capture(m)))
            return true;
        return false;
    }

    public void DoMove(Move m)
    {
        Dirties scratch = default;
        DoMove(m, GivesCheck(m), ref scratch);
    }

    public void DoMove(Move m, bool givesCheck, ref Dirties dirties)
    {
        _filter[_st.Key & 0x3FFF]++;
        StateInfo previousSt = _st;
        _stateIdx = (_stateIdx + 1) & (Values.MaxHist - 1);
        _st = _stateInfos[_stateIdx];
        _st.CopyInheritedFrom(previousSt);
        _st.Move = m;
        _st.CheckersBB = default;
        _st.Threats[(int)PieceType.AllPieces] = default;

        ulong k = previousSt.Key ^ Zobrist.Side;
        ++_gamePly;
        if (!givesCheck || ++_st.Check10[(byte)_sideToMove] <= 10)
        {
            if (_st.Check10[(byte)(_sideToMove.Flip())] > 10 && previousSt.CheckersBB.NonZero)
                ++_st.Check10[(byte)(_sideToMove.Flip())];
            else
                ++_st.Rule60;
        }
        _st.RepWindow = (ushort)Math.Min(_st.RepWindow + 1, Values.MaxHist - Values.MaxPly - 10 - 1);

        ref DirtyThreats dts = ref dirties.DirtyThreats;
        ref DirtyPiece dp = ref dirties.DirtyPiece;
        dts.Clear();

        Color us = _sideToMove, them = us.Flip();
        Square from = m.FromSquare(), to = m.ToSquare();
        Piece pc = PieceOn(from), captured = PieceOn(to);
        dp.Pc = pc;
        dp.From = from;
        dp.To = to;

        if (captured != Piece.NoPiece)
        {
            Square capsq = to;
            ulong z = Zobrist.Psq[(byte)captured, (byte)capsq];
            if (captured.TypeOf() == PieceType.Pawn)
                _st.PawnKey ^= z;
            else
            {
                _st.NonPawnKey[(byte)captured.ColorOf()] ^= z;
                if (((byte)captured.TypeOf() & 1) != 0)
                {
                    _st.MajorMaterial[(byte)captured.ColorOf()] -= Values.PieceValue[(byte)captured];
                    if (captured.TypeOf() != PieceType.Rook)
                        _st.MinorPieceKey ^= z;
                }
            }
            dp.RemovePc = captured;
            dp.RemoveSq = capsq;
            k ^= z;
            _st.Check10[0] = _st.Check10[1] = 0;
            _st.Rule60 = 0;
            _st.RepWindow = 0;
        }
        else
        {
            dp.RemoveSq = Square.SQ_NONE;
            dp.RemovePc = Piece.NoPiece;
        }

        ulong zFrom = Zobrist.Psq[(byte)pc, (byte)from];
        ulong zTo = Zobrist.Psq[(byte)pc, (byte)to];
        k ^= zFrom ^ zTo;
        _st.Key = k;

        if (pc.TypeOf() == PieceType.Pawn)
            _st.PawnKey ^= zFrom ^ zTo;
        else
        {
            _st.NonPawnKey[(byte)pc.ColorOf()] ^= zFrom ^ zTo;
            if (pc.TypeOf() == PieceType.Knight || pc.TypeOf() == PieceType.Cannon)
                _st.MinorPieceKey ^= zFrom ^ zTo;
        }

        _sideToMove = them;
        unsafe
        {
            fixed (DirtyThreats* p = &dts)
            {
                if (captured != Piece.NoPiece)
                {
                    RemovePiece(from, p);
                    SwapPiece(to, pc, p);
                }
                else
                    MovePiece(from, to, p);
            }
        }
        _st.CapturedPiece = captured;
        _st.CheckersBB = givesCheck ? CheckersTo(us, KingSquare(them)) : default;
        SetExtraBitboards();
        _st.PiecePlacement = PackPieces(_board);
    }

    public void UndoMove(Move m)
    {
        _sideToMove = _sideToMove.Flip();
        Square from = m.FromSquare(), to = m.ToSquare();
        MovePiece(to, from, null);
        if (_st.CapturedPiece != Piece.NoPiece)
            PutPiece(_st.CapturedPiece, to);
        _stateIdx = (_stateIdx - 1) & (Values.MaxHist - 1);
        _st = _stateInfos[_stateIdx];
        --_gamePly;
        _filter[_st.Key & 0x3FFF]--;
    }

    public void DoNullMove()
    {
        _filter[_st.Key & 0x3FFF]++;
        StateInfo previousSt = _st;
        _stateIdx = (_stateIdx + 1) & (Values.MaxHist - 1);
        _st = _stateInfos[_stateIdx];
        _st.CopyInheritedFrom(previousSt);
        _st.PiecePlacement = previousSt.PiecePlacement;
        _st.Move = previousSt.Move;
        _st.CheckersBB = default;
        _st.Key = previousSt.Key ^ Zobrist.Side;
        _st.RepWindow = 0;
        _st.CapturedPiece = Piece.NoPiece;
        _sideToMove = _sideToMove.Flip();
        SetExtraBitboards();
    }

    public void UndoNullMove()
    {
        _stateIdx = (_stateIdx - 1) & (Values.MaxHist - 1);
        _st = _stateInfos[_stateIdx];
        _sideToMove = _sideToMove.Flip();
        _filter[_st.Key & 0x3FFF]--;
    }

    /// <summary>与 C++ Position::update_piece_threats 标量实现逐行等价。</summary>
    private void AddDirtyThreat(DirtyThreats* dts, bool put, Piece pc, Piece threatened, Square s, Square threatenedSq)
    {
        dts->Push(new DirtyThreat(pc, threatened, s, threatenedSq, put));
    }

    private void UpdatePieceThreats(bool putPiece, Piece pc, Square s, bool computeRay, DirtyThreats* dts)
    {
        Bitboard occupied = Pieces();
        Bitboard rAttacks = Attacks.AttacksBb(PieceType.Rook, s, occupied);
        Bitboard cAttacks = Attacks.AttacksBb(PieceType.Cannon, s, occupied);

        Bitboard threatened = pc.TypeOf() switch
        {
            PieceType.Pawn => Attacks.AttacksBb(PieceType.Pawn, s, pc.ColorOf()),
            PieceType.Rook => rAttacks,
            PieceType.Cannon => cAttacks,
            _ => Attacks.AttacksBb(pc.TypeOf(), s, occupied),
        };
        threatened &= occupied;
        foreach (Square sq in threatened.Squares())
            AddDirtyThreat(dts, putPiece, pc, PieceOn(sq), s, sq);

        Bitboard incomingThreats =
            (Attacks.AttacksBb(PieceType.PawnTo, s, Color.White) & Pieces(Color.White, PieceType.Pawn)) |
            (Attacks.AttacksBb(PieceType.PawnTo, s, Color.Black) & Pieces(Color.Black, PieceType.Pawn)) |
            (Attacks.AttacksBb(PieceType.KnightTo, s, occupied) & Pieces(PieceType.Knight)) |
            (Attacks.AttacksBb(PieceType.Bishop, s, occupied) & Pieces(PieceType.Bishop)) |
            (Attacks.AttacksBb(PieceType.Advisor, s) & Pieces(PieceType.Advisor)) |
            (Attacks.AttacksBb(PieceType.King, s) & Pieces(PieceType.King));

        if (computeRay)
        {
            Bitboard sliders = rAttacks & Pieces(PieceType.Rook);
            foreach (Square sliderSq in sliders.Squares())
            {
                Piece slider = PieceOn(sliderSq);
                Bitboard discovered = Attacks.RayPassBb(sliderSq, s) & rAttacks & occupied;
                if (discovered.NonZero)
                    AddDirtyThreat(dts, !putPiece, slider, PieceOn(discovered.Lsb()), sliderSq, discovered.Lsb());
                AddDirtyThreat(dts, putPiece, slider, pc, sliderSq, s);
            }
            sliders = cAttacks & Pieces(PieceType.Cannon);
            foreach (Square sliderSq in sliders.Squares())
            {
                Piece slider = PieceOn(sliderSq);
                Bitboard discovered = Attacks.RayPassBb(sliderSq, s) & rAttacks & occupied;
                if (discovered.NonZero)
                    AddDirtyThreat(dts, !putPiece, slider, PieceOn(discovered.Lsb()), sliderSq, discovered.Lsb());
                AddDirtyThreat(dts, putPiece, slider, pc, sliderSq, s);
            }
            sliders = rAttacks & Pieces(PieceType.Cannon);
            foreach (Square sliderSq in sliders.Squares())
            {
                Piece slider = PieceOn(sliderSq);
                Bitboard discovered = Attacks.RayPassBb(sliderSq, s) & rAttacks & occupied;
                if (discovered.NonZero)
                    AddDirtyThreat(dts, putPiece, slider, PieceOn(discovered.Lsb()), sliderSq, discovered.Lsb());
                discovered = Attacks.RayPassBb(sliderSq, s) & cAttacks & occupied;
                if (discovered.NonZero)
                    AddDirtyThreat(dts, !putPiece, slider, PieceOn(discovered.Lsb()), sliderSq, discovered.Lsb());
            }
            Bitboard leapers = (Attacks.UnconstrainedAttacksBb(PieceType.King, s) & Pieces(PieceType.Knight)) |
                               (Attacks.UnconstrainedAttacksBb(PieceType.Advisor, s) & Pieces(PieceType.Bishop));
            foreach (Square leaperSq in leapers.Squares())
            {
                Piece leaper = PieceOn(leaperSq);
                Bitboard discovered = Attacks.LeaperPassBb(leaperSq, s) & occupied;
                foreach (Square sq in discovered.Squares())
                    AddDirtyThreat(dts, !putPiece, leaper, PieceOn(sq), leaperSq, sq);
            }
        }
        else
            incomingThreats |= (rAttacks & Pieces(PieceType.Rook)) | (cAttacks & Pieces(PieceType.Cannon));

        foreach (Square srcSq in incomingThreats.Squares())
            AddDirtyThreat(dts, putPiece, PieceOn(srcSq), pc, srcSq, s);
    }
}
