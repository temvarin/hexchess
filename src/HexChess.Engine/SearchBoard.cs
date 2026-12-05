using System.Collections.Immutable;
using HexChess.Domain;

namespace HexChess.Engine;

/// <summary>
/// Mutable 91-cell board optimized for zero-allocation search make/unmake.
/// </summary>
internal sealed class SearchBoard
{
    public readonly Piece?[] Cells = new Piece?[Hex.CellCount];
    public PieceColor SideToMove;
    public Hex? EnPassantTarget;
    public Hex? EnPassantCapturedPawn;
    public ulong Hash;
    public int WhiteKingIndex = -1;
    public int BlackKingIndex = -1;

    public SearchBoard(GameState state)
    {
        state.BoardSpan.CopyTo(Cells);
        SideToMove = state.SideToMove;
        EnPassantTarget = state.EnPassantTarget;
        EnPassantCapturedPawn = state.EnPassantCapturedPawn;
        Hash = state.PositionHash;

        for (int i = 0; i < Hex.CellCount; i++)
        {
            if (Cells[i] is Piece p && p.Kind == PieceKind.King)
            {
                if (p.Color == PieceColor.White)
                {
                    WhiteKingIndex = i;
                }
                else
                {
                    BlackKingIndex = i;
                }
            }
        }
    }

    public readonly record struct UndoState(
        Move Move,
        Piece MovedPiece,
        Piece? CapturedPiece,
        bool WasEnPassant,
        Hex? PrevEpTarget,
        Hex? PrevEpCaptured,
        ulong PrevHash,
        int PrevWhiteKing,
        int PrevBlackKing);

    public bool IsKingInCheck(PieceColor kingColor)
    {
        int kingIdx = kingColor == PieceColor.White ? WhiteKingIndex : BlackKingIndex;
        return kingIdx >= 0 && MoveGenerator.IsSquareAttackedBy(Cells, Hex.FromIndex(kingIdx), kingColor.Opponent());
    }

    public UndoState MakeMove(Move move)
    {
        Piece moved = Cells[move.From.Index]!.Value;
        bool isEp = moved.Kind == PieceKind.Pawn &&
            EnPassantTarget is Hex ep &&
            move.To == ep &&
            EnPassantCapturedPawn.HasValue;

        Piece? captured = isEp
            ? Cells[EnPassantCapturedPawn!.Value.Index]
            : Cells[move.To.Index];

        UndoState undo = new(
            move,
            moved,
            captured,
            isEp,
            EnPassantTarget,
            EnPassantCapturedPawn,
            Hash,
            WhiteKingIndex,
            BlackKingIndex);

        // Update Zobrist hash incrementally.
        ulong hash = Hash;
        hash ^= ZobristHash.PieceKey(move.From.Index, moved);
        if (EnPassantTarget is Hex oldEp)
        {
            hash ^= ZobristHash.EnPassantKey(oldEp);
        }

        Cells[move.From.Index] = null;
        if (isEp)
        {
            Hex epCapHex = EnPassantCapturedPawn!.Value;
            hash ^= ZobristHash.PieceKey(epCapHex.Index, captured!.Value);
            Cells[epCapHex.Index] = null;
        }
        else if (captured is Piece cap)
        {
            hash ^= ZobristHash.PieceKey(move.To.Index, cap);
        }

        Piece placed = move.Promotion.HasValue
            ? new Piece(SideToMove, move.Promotion.Value)
            : moved;
        Cells[move.To.Index] = placed;
        hash ^= ZobristHash.PieceKey(move.To.Index, placed);

        if (placed.Kind == PieceKind.King)
        {
            if (placed.Color == PieceColor.White)
            {
                WhiteKingIndex = move.To.Index;
            }
            else
            {
                BlackKingIndex = move.To.Index;
            }
        }

        if (moved.Kind == PieceKind.Pawn && Hex.Distance(move.From, move.To) == 2)
        {
            move.From.TryStep(Hex.ForwardDirection(SideToMove), out Hex skipped);
            EnPassantTarget = skipped;
            EnPassantCapturedPawn = move.To;
            hash ^= ZobristHash.EnPassantKey(skipped);
        }
        else
        {
            EnPassantTarget = null;
            EnPassantCapturedPawn = null;
        }

        SideToMove = SideToMove.Opponent();
        Hash = hash ^ ZobristHash.SideKey();
        return undo;
    }

    public void UnmakeMove(in UndoState undo)
    {
        SideToMove = SideToMove.Opponent();
        Hash = undo.PrevHash;
        EnPassantTarget = undo.PrevEpTarget;
        EnPassantCapturedPawn = undo.PrevEpCaptured;
        WhiteKingIndex = undo.PrevWhiteKing;
        BlackKingIndex = undo.PrevBlackKing;

        Cells[undo.Move.From.Index] = undo.MovedPiece;
        if (undo.WasEnPassant)
        {
            Cells[undo.Move.To.Index] = null;
            Cells[undo.PrevEpCaptured!.Value.Index] = undo.CapturedPiece;
        }
        else
        {
            Cells[undo.Move.To.Index] = undo.CapturedPiece;
        }
    }

