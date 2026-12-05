using HexChess.App;
using HexChess.App.Appearance;
using HexChess.App.Features.Online;
using HexChess.App.Features.Play;
using HexChess.App.Infrastructure;
using HexChess.App.Localization;
using HexChess.Engine;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

WebAssemblyHostBuilder builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(_ => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
});

// Composition root intentionally registers system clock and shared randomness (ADR-0005).
#pragma warning disable RS0030
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(Random.Shared);
#pragma warning restore RS0030

builder.Services.AddScoped<IBrowserInterop, BrowserInterop>();
builder.Services.AddScoped<LocalizationService>();
builder.Services.AddScoped<AppearanceService>();
builder.Services.AddScoped<HexSearchEngine>();
builder.Services.AddScoped<LocalGameSession>();
builder.Services.AddScoped<OnlineGameClient>();

await builder.Build().RunAsync();
