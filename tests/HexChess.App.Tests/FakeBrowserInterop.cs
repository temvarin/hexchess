using HexChess.App.Infrastructure;

namespace HexChess.App.Tests;

internal sealed class FakeBrowserInterop : IBrowserInterop
{
    public Dictionary<string, string> Storage { get; } = [];
    public string LastTheme { get; private set; } = "editorial";
    public string LastMode { get; private set; } = "light";
    public string LastLang { get; private set; } = "en";
    public BrowserPreferences Preferences { get; set; } = new(false, "en");

    public ValueTask<string?> GetStorageItemAsync(string key) =>
        ValueTask.FromResult(Storage.GetValueOrDefault(key));

    public ValueTask SetStorageItemAsync(string key, string value)
    {
        Storage[key] = value;
        return ValueTask.CompletedTask;
    }

    public ValueTask ApplyDocumentAttributesAsync(string theme, string mode, string lang)
    {
        LastTheme = theme;
        LastMode = mode;
        LastLang = lang;
        return ValueTask.CompletedTask;
    }

    public ValueTask<BrowserPreferences> DetectPreferencesAsync() =>
        ValueTask.FromResult(Preferences);

    public ValueTask<bool> CopyToClipboardAsync(string text) =>
        ValueTask.FromResult(true);
}
