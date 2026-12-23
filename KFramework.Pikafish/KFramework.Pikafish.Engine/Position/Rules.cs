// 移植自 Pikafish/src/position.cpp::see_ge、rule_judge、detect_chases、chased、chase_legal
using KFramework.Pikafish.Engine.Core;

namespace KFramework.Pikafish.Engine.Board;

public unsafe sealed partial class Position
{
    private readonly byte[] _idBoard = new byte[(int)Square.SquareNb];

    /// <summary>静态交换评估（SEE），与 C++ Position::see_ge 标量分支逐行等价。</summary>
    public bool SeeGe(Move m, int threshold)
    {
        Square from = m.FromSquare(), to = m.ToSquare();
        int swap = Values.PieceValue[(byte)PieceOn(to)] - threshold;
        if (swap < 0) return false;
        swap = Values.PieceValue[(byte)PieceOn(from)] - swap;
        if (swap <= 0) return true;

        Bitboard occupied = Pieces() ^ from ^ to;
        Color stm = _sideToMove;
        Bitboard attackers = AttackersTo(to, occupied);

        bool kingAttacks = (attackers & Pieces(PieceType.King)).NonZero;
        if (kingAttacks)
            attackers |= Attacks.AttacksBb(PieceType.Rook, to, occupied) & Pieces(PieceType.King);

        Bitboard nonCannons = attackers & ~Pieces(PieceType.Cannon);
        Bitboard cannons = attackers & Pieces(PieceType.Cannon);
        int res = 1;

        while (true)
        {
            stm = stm.Flip();
            attackers &= occupied;

            Bitboard stmAttackers = attackers & Pieces(stm);
            if (stmAttackers.IsZero) break;

            if ((Pinners(stm.Flip()) & occupied).NonZero)
            {
                stmAttackers &= ~BlockersForKing(stm);
                if (stmAttackers.IsZero) break;
            }

            res ^= 1;

            Bitboard bb;
            if ((bb = stmAttackers & Pieces(PieceType.Pawn)).NonZero)
            {
                if ((swap = Values.PawnValue - swap) < res) break;
                occupied ^= bb.Lsb();

                nonCannons |= Attacks.AttacksBb(PieceType.Rook, to, occupied) &
                              (kingAttacks ? Pieces(PieceType.King, PieceType.Rook) : Pieces(PieceType.Rook));
                cannons = Attacks.AttacksBb(PieceType.Cannon, to, occupied) & Pieces(PieceType.Cannon);
                attackers = nonCannons | cannons;
            }
            else if ((bb = stmAttackers & Pieces(PieceType.Bishop)).NonZero)
            {
                if ((swap = Values.BishopValue - swap) < res) break;
                occupied ^= bb.Lsb();
            }
            else if ((bb = stmAttackers & Pieces(PieceType.Advisor)).NonZero)
            {
                if ((swap = Values.AdvisorValue - swap) < res) break;
                occupied ^= bb.Lsb();

                nonCannons |= Attacks.AttacksBb(PieceType.KnightTo, to, occupied) & Pieces(PieceType.Knight);
                attackers = nonCannons | cannons;
            }
            else if ((bb = stmAttackers & Pieces(PieceType.Cannon)).NonZero)
            {
                if ((swap = Values.CannonValue - swap) < res) break;
                occupied ^= bb.Lsb();

                cannons = Attacks.AttacksBb(PieceType.Cannon, to, occupied) & Pieces(PieceType.Cannon);
                attackers = nonCannons | cannons;
            }
            else if ((bb = stmAttackers & Pieces(PieceType.Knight)).NonZero)
            {
                if ((swap = Values.KnightValue - swap) < res) break;
                occupied ^= bb.Lsb();
            }
            else if ((bb = stmAttackers & Pieces(PieceType.Rook)).NonZero)
            {
                swap = Values.RookValue - swap;
                occupied ^= bb.Lsb();

                nonCannons |= Attacks.AttacksBb(PieceType.Rook, to, occupied) &
                              (kingAttacks ? Pieces(PieceType.King, PieceType.Rook) : Pieces(PieceType.Rook));
                cannons = Attacks.AttacksBb(PieceType.Cannon, to, occupied) & Pieces(PieceType.Cannon);
                attackers = nonCannons | cannons;
            }
            else
                return (((attackers & ~Pieces(stm)).NonZero ? (res ^ 1) : res) != 0);
        }

        return res != 0;
    }

