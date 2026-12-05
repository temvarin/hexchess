namespace HexChess.Domain.Tests;

public sealed class HexTests
{
    [Fact]
    public void Board_has_exactly_91_cells_with_30_light_31_medium_30_dark_shades()
    {
        Assert.Equal(91, Hex.All.Length);
        Assert.Equal(30, Hex.All.Count(h => h.Shade == HexShade.Light));
        Assert.Equal(31, Hex.All.Count(h => h.Shade == HexShade.Medium));
        Assert.Equal(30, Hex.All.Count(h => h.Shade == HexShade.Dark));
        Assert.Equal(HexShade.Medium, Hex.Parse("f6").Shade);
        Assert.Equal(HexShade.Dark, Hex.Parse("f1").Shade);
        Assert.Equal(HexShade.Light, Hex.Parse("f11").Shade);
    }

    [Fact]
    public void Notation_round_trips_for_all_91_hexes_and_skips_letter_j()
    {
        HashSet<string> notations = [];
        foreach (Hex hex in Hex.All)
        {
            string notation = hex.ToNotation();
            Assert.DoesNotContain('j', notation);
            Assert.True(Hex.TryParse(notation, out Hex parsed));
            Assert.Equal(hex, parsed);
            Assert.True(notations.Add(notation));
            Assert.Equal(hex, Hex.FromIndex(hex.Index));
        }

        Assert.Equal(91, notations.Count);
        Assert.Equal(Hex.Create(0, 0), Hex.Parse("f6"));
        Assert.Equal(Hex.Create(-5, 5), Hex.Parse("a1"));
        Assert.Equal(Hex.Create(5, 0), Hex.Parse("l1"));
        Assert.Equal(Hex.Create(5, -5), Hex.Parse("l6"));
    }

    [Fact]
    public void Bishops_on_f1_f2_f3_cover_all_three_shades_and_never_leave_their_shade()
    {
        Hex f1 = Hex.Parse("f1");
        Hex f2 = Hex.Parse("f2");
        Hex f3 = Hex.Parse("f3");

        HashSet<HexShade> shades = [f1.Shade, f2.Shade, f3.Shade];
        Assert.Equal(3, shades.Count);

        foreach (HexVector dir in Hex.DiagonalDirections)
        {
            Hex cursor = f2;
            while (cursor.TryStep(dir, out cursor))
            {
                Assert.Equal(f2.Shade, cursor.Shade);
            }
        }
    }

    [Fact]
    public void Knight_from_center_reaches_all_12_unique_hexes_at_distance_two_or_three()
    {
        Hex center = Hex.Parse("f6");
        HashSet<Hex> targets = [];
        foreach (HexVector jump in Hex.KnightJumps)
        {
            Assert.True(center.TryStep(jump, out Hex landing));
            Assert.True(targets.Add(landing));
        }

        Assert.Equal(12, targets.Count);
    }
}
