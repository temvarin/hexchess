namespace HexChess.App.Localization;

/// <summary>
/// Supported UI languages for HexChess.
/// </summary>
public enum AppLanguage
{
    /// <summary>English (<c>en</c>).</summary>
    En = 0,

    /// <summary>German (<c>de</c>).</summary>
    De = 1,

    /// <summary>Russian (<c>ru</c>).</summary>
    Ru = 2
}

/// <summary>
/// Extension helpers for <see cref="AppLanguage"/>.
/// </summary>
public static class AppLanguageExtensions
{
    /// <summary>Returns the ISO 639-1 code (<c>en</c>, <c>de</c>, <c>ru</c>).</summary>
    public static string ToIsoCode(this AppLanguage lang) => lang switch
    {
        AppLanguage.En => "en",
        AppLanguage.De => "de",
        AppLanguage.Ru => "ru",
        _ => "en"
    };

    /// <summary>Parses a persisted or navigator language code, falling back to English.</summary>
    public static AppLanguage ParseOrDefault(string? code) => code?.ToLowerInvariant() switch
    {
        "de" => AppLanguage.De,
        "ru" => AppLanguage.Ru,
        _ => AppLanguage.En
    };
}
