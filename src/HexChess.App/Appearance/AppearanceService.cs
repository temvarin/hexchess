using HexChess.App.Infrastructure;
using HexChess.App.Localization;

namespace HexChess.App.Appearance;

/// <summary>
/// Coordinates active board theme, light/dark mode, and vector piece skin, persisting preferences to browser storage.
/// </summary>
public sealed class AppearanceService
{
    private const string ThemeKey = "hexchess.theme";
    private const string ModeKey = "hexchess.mode";
    private const string SkinKey = "hexchess.skin";

    private readonly IBrowserInterop _browser;
    private readonly LocalizationService _localization;

    /// <summary>Initializes the appearance service.</summary>
    public AppearanceService(IBrowserInterop browser, LocalizationService localization)
    {
        _browser = browser ?? throw new ArgumentNullException(nameof(browser));
        _localization = localization ?? throw new ArgumentNullException(nameof(localization));
        _localization.Changed += () => _ = SyncDocumentAttributesAsync().AsTask();
    }

    /// <summary>Active visual theme.</summary>
    public BoardTheme Theme { get; private set; } = BoardTheme.Editorial;

    /// <summary>Active light or dark mode.</summary>
    public ColorMode Mode { get; private set; } = ColorMode.Light;

    /// <summary>Active vector SVG piece skin.</summary>
    public PieceSkin Skin { get; private set; } = PieceSkin.Staunton;

    /// <summary>Raised whenever theme, mode, or piece skin changes.</summary>
    public event Action? Changed;

    /// <summary>Restores persisted appearance preferences or detects OS dark-mode preference.</summary>
    public async Task InitializeAsync()
    {
        string? savedTheme = await _browser.GetStorageItemAsync(ThemeKey).ConfigureAwait(false);
        if (Enum.TryParse(savedTheme, ignoreCase: true, out BoardTheme parsedTheme))
        {
            Theme = parsedTheme;
        }

        string? savedMode = await _browser.GetStorageItemAsync(ModeKey).ConfigureAwait(false);
        if (Enum.TryParse(savedMode, ignoreCase: true, out ColorMode parsedMode))
        {
            Mode = parsedMode;
        }
        else
        {
            BrowserPreferences prefs = await _browser.DetectPreferencesAsync().ConfigureAwait(false);
            Mode = prefs.PrefersDark ? ColorMode.Dark : ColorMode.Light;
        }

        string? savedSkin = await _browser.GetStorageItemAsync(SkinKey).ConfigureAwait(false);
        if (Enum.TryParse(savedSkin, ignoreCase: true, out PieceSkin parsedSkin))
        {
            Skin = parsedSkin;
        }

        await SyncDocumentAttributesAsync().ConfigureAwait(false);
        Changed?.Invoke();
    }

    /// <summary>Switches the active board/UI theme.</summary>
    public async Task SetThemeAsync(BoardTheme theme)
    {
        if (Theme == theme)
        {
            return;
        }

        Theme = theme;
        await _browser.SetStorageItemAsync(ThemeKey, theme.ToString()).ConfigureAwait(false);
        await SyncDocumentAttributesAsync().ConfigureAwait(false);
        Changed?.Invoke();
    }

    /// <summary>Toggles between light and dark mode.</summary>
    public async Task ToggleModeAsync()
    {
        Mode = Mode == ColorMode.Light ? ColorMode.Dark : ColorMode.Light;
        await _browser.SetStorageItemAsync(ModeKey, Mode.ToString()).ConfigureAwait(false);
        await SyncDocumentAttributesAsync().ConfigureAwait(false);
        Changed?.Invoke();
    }

    /// <summary>Switches the active vector piece skin.</summary>
    public async Task SetSkinAsync(PieceSkin skin)
    {
        if (Skin == skin)
        {
            return;
        }

        Skin = skin;
        await _browser.SetStorageItemAsync(SkinKey, skin.ToString()).ConfigureAwait(false);
        Changed?.Invoke();
    }

    private ValueTask SyncDocumentAttributesAsync() =>
        _browser.ApplyDocumentAttributesAsync(
            Theme == BoardTheme.Constructivist ? "constructivist" : "editorial",
            Mode == ColorMode.Dark ? "dark" : "light",
            _localization.CurrentLanguage.ToIsoCode());
}
