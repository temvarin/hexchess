using HexChess.Domain;

namespace HexChess.App.Appearance;

/// <summary>
/// Visual board and UI theme identifier.
/// </summary>
public enum BoardTheme
{
    /// <summary>Editorial Warm — archival paper, ivory/sand/walnut hexes, terracotta accent.</summary>
    Editorial = 0,

    /// <summary>1936 Warsaw Constructivist — newsprint, ochre/slate/bone hexes, vermilion &amp; Prussian ink.</summary>
    Constructivist = 1
}

/// <summary>
/// Light or dark color mode.
/// </summary>
public enum ColorMode
{
    /// <summary>Light mode.</summary>
    Light = 0,

    /// <summary>Dark mode.</summary>
    Dark = 1
}

/// <summary>
/// Vector SVG chess piece skin identifier.
/// </summary>
public enum PieceSkin
{
    /// <summary>Classic sculpted Staunton vector silhouettes.</summary>
    Staunton = 0,

    /// <summary>1936 Constructivist geometric vector silhouettes.</summary>
    Geometric = 1
}

/// <summary>
/// Resolves asset URLs for vector chess piece skins under <c>wwwroot/skins/pieces/</c>.
/// </summary>
public static class PieceSkinCatalog
{
    /// <summary>Returns the relative SVG asset path for the requested piece and skin.</summary>
    public static string GetAssetPath(PieceSkin skin, Piece piece)
    {
        string folder = skin == PieceSkin.Geometric ? "geometric" : "staunton";
        char color = piece.Color == PieceColor.White ? 'w' : 'b';
        char letter = piece.ToPieceLetter();
        return $"skins/pieces/{folder}/{color}{letter}.svg";
    }
}