    private StateInfo Previous(int d) => _stateInfos[(_stateIdx - d) & (Values.MaxHist - 1)];

    private bool SamePlacement(StateInfo a, StateInfo b) =>
        a.PiecePlacement.AsSpan().SequenceEqual(b.PiecePlacement);

    public bool HasAnyLegalMove()
    {
        Span<Move> moves = stackalloc Move[Values.MaxMoves];
        int n = Movegen.Generate(this, GenType.All, moves);
        for (int i = 0; i < n; ++i)
            if (Legal(moves[i])) return true;
        return false;
    }

    private struct ChaseSnapshot
    {
        public Piece[] Board;
        public Bitboard[] ByTypeBB;
        public Bitboard[] ByColorBB;
        public int[] PieceCount;
        public ulong[] MidEncoding;
        public byte[] IdBoard;
        public byte[] Filter;
        public Color SideToMove;
        public int StateIdx;
        public int GamePly;
    }

    private ChaseSnapshot SaveAll()
    {
        return new ChaseSnapshot
        {
            Board = (Piece[])_board.Clone(),
            ByTypeBB = (Bitboard[])_byTypeBB.Clone(),
            ByColorBB = (Bitboard[])_byColorBB.Clone(),
            PieceCount = (int[])_pieceCount.Clone(),
            MidEncoding = (ulong[])_midEncoding.Clone(),
            IdBoard = (byte[])_idBoard.Clone(),
            Filter = (byte[])_filter.Clone(),
            SideToMove = _sideToMove,
            StateIdx = _stateIdx,
            GamePly = _gamePly,
        };
    }

    private void RestoreAll(in ChaseSnapshot s)
    {
        Array.Copy(s.Board, _board, _board.Length);
        Array.Copy(s.ByTypeBB, _byTypeBB, _byTypeBB.Length);
        Array.Copy(s.ByColorBB, _byColorBB, _byColorBB.Length);
        Array.Copy(s.PieceCount, _pieceCount, _pieceCount.Length);
        Array.Copy(s.MidEncoding, _midEncoding, _midEncoding.Length);
        Array.Copy(s.IdBoard, _idBoard, _idBoard.Length);
        Array.Copy(s.Filter, _filter, _filter.Length);
        _sideToMove = s.SideToMove;
        _stateIdx = s.StateIdx;
        _st = _stateInfos[_stateIdx];
        _gamePly = s.GamePly;
    }

    /// <summary>长捉判定用的轻量走子：仅更新棋盘/位棋盘/子数/行棋方/idBoard。</summary>
    private Piece LightDoMove(Move m, out byte id)
    {
        Square from = m.FromSquare(), to = m.ToSquare();
        Piece captured = PieceOn(to);
        id = _idBoard[(byte)to];
        _idBoard[(byte)to] = _idBoard[(byte)from];
        _idBoard[(byte)from] = 0;

        RemovePiece(to);
        MovePiece(from, to, null);
        _sideToMove = _sideToMove.Flip();
        return captured;
    }

    private void LightUndoMove(Move m, Piece captured, byte id)
    {
        _sideToMove = _sideToMove.Flip();
        Square from = m.FromSquare(), to = m.ToSquare();
        _idBoard[(byte)from] = _idBoard[(byte)to];
        _idBoard[(byte)to] = id;
        MovePiece(to, from, null);
        if (captured != Piece.NoPiece) PutPiece(captured, to);
    }

    private bool ChaseLegal(Move m)
    {
        Square from = m.FromSquare(), to = m.ToSquare();
        Bitboard occupied = (Pieces() ^ from) | to;
        if (PieceOn(from).TypeOf() == PieceType.King)
            return CheckersTo(_sideToMove.Flip(), to, occupied).IsZero;
        return (CheckersTo(_sideToMove.Flip(), KingSquare(_sideToMove), occupied) & ~Bitboards.SquareBb(to)).IsZero;
    }

