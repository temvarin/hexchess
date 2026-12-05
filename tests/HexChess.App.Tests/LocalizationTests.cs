using System.Reflection;
using HexChess.App.Localization;
using HexChess.Domain;

namespace HexChess.App.Tests;

public sealed class LocalizationTests
{
    [Theory]
    [InlineData(AppLanguage.En)]
    [InlineData(AppLanguage.De)]
    [InlineData(AppLanguage.Ru)]
    public void All_ui_text_properties_and_domain_labels_are_populated(AppLanguage language)
    {
        UiText catalog = UiText.For(language);
        PropertyInfo[] props = typeof(UiText).GetProperties(BindingFlags.Public | BindingFlags.Instance);

        Assert.NotEmpty(props);
        foreach (PropertyInfo prop in props)
        {
            if (prop.PropertyType == typeof(string))
            {
                string? value = (string?)prop.GetValue(catalog);
                Assert.False(string.IsNullOrWhiteSpace(value), $"{language}.{prop.Name} is blank.");
            }
        }

        foreach (PieceKind kind in Enum.GetValues<PieceKind>())
        {
            Assert.False(string.IsNullOrWhiteSpace(catalog.PieceName(kind)));
        }

        foreach (PieceColor color in Enum.GetValues<PieceColor>())
        {
            Assert.False(string.IsNullOrWhiteSpace(catalog.ColorName(color)));
        }
    }

    [Fact]
    public async Task Localization_service_persists_choice_and_notifies_subscribers()
    {
        FakeBrowserInterop browser = new();
        LocalizationService service = new(browser);
        int notifications = 0;
        service.Changed += () => notifications++;

        await service.InitializeAsync();
        await service.SetLanguageAsync(AppLanguage.Ru);

        Assert.Equal(AppLanguage.Ru, service.CurrentLanguage);
        Assert.Equal("ru", browser.Storage["hexchess.lang"]);
        Assert.Equal("Пешка", service.Text.Pawn);
        Assert.True(notifications >= 2);
    }
}
