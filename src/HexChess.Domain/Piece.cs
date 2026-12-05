namespace HexChess.Domain;

/// <summary>
/// Player color in Gliński's Hexagonal Chess.
/// </summary>
public enum PieceColor : byte
{
    /// <summary>First player, starting from the bottom edge (<c>f1</c>–<c>f5</c>).</summary>
    White = 0,

    /// <summary>Second player, starting from the top edge (<c>f11</c>–<c>f7</c>).</summary>
    Black = 1
}

/// <summary>
/// Chess piece type.
/// </summary>
public enum PieceKind : byte
{
    /// <summary>Advances forward along a file; captures obliquely forward across edges.</summary>
    Pawn = 0,

    /// <summary>Leaps two edge steps plus a 60° turn.</summary>
    Knight = 1,

    /// <summary>Glides along the six corner-connected diagonals, staying on one hex shade.</summary>
    Bishop = 2,

    /// <summary>Glides along the six edge-connected orthogonal files/ranks.</summary>
    Rook = 3,

    /// <summary>Combines Rook and Bishop movement across all twelve rays.</summary>
    Queen = 4,

    /// <summary>Steps one hex in any of the twelve directions; castling does not exist.</summary>
    King = 5
}

/// <summary>
/// Immutable chess piece combining color and kind.
/// </summary>
/// <param name="Color">Piece owner.</param>
/// <param name="Kind">Piece movement class.</param>
public readonly record struct Piece(PieceColor Color, PieceKind Kind)
{
    /// <summary>Returns the promotion choices allowed when a pawn reaches the terminal edge.</summary>
    public static ReadOnlySpan<PieceKind> PromotionChoices =>
        [PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight];

    /// <summary>Returns the single-letter SAN/UCI piece character (<c>P/N/B/R/Q/K</c>).</summary>
    public char ToPieceLetter() => Kind switch
    {
        PieceKind.Pawn => 'P',
        PieceKind.Knight => 'N',
        PieceKind.Bishop => 'B',
        PieceKind.Rook => 'R',
        PieceKind.Queen => 'Q',
        PieceKind.King => 'K',
        _ => throw new ArgumentOutOfRangeException(nameof(Kind))
    };

    /// <inheritdoc />
    public override string ToString() => $"{(Color == PieceColor.White ? 'w' : 'b')}{ToPieceLetter()}";
}

/// <summary>
/// Extension helpers for <see cref="PieceColor"/>.
/// </summary>
public static class PieceColorExtensions
{
    /// <summary>Returns the opposing player's color.</summary>
    public static PieceColor Opponent(this PieceColor color) =>
        color == PieceColor.White ? PieceColor.Black : PieceColor.White;
}
