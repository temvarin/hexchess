using System.Collections.Immutable;

namespace HexChess.Domain;

/// <summary>
/// The three alternating cell shades on Gliński's hexagonal board.
/// </summary>
public enum HexShade
{
    /// <summary>Medium (sand/ochre) cells, including the central <c>f6</c> hex (31 cells).</summary>
    Medium = 0,

    /// <summary>Dark (walnut/slate) cells, including <c>f1</c> (30 cells).</summary>
    Dark = 1,

    /// <summary>Light (ivory/bone) cells, including <c>f11</c> (30 cells).</summary>
    Light = 2
}

/// <summary>
/// Axial step delta on the flat-top hexagonal grid.
/// </summary>
/// <param name="Dq">Delta along the <c>q</c> (file) axis.</param>
/// <param name="Dr">Delta along the <c>r</c> (slant rank) axis.</param>
public readonly record struct HexVector(sbyte Dq, sbyte Dr)
{
    /// <summary>Returns the opposite direction vector.</summary>
    public static HexVector operator -(HexVector v) => new((sbyte)-v.Dq, (sbyte)-v.Dr);
}

/// <summary>
/// Immutable coordinate on Gliński's 91-cell flat-top hexagonal board.
/// Axial <c>(Q, R)</c> coordinates are centered at <c>f6 = (0, 0)</c> with radius 5.
/// </summary>
public readonly record struct Hex : IComparable<Hex>
{
    /// <summary>Maximum cube-coordinate magnitude (<c>max(|Q|, |R|, |S|) &lt;= 5</c>).</summary>
    public const int BoardRadius = 5;

    /// <summary>Total number of valid cells on Gliński's board.</summary>
    public const int CellCount = 91;

    private const string FileLetters = "abcdefghikl"; // 'j' is intentionally omitted in Gliński notation.
    private static readonly sbyte[,] IndexLookup = BuildIndexLookup();

    /// <summary>All 91 valid cells ordered deterministically by <see cref="Q"/> then <see cref="R"/>.</summary>
    public static ImmutableArray<Hex> All { get; } = BuildAllHexes();

    /// <summary>The six orthogonal directions passing through hexagon edges.</summary>
    public static ImmutableArray<HexVector> OrthogonalDirections { get; } =
    [
        new(0, -1),
        new(0, 1),
        new(1, -1),
        new(-1, 1),
        new(1, 0),
        new(-1, 0)
    ];

    /// <summary>The six diagonal directions passing through hexagon corners.</summary>
    public static ImmutableArray<HexVector> DiagonalDirections { get; } =
    [
        new(1, -2),
        new(-1, 2),
        new(2, -1),
        new(-2, 1),
        new(1, 1),
        new(-1, -1)
    ];

    /// <summary>All twelve Queen/King directions (orthogonal followed by diagonal).</summary>
    public static ImmutableArray<HexVector> AllDirections { get; } =
        [.. OrthogonalDirections, .. DiagonalDirections];

    /// <summary>All twelve Knight jump offsets (two edge steps plus a 60° turn).</summary>
    public static ImmutableArray<HexVector> KnightJumps { get; } =
    [
        new(1, -3), new(2, -3), new(3, -2), new(3, -1),
        new(2, 1), new(1, 2), new(-1, 3), new(-2, 3),
        new(-3, 2), new(-3, 1), new(-2, -1), new(-1, -2)
    ];

    private static readonly ImmutableArray<HexVector> WhitePawnCaptures = [new(-1, 0), new(1, -1)];
    private static readonly ImmutableArray<HexVector> BlackPawnCaptures = [new(-1, 1), new(1, 0)];

    /// <summary>Axial <c>q</c> coordinate in <c>[-5, 5]</c>, mapping to files <c>a</c>–<c>l</c> (without <c>j</c>).</summary>
    public sbyte Q { get; }

    /// <summary>Axial <c>r</c> coordinate in <c>[-5, 5]</c>.</summary>
    public sbyte R { get; }

    /// <summary>Derived cube <c>s</c> coordinate (<c>-Q - R</c>).</summary>
    public sbyte S => (sbyte)(-Q - R);

    /// <summary>Dense array index in <c>[0, 90]</c> for O(1) board lookups.</summary>
    public int Index => IndexLookup[Q + BoardRadius, R + BoardRadius];

    /// <summary>Cell shade invariant preserved by Bishops.</summary>
    public HexShade Shade => (HexShade)(((Q - R) % 3 + 3) % 3);

    private Hex(sbyte q, sbyte r)
    {
        Q = q;
        R = r;
    }

    /// <summary>Checks whether axial coordinates lie within the 91-cell hexagonal board.</summary>
    public static bool IsValid(int q, int r)
    {
        int s = -q - r;
        return Math.Abs(q) <= BoardRadius
            && Math.Abs(r) <= BoardRadius
            && Math.Abs(s) <= BoardRadius;
    }

    /// <summary>Attempts to construct a valid <see cref="Hex"/> from axial coordinates.</summary>
    public static bool TryCreate(int q, int r, out Hex hex)
    {
        if (!IsValid(q, r))
        {
            hex = default;
            return false;
        }

        hex = new Hex((sbyte)q, (sbyte)r);
        return true;
    }

    /// <summary>Constructs a valid <see cref="Hex"/> or throws if out of bounds.</summary>
    public static Hex Create(int q, int r) =>
        TryCreate(q, r, out Hex hex)
            ? hex
            : throw new ArgumentOutOfRangeException(nameof(q), $"Coordinates ({q}, {r}) are outside the 91-cell board.");

    /// <summary>Returns the <see cref="Hex"/> corresponding to a dense board index in <c>[0, 90]</c>.</summary>
    public static Hex FromIndex(int index) => All[index];

    /// <summary>Parses Gliński algebraic coordinates such as <c>f6</c> or <c>e10</c>.</summary>
    public static bool TryParse(ReadOnlySpan<char> notation, out Hex hex)
    {
        hex = default;
        if (notation.Length is < 2 or > 3)
        {
            return false;
        }

        char fileChar = char.ToLowerInvariant(notation[0]);
        int fileIndex = FileLetters.IndexOf(fileChar);
        if (fileIndex < 0 || !int.TryParse(notation[1..], out int rank))
        {
            return false;
        }

        int q = fileIndex - BoardRadius;
        int maxR = q <= 0 ? BoardRadius : BoardRadius - q;
        int r = maxR - rank + 1;
        return TryCreate(q, r, out hex);
    }

    /// <summary>Parses Gliński algebraic coordinates or throws a <see cref="FormatException"/>.</summary>
    public static Hex Parse(string notation) =>
        TryParse(notation, out Hex hex)
            ? hex
            : throw new FormatException($"Invalid Gliński hex coordinate '{notation}'.");

    /// <summary>Formats this cell in Gliński notation (e.g. <c>f6</c>, <c>e10</c>).</summary>
    public string ToNotation()
    {
        char file = FileLetters[Q + BoardRadius];
        int maxR = Q <= 0 ? BoardRadius : BoardRadius - Q;
        int rank = maxR - R + 1;
        return string.Concat(file, rank);
    }

    /// <summary>Attempts to step from this cell by <paramref name="delta"/> without leaving the board.</summary>
    public bool TryStep(HexVector delta, out Hex next) =>
        TryCreate(Q + delta.Dq, R + delta.Dr, out next);

    /// <summary>Returns the hex distance (minimum edge steps) between two cells.</summary>
    public static int Distance(Hex a, Hex b) =>
        (Math.Abs(a.Q - b.Q) + Math.Abs(a.R - b.R) + Math.Abs(a.S - b.S)) / 2;

    /// <summary>Returns the forward pawn step direction for the specified color.</summary>
    public static HexVector ForwardDirection(PieceColor color) =>
        color == PieceColor.White ? new HexVector(0, -1) : new HexVector(0, 1);

    /// <summary>Returns the two oblique forward-edge pawn capture directions for the specified color.</summary>
    public static ImmutableArray<HexVector> GetPawnCaptureDirections(PieceColor color) =>
        color == PieceColor.White ? WhitePawnCaptures : BlackPawnCaptures;

    /// <inheritdoc />
    public int CompareTo(Hex other)
    {
        int qCompare = Q.CompareTo(other.Q);
        return qCompare != 0 ? qCompare : R.CompareTo(other.R);
    }

    /// <summary>Determines whether the left hex orders before the right hex.</summary>
    public static bool operator <(Hex left, Hex right) => left.CompareTo(right) < 0;

    /// <summary>Determines whether the left hex orders before or equals the right hex.</summary>
    public static bool operator <=(Hex left, Hex right) => left.CompareTo(right) <= 0;

    /// <summary>Determines whether the left hex orders after the right hex.</summary>
    public static bool operator >(Hex left, Hex right) => left.CompareTo(right) > 0;

    /// <summary>Determines whether the left hex orders after or equals the right hex.</summary>
    public static bool operator >=(Hex left, Hex right) => left.CompareTo(right) >= 0;

    /// <inheritdoc />
    public override string ToString() => ToNotation();

    private static ImmutableArray<Hex> BuildAllHexes()
    {
        ImmutableArray<Hex>.Builder builder = ImmutableArray.CreateBuilder<Hex>(CellCount);
        for (int q = -BoardRadius; q <= BoardRadius; q++)
        {
            for (int r = -BoardRadius; r <= BoardRadius; r++)
            {
                if (IsValid(q, r))
                {
                    builder.Add(new Hex((sbyte)q, (sbyte)r));
                }
            }
        }

        return builder.MoveToImmutable();
    }

    private static sbyte[,] BuildIndexLookup()
    {
        const int span = (BoardRadius * 2) + 1;
        sbyte[,] table = new sbyte[span, span];
        for (int i = 0; i < span; i++)
        {
            for (int j = 0; j < span; j++)
            {
                table[i, j] = -1;
            }
        }

        int index = 0;
        for (int q = -BoardRadius; q <= BoardRadius; q++)
        {
            for (int r = -BoardRadius; r <= BoardRadius; r++)
            {
                if (IsValid(q, r))
                {
                    table[q + BoardRadius, r + BoardRadius] = (sbyte)index++;
                }
            }
        }

        return table;
    }
}