    /// <summary>
    /// Generates pseudo-legal moves into <paramref name="buffer"/>.
    /// Legality is verified cleanly after <see cref="MakeMove"/> via <see cref="IsKingInCheck"/>.
    /// </summary>
    public int GeneratePseudoLegalMoves(Span<Move> buffer, bool capturesOnly)
    {
        int count = 0;
        PieceColor color = SideToMove;

        for (int i = 0; i < Hex.CellCount; i++)
        {
            if (Cells[i] is not Piece piece || piece.Color != color)
            {
                continue;
            }

            Hex origin = Hex.FromIndex(i);
            switch (piece.Kind)
            {
                case PieceKind.Pawn:
                    count = AddPawnPseudoMoves(origin, color, capturesOnly, buffer, count);
                    break;
                case PieceKind.Knight:
                    count = AddLeaperPseudoMoves(origin, color, Hex.KnightJumps, capturesOnly, buffer, count);
                    break;
                case PieceKind.Bishop:
                    count = AddSliderPseudoMoves(origin, color, Hex.DiagonalDirections, capturesOnly, buffer, count);
                    break;
                case PieceKind.Rook:
                    count = AddSliderPseudoMoves(origin, color, Hex.OrthogonalDirections, capturesOnly, buffer, count);
                    break;
                case PieceKind.Queen:
                    count = AddSliderPseudoMoves(origin, color, Hex.AllDirections, capturesOnly, buffer, count);
                    break;
                case PieceKind.King:
                    count = AddLeaperPseudoMoves(origin, color, Hex.AllDirections, capturesOnly, buffer, count);
                    break;
            }
        }

        return count;
    }

    private int AddPawnPseudoMoves(Hex origin, PieceColor color, bool capturesOnly, Span<Move> buffer, int count)
    {
        HexVector fwd = Hex.ForwardDirection(color);
        if (origin.TryStep(fwd, out Hex oneStep) && Cells[oneStep.Index] is null)
        {
            bool isPromo = GlinskiSetup.IsPromotionSquare(color, oneStep);
            if (!capturesOnly || isPromo)
            {
                count = AddPawnTargets(origin, oneStep, isPromo, buffer, count);
            }

            if (!capturesOnly &&
                GlinskiSetup.IsPawnStartSquare(color, origin) &&
                oneStep.TryStep(fwd, out Hex twoStep) &&
                Cells[twoStep.Index] is null)
            {
                buffer[count++] = new Move(origin, twoStep);
            }
        }

        foreach (HexVector capDir in Hex.GetPawnCaptureDirections(color))
        {
            if (!origin.TryStep(capDir, out Hex target))
            {
                continue;
            }

            bool isCapture = Cells[target.Index] is Piece opp && opp.Color != color;
            bool isEp = !isCapture && EnPassantTarget is Hex ep && target == ep && EnPassantCapturedPawn.HasValue;
            if (isCapture || isEp)
            {
                bool isPromo = isCapture && GlinskiSetup.IsPromotionSquare(color, target);
                count = AddPawnTargets(origin, target, isPromo, buffer, count);
            }
        }

        return count;
    }

    private static int AddPawnTargets(Hex origin, Hex target, bool isPromo, Span<Move> buffer, int count)
    {
        if (isPromo)
        {
            foreach (PieceKind promo in Piece.PromotionChoices)
            {
                buffer[count++] = new Move(origin, target, promo);
            }
        }
        else
        {
            buffer[count++] = new Move(origin, target);
        }

        return count;
    }

    private int AddLeaperPseudoMoves(
        Hex origin,
        PieceColor color,
        ImmutableArray<HexVector> offsets,
        bool capturesOnly,
        Span<Move> buffer,
        int count)
    {
        foreach (HexVector offset in offsets)
        {
            if (!origin.TryStep(offset, out Hex target))
            {
                continue;
            }

            Piece? occupant = Cells[target.Index];
            if (occupant is Piece occ)
            {
                if (occ.Color != color)
                {
                    buffer[count++] = new Move(origin, target);
                }
            }
            else if (!capturesOnly)
            {
                buffer[count++] = new Move(origin, target);
            }
        }

        return count;
    }

    private int AddSliderPseudoMoves(
        Hex origin,
        PieceColor color,
        ImmutableArray<HexVector> directions,
        bool capturesOnly,
        Span<Move> buffer,
        int count)
    {
        foreach (HexVector dir in directions)
        {
            Hex cursor = origin;
            while (cursor.TryStep(dir, out cursor))
            {
                if (Cells[cursor.Index] is Piece occupant)
                {
                    if (occupant.Color != color)
                    {
                        buffer[count++] = new Move(origin, cursor);
                    }

                    break;
                }

                if (!capturesOnly)
                {
                    buffer[count++] = new Move(origin, cursor);
                }
            }
        }

        return count;
    }
}
