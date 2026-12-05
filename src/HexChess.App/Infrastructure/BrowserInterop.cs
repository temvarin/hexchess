using Microsoft.JSInterop;

namespace HexChess.App.Infrastructure;

/// <summary>
/// Browser preferences read from the host environment on startup.
/// </summary>
/// <param name="PrefersDark">Whether the OS/browser prefers dark color scheme.</param>
/// <param name="Language">Two-letter navigator language code.</param>
public sealed record BrowserPreferences(bool PrefersDark, string Language);

/// <summary>
/// Encapsulates all browser-only <see cref="IJSRuntime"/> calls behind a clean boundary.
/// Architecture tests enforce that no other namespace in <c>HexChess.App</c> touches JS interop.
/// </summary>
public interface IBrowserInterop
{
    /// <summary>Reads a value from <c>localStorage</c>, or <see langword="null"/> if unavailable.</summary>
    ValueTask<string?> GetStorageItemAsync(string key);

    /// <summary>Persists a string value to <c>localStorage</c>.</summary>
    ValueTask SetStorageItemAsync(string key, string value);

    /// <summary>Updates <c>data-theme</c>, <c>data-mode</c>, and <c>lang</c> attributes on <c>&lt;html&gt;</c>.</summary>
    ValueTask ApplyDocumentAttributesAsync(string theme, string mode, string lang);

    /// <summary>Detects initial OS dark-mode and language preferences.</summary>
    ValueTask<BrowserPreferences> DetectPreferencesAsync();

    /// <summary>Copies text to the browser clipboard.</summary>
    ValueTask<bool> CopyToClipboardAsync(string text);
}

/// <summary>
/// Production ES-module <see cref="IBrowserInterop"/> implementation.
/// </summary>
public sealed class BrowserInterop : IBrowserInterop, IAsyncDisposable
{
    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;

    /// <summary>Initializes the browser interop adapter.</summary>
    public BrowserInterop(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime ?? throw new ArgumentNullException(nameof(jsRuntime));
    }

    /// <inheritdoc />
    public async ValueTask<string?> GetStorageItemAsync(string key)
    {
        IJSObjectReference mod = await GetModuleAsync().ConfigureAwait(false);
        return await mod.InvokeAsync<string?>("getStorageItem", key).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask SetStorageItemAsync(string key, string value)
    {
        IJSObjectReference mod = await GetModuleAsync().ConfigureAwait(false);
        await mod.InvokeVoidAsync("setStorageItem", key, value).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask ApplyDocumentAttributesAsync(string theme, string mode, string lang)
    {
        IJSObjectReference mod = await GetModuleAsync().ConfigureAwait(false);
        await mod.InvokeVoidAsync("applyDocumentAttributes", theme, mode, lang).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<BrowserPreferences> DetectPreferencesAsync()
    {
        IJSObjectReference mod = await GetModuleAsync().ConfigureAwait(false);
        return await mod.InvokeAsync<BrowserPreferences>("detectPreferences").ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async ValueTask<bool> CopyToClipboardAsync(string text)
    {
        IJSObjectReference mod = await GetModuleAsync().ConfigureAwait(false);
        return await mod.InvokeAsync<bool>("copyToClipboard", text).ConfigureAwait(false);
    }

    private async ValueTask<IJSObjectReference> GetModuleAsync() =>
        _module ??= await _jsRuntime.InvokeAsync<IJSObjectReference>("import", "./js/hexchess.js").ConfigureAwait(false);

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_module is not null)
        {
            await _module.DisposeAsync().ConfigureAwait(false);
        }
    }
}