    /// <summary>返回指定颜色 c 所造成的长捉棋子 id 位掩码。</summary>
    private int Chased(Color c)
    {
        // 与 C++ std::swap(c, sideToMove) 一致：临时把行棋方切换为被检测方
        Color savedSide = _sideToMove;
        _sideToMove = c;
        int chase = 0;

        Bitboard attackers = Pieces(_sideToMove) ^ Pieces(_sideToMove, PieceType.King, PieceType.Pawn);
        while (attackers.NonZero)
        {
            Square from = attackers.Lsb();
            attackers ^= from;
            PieceType attackerType = PieceOn(from).TypeOf();
            Bitboard attacks = Attacks.AttacksBb(attackerType, from, Pieces());

            if (BlockersForKing(_sideToMove) & from)
                attacks &= Pinners(_sideToMove.Flip()) & ~Pieces(PieceType.King);
            else
                attacks &= (Pieces(_sideToMove.Flip()) ^ Pieces(_sideToMove.Flip(), PieceType.King, PieceType.Pawn))
                         | (Pieces(_sideToMove.Flip(), PieceType.Pawn) & Bitboards.HalfBB[(byte)_sideToMove]);

            while (attacks.NonZero)
            {
                Square to = attacks.Lsb();
                attacks ^= to;
                Move m = Move.Make(from, to);
                if (!ChaseLegal(m)) continue;

                if ((attackerType == PieceType.Knight || attackerType == PieceType.Cannon)
                    && PieceOn(to).TypeOf() == PieceType.Rook)
                    chase |= 1 << _idBoard[(byte)to];
                else if ((attackerType == PieceType.Advisor || attackerType == PieceType.Bishop)
                         && (((byte)PieceOn(to).TypeOf() & 1) != 0))
                    chase |= 1 << _idBoard[(byte)to];
                else
                {
                    Piece captured = LightDoMove(m, out byte savedId);
                    bool trueChase = true;
                    Bitboard recaptures = AttackersTo(to) & Pieces(_sideToMove);
                    while (recaptures.NonZero)
                    {
                        Square s = recaptures.Lsb();
                        recaptures ^= s;
                        if (ChaseLegal(Move.Make(s, to)))
                        {
                            trueChase = false;
                            break;
                        }
                    }
                    LightUndoMove(m, captured, savedId);

                    if (trueChase)
                    {
                        byte targetId = _idBoard[(byte)to];
                        if (attackerType == PieceOn(to).TypeOf())
                        {
                            _sideToMove = _sideToMove.Flip();
                            if ((attackerType == PieceType.Knight &&
                                 ((Attacks.BetweenBb(from, to) ^ to) & Pieces()).NonZero)
                                || !ChaseLegal(Move.Make(to, from)))
                                chase |= 1 << targetId;
                            _sideToMove = _sideToMove.Flip();
                        }
                        else
                            chase |= 1 << targetId;
                    }
                }
            }
        }

        _sideToMove = savedSide;
        return chase;
    }

    /// <summary>从 st - d 回滚到 st，判断追捉方是否单方面长捉。</summary>
    private int DetectChases(int d, int ply)
    {
        int whiteId = 0, blackId = 0;
        for (Square s = Square.SQ_A0; s <= Square.SQ_I9; ++s)
            if (PieceOn(s) != Piece.NoPiece)
                _idBoard[(byte)s] = (byte)(PieceOn(s).ColorOf() == Color.White ? whiteId++ : blackId++);

        Color us = _sideToMove, them = us.Flip();
        int[] chase = { 0xFFFF, 0xFFFF };
        for (int i = 0; i < d; ++i)
        {
            if (_st.CheckersBB.NonZero)
                return Values.Draw;

            Color stm = _sideToMove;
            if (chase[(byte)stm.Flip()] == 0)
            {
                if (chase[(byte)stm] == 0) break;
                UndoMove(_st.Move);
            }
            else
            {
                int after = Chased(stm.Flip());
                UndoMove(_st.Move);
                chase[(byte)_sideToMove] &= after & ~Chased(_sideToMove);
            }
        }

        return ((chase[(byte)us] != 0) ^ (chase[(byte)them] != 0))
            ? (chase[(byte)us] != 0 ? Values.MatedIn(ply) : Values.MateIn(ply))
            : Values.Draw;
    }

