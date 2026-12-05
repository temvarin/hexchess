using System.Globalization;
using System.Text;
using HexChess.Domain;

namespace HexChess.App.Board;

/// <summary>
/// Pure SVG geometry mapping axial <see cref="Hex"/> coordinates to flat-top pixel positions.
/// </summary>
public static class HexLayout
{
    /// <summary>SVG viewBox width in user units.</summary>
    public const double ViewBoxWidth = 540.0;

    /// <summary>SVG viewBox height in user units.</summary>
    public const double ViewBoxHeight = 560.0;

    /// <summary>Horizontal center coordinate of <c>f6</c> inside the SVG viewBox.</summary>
    public const double CenterX = ViewBoxWidth / 2.0;

    /// <summary>Vertical center coordinate of <c>f6</c> inside the SVG viewBox.</summary>
    public const double CenterY = ViewBoxHeight / 2.0;

    /// <summary>Outer radius of each flat-top hexagon in SVG units.</summary>
    public const double HexRadius = 27.2;

    private static readonly double Sqrt3 = Math.Sqrt(3.0);

    /// <summary>Returns the pixel center <c>(X, Y)</c> of <paramref name="hex"/>.</summary>
    public static (double X, double Y) ToPixel(Hex hex, bool flipped)
    {
        double sign = flipped ? -1.0 : 1.0;
        double x = CenterX + (sign * HexRadius * 1.5 * hex.Q);
        double y = CenterY + (sign * HexRadius * Sqrt3 * (hex.R + (hex.Q / 2.0)));
        return (x, y);
    }

    /// <summary>Formats the six flat-top polygon vertices for a hexagon centered at <c>(cx, cy)</c>.</summary>
    public static string PolygonPoints(double cx, double cy, double radius = HexRadius - 0.6)
    {
        StringBuilder sb = new(64);
        for (int i = 0; i < 6; i++)
        {
            if (i > 0)
            {
                sb.Append(' ');
            }

            double angle = Math.PI / 180.0 * (60.0 * i);
            double px = cx + (radius * Math.Cos(angle));
            double py = cy + (radius * Math.Sin(angle));
            sb.Append(px.ToString("F1", CultureInfo.InvariantCulture));
            sb.Append(',');
            sb.Append(py.ToString("F1", CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    /// <summary>Returns whether a cell lies along the outer bottom/left rim for compact coordinate labels.</summary>
    public static bool ShouldShowEdgeLabel(Hex hex, bool flipped)
    {
        if (!flipped)
        {
            int maxR = hex.Q <= 0 ? Hex.BoardRadius : Hex.BoardRadius - hex.Q;
            return hex.R == maxR || hex.Q == -Hex.BoardRadius;
        }

        int minR = hex.Q >= 0 ? -Hex.BoardRadius : -Hex.BoardRadius - hex.Q;
        return hex.R == minR || hex.Q == Hex.BoardRadius;
    }

    /// <summary>Maps a shade enum to its CSS custom-property fill expression.</summary>
    public static string ShadeCssVar(HexShade shade) => shade switch
    {
        HexShade.Light => "var(--hex-light)",
        HexShade.Medium => "var(--hex-medium)",
        HexShade.Dark => "var(--hex-dark)",
        _ => "var(--hex-medium)"
    };

    /// <summary>Formats a floating-point SVG attribute using invariant culture.</summary>
    public static string Inv(double value) => value.ToString("F1", CultureInfo.InvariantCulture);
}
