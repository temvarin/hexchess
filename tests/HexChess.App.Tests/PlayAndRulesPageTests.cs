using HexChess.App.Appearance;
using HexChess.App.Features.Play;
using HexChess.App.Features.Rules;
using HexChess.App.Infrastructure;
using HexChess.App.Localization;
using HexChess.Domain;
using HexChess.Engine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace HexChess.App.Tests;

public sealed class PlayAndRulesPageTests : BunitContext
{
    private void RegisterAppServices(FakeBrowserInterop browser)
    {
        Services.AddSingleton<IBrowserInterop>(browser);
        Services.AddSingleton<TimeProvider>(new FakeTimeProvider());
        Services.AddSingleton(new Random(42));
        Services.AddSingleton<LocalizationService>();
        Services.AddSingleton<AppearanceService>();
        Services.AddSingleton<HexSearchEngine>();
        Services.AddSingleton<LocalGameSession>();
    }

    [Fact]
    public async Task Local_pass_and_play_applies_move_updates_history_and_undoes_cleanly()
    {
        FakeBrowserInterop browser = new();
        RegisterAppServices(browser);
        LocalGameSession session = Services.GetRequiredService<LocalGameSession>();
        await session.StartNewGameAsync(LocalPlayMode.PassAndPlay, AiDifficulty.Casual, PieceColor.White);

        IRenderedComponent<PlayPage> cut = Render<PlayPage>();

        // Click f5 pawn then click f6 target.
        cut.Find("[data-hex='f5']").Click();
        cut.Find("[data-hex='f6']").Click();

        Assert.Equal(1, session.State.Ply);
        Assert.Equal(PieceColor.Black, session.State.SideToMove);
        Assert.Contains("f6", cut.Markup);

        await cut.InvokeAsync(session.UndoAsync);
        Assert.Equal(0, session.State.Ply);
        Assert.Equal(PieceColor.White, session.State.SideToMove);
    }

    [Fact]
    public void Rules_page_switches_live_piece_sandbox_across_all_six_pieces()
    {
        FakeBrowserInterop browser = new();
        RegisterAppServices(browser);

        IRenderedComponent<RulesPage> cut = Render<RulesPage>();

        Assert.Contains("Pawn (9 per side)", cut.Find("[data-testid='rule-description']").TextContent);
        Assert.Equal(4, cut.FindAll("circle").Count); // 2 forward pushes + 2 oblique captures

        cut.Find("[data-rule-piece='Knight']").Click();
        Assert.Contains("Knight (2 per side)", cut.Find("[data-testid='rule-description']").TextContent);
        Assert.Equal(12, cut.FindAll("circle").Count);

        cut.Find("[data-rule-piece='Bishop']").Click();
        Assert.Contains("Bishop (3 per side)", cut.Find("[data-testid='rule-description']").TextContent);
        Assert.Equal(12, cut.FindAll("circle").Count);

        cut.Find("[data-rule-piece='Rook']").Click();
        Assert.Equal(30, cut.FindAll("circle").Count);

        cut.Find("[data-rule-piece='Queen']").Click();
        Assert.Equal(42, cut.FindAll("circle").Count);

        cut.Find("[data-rule-piece='King']").Click();
        Assert.Equal(12, cut.FindAll("circle").Count);
    }
}
