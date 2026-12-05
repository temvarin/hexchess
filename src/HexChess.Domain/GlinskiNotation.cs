using System.Collections.Immutable;
using System.Text;

namespace HexChess.Domain;

/// <summary>
/// Formats Gliński algebraic move strings with disambiguation, promotion, check, and mate suffixes.
/// </summary>
internal static class GlinskiNotation
{
    public static (string Algebraic, bool DisambiguateFile, bool DisambiguateRank) Format(
        ReadOnlySpan<Piece?> boardBefore,
        ImmutableArray<Move> legalMovesBefore,
        Move move,
        Piece movedPiece,
        bool isCapture,
        bool isEnPassant,
        bool isCheck,
        bool isCheckmate)
    {
        StringBuilder sb = new(12);
        bool disambiguateFile = false;
        bool disambiguateRank = false;

        string fromText = move.From.ToNotation();
        string toText = move.To.ToNotation();

        if (movedPiece.Kind == PieceKind.Pawn)
        {
            if (isCapture)
            {
                sb.Append(fromText[0]).Append('x');
            }

            sb.Append(toText);
            if (move.Promotion is PieceKind promo)
            {
                sb.Append('=').Append(new Piece(movedPiece.Color, promo).ToPieceLetter());
            }
        }
        else
        {
            sb.Append(movedPiece.ToPieceLetter());

            bool sameTargetExists = false;
            bool sameFileExists = false;
            bool sameRankExists = false;
            string fromRank = fromText[1..];

            foreach (Move candidate in legalMovesBefore)
            {
                if (candidate.To != move.To || candidate.From == move.From)
                {
                    continue;
                }

                if (boardBefore[candidate.From.Index] is Piece other &&
                    other.Color == movedPiece.Color &&
                    other.Kind == movedPiece.Kind)
                {
                    sameTargetExists = true;
                    string otherText = candidate.From.ToNotation();
                    if (otherText[0] == fromText[0])
                    {
                        sameFileExists = true;
                    }

                    if (otherText[1..] == fromRank)
                    {
                        sameRankExists = true;
                    }
                }
            }

            if (sameTargetExists)
            {
                if (!sameFileExists)
                {
                    disambiguateFile = true;
                    sb.Append(fromText[0]);
                }
                else if (!sameRankExists)
                {
                    disambiguateRank = true;
                    sb.Append(fromRank);
                }
                else
                {
                    disambiguateFile = true;
                    disambiguateRank = true;
                    sb.Append(fromText);
                }
            }

            if (isCapture)
            {
                sb.Append('x');
            }

            sb.Append(toText);
        }

        if (isCheckmate)
        {
            sb.Append('#');
        }
        else if (isCheck)
        {
            sb.Append('+');
        }

        if (isEnPassant)
        {
            sb.Append(" e.p.");
        }

        return (sb.ToString(), disambiguateFile, disambiguateRank);
    }
}
