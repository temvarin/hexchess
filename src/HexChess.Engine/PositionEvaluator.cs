using HexChess.Domain;

namespace HexChess.Engine;

/// <summary>
/// Centipawn positional and material evaluation tuned for Gliński's 91-hex board.
/// </summary>
internal static class PositionEvaluator
{
    private static readonly Hex CenterHex = Hex.Create(0, 0); // f6

    public static int PieceValue(PieceKind kind) => kind switch
    {
        PieceKind.Pawn => 100,
        PieceKind.Knight => 320,
        PieceKind.Bishop => 345,
        PieceKind.Rook => 520,
        PieceKind.Queen => 980,
        PieceKind.King => 20_000,
        _ => 0
    };

    /// <summary>
    /// Evaluates the board from <see cref="SearchBoard.SideToMove"/>'s perspective in centipawns.
    /// </summary>
    public static int Evaluate(SearchBoard board)
    {
        int score = 0;
        int whiteShadeMask = 0;
        int blackShadeMask = 0;
        int nonKingMaterial = 0;

        for (int i = 0; i < Hex.CellCount; i++)
        {
            if (board.Cells[i] is not Piece piece)
            {
                continue;
            }

            Hex hex = Hex.FromIndex(i);
            int value = PieceValue(piece.Kind);
            if (piece.Kind != PieceKind.King)
            {
                nonKingMaterial += value;
            }

            int positional = PositionalBonus(piece, hex, nonKingMaterial);
            int total = value + positional;

            if (piece.Kind == PieceKind.Bishop)
            {
                int bit = 1 << (int)hex.Shade;
                if (piece.Color == PieceColor.White)
                {
                    whiteShadeMask |= bit;
                }
                else
                {
                    blackShadeMask |= bit;
                }
            }

            score += piece.Color == PieceColor.White ? total : -total;
        }

        // Controlling all three board shades gives a tangible long-term advantage in Gliński's chess.
        if (whiteShadeMask == 0b111)
        {
            score += 35;
        }

        if (blackShadeMask == 0b111)
        {
            score -= 35;
        }

        return board.SideToMove == PieceColor.White ? score : -score;
    }

    private static int PositionalBonus(Piece piece, Hex hex, int _)
    {
        int centerDist = Hex.Distance(hex, CenterHex);
        int centrality = 5 - centerDist;

        return piece.Kind switch
        {
            PieceKind.Pawn => (centrality * 5) + PawnAdvancement(piece.Color, hex),
            PieceKind.Knight => centrality * 8,
            PieceKind.Bishop => centrality * 5,
            PieceKind.Rook => centrality * 2,
            PieceKind.Queen => centrality * 3,
            PieceKind.King => -centrality * 4, // Encourage king shelter away from the center early.
            _ => 0
        };
    }

    private static int PawnAdvancement(PieceColor color, Hex hex)
    {
        int maxR = hex.Q <= 0 ? Hex.BoardRadius : Hex.BoardRadius - hex.Q;
        int minR = hex.Q >= 0 ? -Hex.BoardRadius : -Hex.BoardRadius - hex.Q;

        int stepsFromStart = color == PieceColor.White
            ? maxR - hex.R
            : hex.R - minR;

        return stepsFromStart * 6;
    }
}
