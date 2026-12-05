using System.Collections.Immutable;
using HexChess.Domain;

namespace HexChess.App.Board;

/// <summary>
/// Shared board-interaction logic for selecting pieces, computing visual target sets, and handling promotions.
/// </summary>
public static class BoardSelectionHelper
{
    /// <summary>Result of clicking or dragging on a hex.</summary>
    public enum InteractionKind
    {
        /// <summary>Selection cleared.</summary>
        Cleared,

        /// <summary>Friendly piece selected.</summary>
        Selected,

        /// <summary>Single unambiguous legal move ready to apply.</summary>
        MoveReady,

        /// <summary>Pawn promotion choice required before applying move.</summary>
        PromotionRequired
    }

    /// <summary>Structured outcome of a hex interaction.</summary>
    public readonly record struct InteractionOutcome(
        InteractionKind Kind,
        Hex? SelectedHex,
        Move? Move,
        Hex? PromoFrom,
        Hex? PromoTo);

    /// <summary>Computes empty move dots and occupied capture rings for <paramref name="selectedHex"/>.</summary>
    public static (HashSet<Hex> EmptyTargets, HashSet<Hex> CaptureTargets) ComputeHighlights(
        GameState state,
        Hex? selectedHex,
        bool canInteract)
    {
        HashSet<Hex> empty = [];
        HashSet<Hex> captures = [];
        if (!canInteract || selectedHex is not Hex origin)
        {
            return (empty, captures);
        }

        foreach (Move move in state.GetLegalMovesFrom(origin))
        {
            bool isCapture = state[move.To].HasValue ||
                (state[origin]?.Kind == PieceKind.Pawn && state.EnPassantTarget == move.To);
            if (isCapture)
            {
                captures.Add(move.To);
            }
            else
            {
                empty.Add(move.To);
            }
        }

        return (empty, captures);
    }

    /// <summary>Resolves a click on <paramref name="clickedHex"/> given the current <paramref name="selectedHex"/>.</summary>
    public static InteractionOutcome HandleClick(
        GameState state,
        Hex? selectedHex,
        Hex clickedHex,
        bool canInteract)
    {
        if (!canInteract || state.Result.IsGameOver)
        {
            return new(InteractionKind.Cleared, null, null, null, null);
        }

        if (selectedHex is Hex from)
        {
            if (from == clickedHex)
            {
                return new(InteractionKind.Cleared, null, null, null, null);
            }

            InteractionOutcome moveOutcome = ResolveMoveAttempt(state, from, clickedHex);
            if (moveOutcome.Kind is InteractionKind.MoveReady or InteractionKind.PromotionRequired)
            {
                return moveOutcome;
            }
        }

        if (state[clickedHex] is Piece piece && piece.Color == state.SideToMove)
        {
            return new(InteractionKind.Selected, clickedHex, null, null, null);
        }

        return new(InteractionKind.Cleared, null, null, null, null);
    }

    /// <summary>Resolves a direct move attempt between <paramref name="from"/> and <paramref name="to"/>.</summary>
    public static InteractionOutcome ResolveMoveAttempt(GameState state, Hex from, Hex to)
    {
        ImmutableArray<Move> matches = [.. state.GetLegalMovesFrom(from).Where(m => m.To == to)];
        if (matches.IsEmpty)
        {
            return new(InteractionKind.Cleared, null, null, null, null);
        }

        if (matches.Length == 1 && !matches[0].Promotion.HasValue)
        {
            return new(InteractionKind.MoveReady, null, matches[0], null, null);
        }

        return new(InteractionKind.PromotionRequired, null, null, from, to);
    }

    /// <summary>Computes material captured by each side and relative material balance.</summary>
    public static (List<Piece> CapturedByWhite, List<Piece> CapturedByBlack, int WhiteAdvantageCp) ComputeCapturedMaterial(
        GameState state)
    {
        List<Piece> byWhite = [];
        List<Piece> byBlack = [];
        int whiteBalance = 0;

        foreach (MoveRecord rec in state.History)
        {
            if (rec.CapturedPiece is not Piece cap)
            {
                continue;
            }

            int val = PieceValue(cap.Kind);
            if (rec.MovedPiece.Color == PieceColor.White)
            {
                byWhite.Add(cap);
                whiteBalance += val;
            }
            else
            {
                byBlack.Add(cap);
                whiteBalance -= val;
            }
        }

        return (byWhite, byBlack, whiteBalance);
    }

    /// <summary>Formats a move record cleanly without repeating the English piece letter when rendering figurine SVGs.</summary>
    public static string StripPieceLetterForFigurine(MoveRecord record)
    {
        if (record.MovedPiece.Kind == PieceKind.Pawn)
        {
            return record.Algebraic;
        }

        return record.Algebraic.Length > 1 ? record.Algebraic[1..] : record.Algebraic;
    }

    private static int PieceValue(PieceKind kind) => kind switch
    {
        PieceKind.Pawn => 1,
        PieceKind.Knight => 3,
        PieceKind.Bishop => 3,
        PieceKind.Rook => 5,
        PieceKind.Queen => 9,
        _ => 0
    };
}
