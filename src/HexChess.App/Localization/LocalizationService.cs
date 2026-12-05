using HexChess.App.Infrastructure;

namespace HexChess.App.Localization;

/// <summary>
/// Manages the active UI language (<c>EN</c>/<c>DE</c>/<c>RU</c>) and notifies subscribers on change.
/// </summary>
public sealed class LocalizationService
{
    private const string StorageKey = "hexchess.lang";
    private readonly IBrowserInterop _browser;

    /// <summary>Initializes the localization service.</summary>
    public LocalizationService(IBrowserInterop browser)
    {
        _browser = browser ?? throw new ArgumentNullException(nameof(browser));
    }

    /// <summary>Currently active language.</summary>
    public AppLanguage CurrentLanguage { get; private set; } = AppLanguage.En;

    /// <summary>Localized text catalog for <see cref="CurrentLanguage"/>.</summary>
    public UiText Text => UiText.For(CurrentLanguage);

    /// <summary>Raised whenever the active language changes.</summary>
    public event Action? Changed;

    /// <summary>Loads the persisted or browser-preferred language.</summary>
    public async Task InitializeAsync()
    {
        string? saved = await _browser.GetStorageItemAsync(StorageKey).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(saved))
        {
            CurrentLanguage = AppLanguageExtensions.ParseOrDefault(saved);
        }
        else
        {
            BrowserPreferences prefs = await _browser.DetectPreferencesAsync().ConfigureAwait(false);
            CurrentLanguage = AppLanguageExtensions.ParseOrDefault(prefs.Language);
        }

        Changed?.Invoke();
    }

    /// <summary>Switches language, persists it, and notifies components.</summary>
    public async Task SetLanguageAsync(AppLanguage language)
    {
        if (CurrentLanguage == language)
        {
            return;
        }

        CurrentLanguage = language;
        await _browser.SetStorageItemAsync(StorageKey, language.ToIsoCode()).ConfigureAwait(false);
        Changed?.Invoke();
    }
}
