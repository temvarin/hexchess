using System.Collections.Immutable;
using System.Runtime.CompilerServices;

namespace HexChess.Domain;

/// <summary>
/// Stack-allocated 91-cell scratch board for zero-allocation move-legality checks.
/// </summary>
[InlineArray(Hex.CellCount)]
internal struct BoardBuffer
{
    private Piece? _element0;
}

/// <summary>
/// Pure Gliński hexagonal chess legal-move generator and attack evaluator.
/// </summary>
internal static class MoveGenerator
{
    public static ImmutableArray<Move> GetLegalMoves(
        ReadOnlySpan<Piece?> board,
        PieceColor sideToMove,
        Hex? enPassantTarget,
        Hex? enPassantCapturedPawn)
    {
        List<Move> moves = new(64);
        for (int i = 0; i < Hex.CellCount; i++)
        {
            if (board[i] is Piece piece && piece.Color == sideToMove)
            {
                AddLegalMovesForSquare(board, Hex.FromIndex(i), piece, enPassantTarget, enPassantCapturedPawn, moves);
            }
        }

        return [.. moves];
    }

    public static ImmutableArray<Move> GetLegalMovesFrom(
        ReadOnlySpan<Piece?> board,
        Hex origin,
        PieceColor sideToMove,
        Hex? enPassantTarget,
        Hex? enPassantCapturedPawn)
    {
        if (board[origin.Index] is not Piece piece || piece.Color != sideToMove)
        {
            return [];
        }

        List<Move> moves = new(24);
        AddLegalMovesForSquare(board, origin, piece, enPassantTarget, enPassantCapturedPawn, moves);
        return [.. moves];
    }

