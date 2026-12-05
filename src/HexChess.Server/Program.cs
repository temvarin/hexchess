using Azure.Identity;
using Azure.Monitor.OpenTelemetry.AspNetCore;
using Azure.Storage.Blobs;
using HexChess.Contracts;
using HexChess.Server;
using HexChess.Server.Hubs;
using HexChess.Server.Rooms;
using HexChess.Server.Storage;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

// Composition root intentionally registers system clock and shared randomness (ADR-0005).
#pragma warning disable RS0030
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton(Random.Shared);
#pragma warning restore RS0030

builder.Services.Configure<HostOptions>(options =>
    options.ShutdownTimeout = TimeSpan.FromSeconds(15));

builder.Services.AddSingleton<RoomPresenceTracker>();
builder.Services.AddSingleton<RoomService>();

string? storageUri = builder.Configuration["HexChess:StorageUri"];
if (!string.IsNullOrWhiteSpace(storageUri))
{
    builder.Services.AddSingleton<IRoomStore>(_ =>
    {
        BlobServiceClient serviceClient = new(new Uri(storageUri), new DefaultAzureCredential());
        BlobContainerClient container = serviceClient.GetBlobContainerClient("rooms");
        return new BlobRoomStore(container);
    });
}
else
{
    string localRoomsDir = Path.Combine(builder.Environment.ContentRootPath, ".dev-data", "rooms");
    builder.Services.AddSingleton<IRoomStore>(_ => new FileRoomStore(localRoomsDir));
}

builder.Services
    .AddSignalR()
    .AddJsonProtocol(options =>
        options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, HexChessJsonContext.Default));

if (!string.IsNullOrWhiteSpace(builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
{
    builder.Services.AddOpenTelemetry().UseAzureMonitor();
}

WebApplication app = builder.Build();

app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseBlazorFrameworkFiles();
app.UseStaticFiles();

app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }));
app.MapHub<GameHub>("/hubs/game");
app.MapFallbackToFile("index.html");

app.Run();

/// <summary>
/// Entry point marker type exposed for <c>WebApplicationFactory&lt;Program&gt;</c> integration tests.
/// </summary>
public partial class Program;