    /// <summary>判定 60 步、子力不足、重复、长将、长捉；返回 true 时 result 为确定结果。</summary>
    public bool RuleJudge(out int result, int ply)
    {
        result = Values.None;

        if (_st.RepWindow >= 4 && _filter[_st.Key & 0x3FFF] >= 1)
        {
            int cnt = 0;
            bool checkThem = _st.CheckersBB.NonZero && Previous(2).CheckersBB.NonZero;
            bool checkUs = Previous(1).CheckersBB.NonZero && Previous(3).CheckersBB.NonZero;

            for (int i = 4; i <= _st.RepWindow; i += 2)
            {
                StateInfo stp = Previous(i);
                checkThem &= stp.CheckersBB.NonZero;

                if (stp.Key == _st.Key && SamePlacement(stp, _st) && (++cnt == 2 || ply > i))
                {
                    if (!checkThem && !checkUs)
                    {
                        ChaseSnapshot saved = SaveAll();
                        result = DetectChases(i, ply);
                        RestoreAll(saved);
                    }
                    else
                        result = !checkUs ? Values.MateIn(ply) : !checkThem ? Values.MatedIn(ply) : Values.Draw;

                    if (result == Values.Draw || cnt == 2)
                        return true;

                    if (_filter[_st.Key & 0x3FFF] <= 1)
                    {
                        if (_st.Rule60 < 120 && Previous(1).Key == Previous(i + 1).Key
                            && SamePlacement(Previous(1), Previous(i + 1)))
                        {
                            int j = 2;
                            while (j < i && _filter[Previous(j).Key & 0x3FFF] <= 1)
                                ++j;
                            if (j == i) return true;
                        }
                        break;
                    }
                }

                if (i + 1 <= _st.RepWindow)
                    checkUs &= Previous(i + 1).CheckersBB.NonZero;
            }
        }

        // 60 步规则
        if (_st.Rule60 >= 120)
        {
            result = HasAnyLegalMove() ? Values.Draw : Values.MatedIn(ply);
            return true;
        }

        // 子力不足和棋
        if (Count(PieceType.Pawn) == 0)
        {
            int level = 0; // 0=NO_DRAW, 1=DIRECT_DRAW, 2=MATE_DRAW
            int major = MajorMaterial();
            if (major == 0)
                level = 1;
            else if (major == Values.CannonValue)
            {
                Color cannonSide = MajorMaterial(Color.White) == Values.CannonValue ? Color.White : Color.Black;
                if (Count(cannonSide, PieceType.Advisor) == 0)
                {
                    if (Count(cannonSide.Flip(), PieceType.Advisor) == 0)
                        level = 1;
                    else if (Count(cannonSide.Flip(), PieceType.Advisor) == 1)
                        level = Count(cannonSide, PieceType.Bishop) == 0 ? 1 : 2;
                    else if (Count(cannonSide, PieceType.Bishop) == 0)
                        level = 2;
                }
            }
            if (MajorMaterial(Color.White) == Values.CannonValue
                && MajorMaterial(Color.Black) == Values.CannonValue
                && Count(PieceType.Advisor) == 0)
                level = Count(PieceType.Bishop) == 0 ? 1 : 2;

            if (level != 0)
            {
                if (level == 2)
                {
                    if (!HasAnyLegalMove())
                    {
                        result = Values.MatedIn(ply);
                        return true;
                    }
                    bool canMate = false;
                    Span<Move> moves = stackalloc Move[Values.MaxMoves];
                    int n = Movegen.Generate(this, GenType.All, moves);
                    for (int i = 0; i < n; ++i)
                    {
                        Move m = moves[i];
                        if (!Legal(m)) continue;
                        DoMove(m);
                        bool mate = !HasAnyLegalMove();
                        UndoMove(m);
                        if (mate) { canMate = true; break; }
                    }
                    if (canMate) return false;
                }
                result = Values.Draw;
                return true;
            }
        }

        return false;
    }
}