    public static bool HasAnyLegalMove(
        ReadOnlySpan<Piece?> board,
        PieceColor sideToMove,
        Hex? enPassantTarget,
        Hex? enPassantCapturedPawn)
    {
        List<Move> scratch = new(24);
        for (int i = 0; i < Hex.CellCount; i++)
        {
            if (board[i] is Piece piece && piece.Color == sideToMove)
            {
                scratch.Clear();
                AddLegalMovesForSquare(board, Hex.FromIndex(i), piece, enPassantTarget, enPassantCapturedPawn, scratch);
                if (scratch.Count > 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    public static Hex? FindKing(ReadOnlySpan<Piece?> board, PieceColor color)
    {
        for (int i = 0; i < Hex.CellCount; i++)
        {
            if (board[i] is Piece piece && piece.Color == color && piece.Kind == PieceKind.King)
            {
                return Hex.FromIndex(i);
            }
        }

        return null;
    }

    public static bool IsKingInCheck(ReadOnlySpan<Piece?> board, PieceColor kingColor)
    {
        Hex? kingHex = FindKing(board, kingColor);
        return kingHex.HasValue && IsSquareAttackedBy(board, kingHex.Value, kingColor.Opponent());
    }

    /// <summary>
    /// Determines whether <paramref name="target"/> is attacked by any piece belonging to <paramref name="attacker"/>.
    /// Uses reverse raycasts from the target cell rather than enumerating all attacker moves.
    /// </summary>
    public static bool IsSquareAttackedBy(ReadOnlySpan<Piece?> board, Hex target, PieceColor attacker)
    {
        // Reverse pawn capture vectors point back to squares where an attacking pawn could stand.
        foreach (HexVector captureDir in Hex.GetPawnCaptureDirections(attacker))
        {
            if (target.TryStep(-captureDir, out Hex pawnOrigin) &&
                board[pawnOrigin.Index] is Piece pawn &&
                pawn.Color == attacker &&
                pawn.Kind == PieceKind.Pawn)
            {
                return true;
            }
        }

        foreach (HexVector jump in Hex.KnightJumps)
        {
            if (target.TryStep(jump, out Hex knightOrigin) &&
                board[knightOrigin.Index] is Piece knight &&
                knight.Color == attacker &&
                knight.Kind == PieceKind.Knight)
            {
                return true;
            }
        }

        foreach (HexVector step in Hex.AllDirections)
        {
            if (target.TryStep(step, out Hex kingOrigin) &&
                board[kingOrigin.Index] is Piece king &&
                king.Color == attacker &&
                king.Kind == PieceKind.King)
            {
                return true;
            }
        }

        if (IsAttackedAlongRays(board, target, attacker, Hex.OrthogonalDirections, PieceKind.Rook))
        {
            return true;
        }

        return IsAttackedAlongRays(board, target, attacker, Hex.DiagonalDirections, PieceKind.Bishop);
    }

    private static bool IsAttackedAlongRays(
        ReadOnlySpan<Piece?> board,
        Hex target,
        PieceColor attacker,
        ImmutableArray<HexVector> directions,
        PieceKind sliderKind)
    {
        foreach (HexVector dir in directions)
        {
            Hex cursor = target;
            while (cursor.TryStep(dir, out cursor))
            {
                if (board[cursor.Index] is Piece blocker)
                {
                    if (blocker.Color == attacker &&
                        (blocker.Kind == sliderKind || blocker.Kind == PieceKind.Queen))
                    {
                        return true;
                    }

                    break;
                }
            }
        }

        return false;
    }

    private static void AddLegalMovesForSquare(
        ReadOnlySpan<Piece?> board,
        Hex origin,
        Piece piece,
        Hex? enPassantTarget,
        Hex? enPassantCapturedPawn,
        List<Move> results)
    {
        switch (piece.Kind)
        {
            case PieceKind.Pawn:
                AddPawnMoves(board, origin, piece.Color, enPassantTarget, enPassantCapturedPawn, results);
                break;
            case PieceKind.Knight:
                AddLeaperMoves(board, origin, piece.Color, Hex.KnightJumps, enPassantCapturedPawn, results);
                break;
            case PieceKind.Bishop:
                AddSliderMoves(board, origin, piece.Color, Hex.DiagonalDirections, results);
                break;
            case PieceKind.Rook:
                AddSliderMoves(board, origin, piece.Color, Hex.OrthogonalDirections, results);
                break;
            case PieceKind.Queen:
                AddSliderMoves(board, origin, piece.Color, Hex.AllDirections, results);
                break;
            case PieceKind.King:
                AddLeaperMoves(board, origin, piece.Color, Hex.AllDirections, enPassantCapturedPawn, results);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(piece));
        }
    }

    private static void AddPawnMoves(
        ReadOnlySpan<Piece?> board,
        Hex origin,
        PieceColor color,
        Hex? enPassantTarget,
        Hex? enPassantCapturedPawn,
        List<Move> results)
    {
        HexVector forward = Hex.ForwardDirection(color);
        if (origin.TryStep(forward, out Hex oneStep) && board[oneStep.Index] is null)
        {
            AddPawnArrivalMoves(board, origin, oneStep, color, null, results);

            // Double-step is allowed from any starting square of a friendly pawn (including via capture regain).
            if (GlinskiSetup.IsPawnStartSquare(color, origin) &&
                oneStep.TryStep(forward, out Hex twoStep) &&
                board[twoStep.Index] is null)
            {
                TryAddIfSafe(board, new Move(origin, twoStep), color, null, results);
            }
        }

        foreach (HexVector captureDir in Hex.GetPawnCaptureDirections(color))
        {
            if (!origin.TryStep(captureDir, out Hex target))
            {
                continue;
            }

            if (board[target.Index] is Piece occupant && occupant.Color != color)
            {
                AddPawnArrivalMoves(board, origin, target, color, null, results);
            }
            else if (enPassantTarget is Hex ep && target == ep && enPassantCapturedPawn.HasValue)
            {
                TryAddIfSafe(board, new Move(origin, target), color, enPassantCapturedPawn, results);
            }
        }
    }

    private static void AddPawnArrivalMoves(
        ReadOnlySpan<Piece?> board,
        Hex origin,
        Hex target,
        PieceColor color,
        Hex? epCapturedPawn,
        List<Move> results)
    {
        if (GlinskiSetup.IsPromotionSquare(color, target))
        {
            foreach (PieceKind promo in Piece.PromotionChoices)
            {
                TryAddIfSafe(board, new Move(origin, target, promo), color, epCapturedPawn, results);
            }
        }
        else
        {
            TryAddIfSafe(board, new Move(origin, target), color, epCapturedPawn, results);
        }
    }

    private static void AddLeaperMoves(
        ReadOnlySpan<Piece?> board,
        Hex origin,
        PieceColor color,
        ImmutableArray<HexVector> offsets,
        Hex? _,
        List<Move> results)
    {
        foreach (HexVector offset in offsets)
        {
            if (!origin.TryStep(offset, out Hex target))
            {
                continue;
            }

            if (board[target.Index] is Piece occupant && occupant.Color == color)
            {
                continue;
            }

            TryAddIfSafe(board, new Move(origin, target), color, null, results);
        }
    }

    private static void AddSliderMoves(
        ReadOnlySpan<Piece?> board,
        Hex origin,
        PieceColor color,
        ImmutableArray<HexVector> directions,
        List<Move> results)
    {
        foreach (HexVector dir in directions)
        {
            Hex cursor = origin;
            while (cursor.TryStep(dir, out cursor))
            {
                if (board[cursor.Index] is Piece occupant)
                {
                    if (occupant.Color != color)
                    {
                        TryAddIfSafe(board, new Move(origin, cursor), color, null, results);
                    }

                    break;
                }

                TryAddIfSafe(board, new Move(origin, cursor), color, null, results);
            }
        }
    }

    private static void TryAddIfSafe(
        ReadOnlySpan<Piece?> board,
        Move move,
        PieceColor movingColor,
        Hex? enPassantCapturedPawn,
        List<Move> results)
    {
        BoardBuffer scratchBuffer = default;
        Span<Piece?> scratch = scratchBuffer;
        board.CopyTo(scratch);

        Piece movingPiece = scratch[move.From.Index]!.Value;
        scratch[move.From.Index] = null;
        if (enPassantCapturedPawn is Hex capturedPawnHex)
        {
            scratch[capturedPawnHex.Index] = null;
        }

        scratch[move.To.Index] = move.Promotion.HasValue
            ? new Piece(movingColor, move.Promotion.Value)
            : movingPiece;

        if (!IsKingInCheck(scratch, movingColor))
        {
            results.Add(move);
        }
    }
}
