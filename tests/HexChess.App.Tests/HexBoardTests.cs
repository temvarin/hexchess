using HexChess.App.Appearance;
using HexChess.App.Board;
using HexChess.App.Localization;
using HexChess.Domain;

namespace HexChess.App.Tests;

public sealed class HexBoardTests : BunitContext
{
    [Fact]
    public void Renders_91_hex_cells_and_36_starting_vector_pieces()
    {
        GameState state = GameState.CreateInitial();

        IRenderedComponent<HexBoard> cut = Render<HexBoard>(p => p
            .Add(x => x.GetPiece, hex => state[hex])
            .Add(x => x.Skin, PieceSkin.Staunton)
            .Add(x => x.Text, UiText.En));

        Assert.Equal(91, cut.FindAll("g.hex-cell").Count);
        Assert.Equal(36, cut.FindAll("image.hex-piece-img").Count);
        Assert.Contains("skins/pieces/staunton/wB.svg", cut.Markup);
    }

    [Fact]
    public void Switching_piece_skin_updates_all_svg_asset_paths()
    {
        GameState state = GameState.CreateInitial();

        IRenderedComponent<HexBoard> cut = Render<HexBoard>(p => p
            .Add(x => x.GetPiece, hex => state[hex])
            .Add(x => x.Skin, PieceSkin.Geometric)
            .Add(x => x.Text, UiText.De));

        Assert.Contains("skins/pieces/geometric/wK.svg", cut.Markup);
        Assert.DoesNotContain("skins/pieces/staunton/", cut.Markup);
    }

    [Fact]
    public void Clicking_hex_emits_selected_coordinate_and_renders_legal_target_dots()
    {
        GameState state = GameState.CreateInitial();
        Hex? clicked = null;
        Hex f2 = Hex.Parse("f2");
        HashSet<Hex> targets = [Hex.Parse("g2"), Hex.Parse("e2")];

        IRenderedComponent<HexBoard> cut = Render<HexBoard>(p => p
            .Add(x => x.GetPiece, hex => state[hex])
            .Add(x => x.SelectedHex, f2)
            .Add(x => x.LegalEmptyTargets, targets)
            .Add(x => x.Text, UiText.En)
            .Add(x => x.OnHexSelected, h => clicked = h));

        Assert.Equal(2, cut.FindAll("circle").Count);
        Assert.Equal(91, cut.FindAll("polygon.hex-focus-ring").Count);
        Assert.Single(cut.FindAll("g.hex-overlay-layer polygon.hex-selection-ring"));

        int lastCellEnd = cut.Markup.LastIndexOf("class=\"hex-cell", StringComparison.Ordinal);
        int overlayStart = cut.Markup.IndexOf("class=\"hex-overlay-layer\"", StringComparison.Ordinal);
        Assert.True(overlayStart > lastCellEnd);

        cut.Find("[data-hex='f5']").Click();
        Assert.Equal(Hex.Parse("f5"), clicked);
    }
}
