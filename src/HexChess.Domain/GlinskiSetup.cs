using System.Collections.Immutable;

namespace HexChess.Domain;

/// <summary>
/// Canonical starting placement, pawn start masks, and promotion edge rules for Gliński's Hexagonal Chess.
/// </summary>
public static class GlinskiSetup
{
    /// <summary>Starting hexes of White's nine pawns (<c>b1, c2, d3, e4, f5, g4, h3, i2, k1</c>).</summary>
    public static ImmutableArray<Hex> WhitePawnStartHexes { get; } =
    [
        Hex.Parse("b1"), Hex.Parse("c2"), Hex.Parse("d3"), Hex.Parse("e4"), Hex.Parse("f5"),
        Hex.Parse("g4"), Hex.Parse("h3"), Hex.Parse("i2"), Hex.Parse("k1")
    ];

    /// <summary>Starting hexes of Black's nine pawns (<c>b7, c7, d7, e7, f7, g7, h7, i7, k7</c>).</summary>
    public static ImmutableArray<Hex> BlackPawnStartHexes { get; } =
    [
        Hex.Parse("b7"), Hex.Parse("c7"), Hex.Parse("d7"), Hex.Parse("e7"), Hex.Parse("f7"),
        Hex.Parse("g7"), Hex.Parse("h7"), Hex.Parse("i7"), Hex.Parse("k7")
    ];

    private static readonly bool[] WhitePawnStartMask = BuildPawnStartMask(PieceColor.White);
    private static readonly bool[] BlackPawnStartMask = BuildPawnStartMask(PieceColor.Black);

    /// <summary>Creates the canonical 36-piece initial Gliński board array of length 91.</summary>
    public static ImmutableArray<Piece?> CreateInitialBoard()
    {
        Piece?[] board = new Piece?[Hex.CellCount];

        // White back formation: three bishops on the central f-file, Queen on e1, King on g1.
        Set(board, "f1", PieceColor.White, PieceKind.Bishop);
        Set(board, "f2", PieceColor.White, PieceKind.Bishop);
        Set(board, "f3", PieceColor.White, PieceKind.Bishop);
        Set(board, "e1", PieceColor.White, PieceKind.Queen);
        Set(board, "g1", PieceColor.White, PieceKind.King);
        Set(board, "d1", PieceColor.White, PieceKind.Knight);
        Set(board, "h1", PieceColor.White, PieceKind.Knight);
        Set(board, "c1", PieceColor.White, PieceKind.Rook);
        Set(board, "i1", PieceColor.White, PieceKind.Rook);

        foreach (Hex pawnHex in WhitePawnStartHexes)
        {
            board[pawnHex.Index] = new Piece(PieceColor.White, PieceKind.Pawn);
        }

        // Black back formation: exact reflection across the horizontal midline (q, r, s) -> (q, s, r).
        Set(board, "f11", PieceColor.Black, PieceKind.Bishop);
        Set(board, "f10", PieceColor.Black, PieceKind.Bishop);
        Set(board, "f9", PieceColor.Black, PieceKind.Bishop);
        Set(board, "e10", PieceColor.Black, PieceKind.Queen);
        Set(board, "g10", PieceColor.Black, PieceKind.King);
        Set(board, "d9", PieceColor.Black, PieceKind.Knight);
        Set(board, "h9", PieceColor.Black, PieceKind.Knight);
        Set(board, "c8", PieceColor.Black, PieceKind.Rook);
        Set(board, "i8", PieceColor.Black, PieceKind.Rook);

        foreach (Hex pawnHex in BlackPawnStartHexes)
        {
            board[pawnHex.Index] = new Piece(PieceColor.Black, PieceKind.Pawn);
        }

        return [.. board];
    }

    /// <summary>
    /// Returns true if <paramref name="hex"/> is any starting square of a <paramref name="color"/> pawn.
    /// Per Gliński's rules, a pawn that captures onto another friendly pawn's starting square regains its double-step right.
    /// </summary>
    public static bool IsPawnStartSquare(PieceColor color, Hex hex) =>
        color == PieceColor.White ? WhitePawnStartMask[hex.Index] : BlackPawnStartMask[hex.Index];

    /// <summary>Returns true if stepping forward from <paramref name="hex"/> leaves the board (promotion edge).</summary>
    public static bool IsPromotionSquare(PieceColor color, Hex hex) =>
        !hex.TryStep(Hex.ForwardDirection(color), out _);

    private static void Set(Piece?[] board, string notation, PieceColor color, PieceKind kind) =>
        board[Hex.Parse(notation).Index] = new Piece(color, kind);

    private static bool[] BuildPawnStartMask(PieceColor color)
    {
        bool[] mask = new bool[Hex.CellCount];
        ImmutableArray<Hex> hexes = color == PieceColor.White ? WhitePawnStartHexes : BlackPawnStartHexes;
        foreach (Hex hex in hexes)
        {
            mask[hex.Index] = true;
        }

        return mask;
    }
}
