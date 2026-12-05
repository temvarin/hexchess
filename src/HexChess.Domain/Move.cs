namespace HexChess.Domain;

/// <summary>
/// Represents a single move from <see cref="From"/> to <see cref="To"/> with optional pawn promotion.
/// </summary>
/// <param name="From">Origin hex.</param>
/// <param name="To">Destination hex.</param>
/// <param name="Promotion">Promoted piece kind when a pawn reaches the far edge.</param>
public readonly record struct Move(Hex From, Hex To, PieceKind? Promotion = null)
{
    /// <summary>Formats the move in compact coordinate notation (e.g. <c>f5f6</c> or <c>e9e10q</c>).</summary>
    public string ToUci()
    {
        string baseMove = $"{From.ToNotation()}{To.ToNotation()}";
        if (!Promotion.HasValue)
        {
            return baseMove;
        }

        char promo = char.ToLowerInvariant(new Piece(PieceColor.White, Promotion.Value).ToPieceLetter());
        return $"{baseMove}{promo}";
    }

    /// <summary>Parses a coordinate move string produced by <see cref="ToUci"/>.</summary>
    public static bool TryParseUci(ReadOnlySpan<char> text, out Move move)
    {
        move = default;
        if (text.Length is < 4 or > 7)
        {
            return false;
        }

        PieceKind? promotion = null;
        ReadOnlySpan<char> coords = text;
        char last = char.ToLowerInvariant(text[^1]);
        if (char.IsLetter(last))
        {
            promotion = last switch
            {
                'q' => PieceKind.Queen,
                'r' => PieceKind.Rook,
                'b' => PieceKind.Bishop,
                'n' => PieceKind.Knight,
                _ => null
            };
            if (!promotion.HasValue)
            {
                return false;
            }

            coords = text[..^1];
        }

        // Split coordinate span by finding the second file letter.
        int splitIndex = -1;
        for (int i = 1; i < coords.Length; i++)
        {
            if (char.IsLetter(coords[i]))
            {
                splitIndex = i;
                break;
            }
        }

        if (splitIndex <= 1 ||
            !Hex.TryParse(coords[..splitIndex], out Hex from) ||
            !Hex.TryParse(coords[splitIndex..], out Hex to))
        {
            return false;
        }

        move = new Move(from, to, promotion);
        return true;
    }

    /// <inheritdoc />
    public override string ToString() => ToUci();
}

/// <summary>
/// Rich historical record of a played move for notation display and undo.
/// </summary>
public sealed record MoveRecord(
    Move Move,
    Piece MovedPiece,
    Piece? CapturedPiece,
    bool IsEnPassant,
    bool IsCheck,
    bool IsCheckmate,
    bool IsStalemate,
    string Algebraic,
    bool HasDisambiguatedFile,
    bool HasDisambiguatedRank);
