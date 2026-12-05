using System.Net;
using HexChess.Contracts;
using HexChess.Server.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace HexChess.Server.Tests;

public sealed class GameHubIntegrationTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"hexchess-hub-{Guid.NewGuid():N}");

    [Fact]
    public async Task Healthz_and_security_headers_are_returned()
    {
        await using TestServerFactory factory = new(_tempDir);
        using HttpClient client = factory.CreateClient();

        HttpResponseMessage health = await client.GetAsync("/healthz");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.True(health.Headers.Contains("Content-Security-Policy"));
        Assert.Equal("nosniff", health.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", health.Headers.GetValues("Referrer-Policy").Single());
    }

    [Fact]
    public async Task Two_players_play_online_spectators_are_read_only_and_rematch_swaps_seats()
    {
        await using TestServerFactory factory = new(_tempDir);
        await using HubConnection whiteHub = BuildHubConnection(factory);
        await using HubConnection blackHub = BuildHubConnection(factory);
        await using HubConnection spectatorHub = BuildHubConnection(factory);

        TaskCompletionSource<RoomSnapshot> blackSawMove = new();
        blackHub.On<RoomSnapshot>("RoomUpdated", snap =>
        {
            if (snap.Ply == 1)
            {
                blackSawMove.TrySetResult(snap);
            }
        });

        await whiteHub.StartAsync();
        await blackHub.StartAsync();
        await spectatorHub.StartAsync();

        CreateRoomResponse created = await whiteHub.InvokeAsync<CreateRoomResponse>(
            "CreateRoom",
            new CreateRoomRequest(SeatPreference.White));
        Assert.Equal(PlayerSeat.White, created.AssignedSeat);

        JoinRoomResponse joinedBlack = await blackHub.InvokeAsync<JoinRoomResponse>(
            "JoinRoom",
            new JoinRoomRequest(created.RoomCode, null));
        Assert.True(joinedBlack.Found);
        Assert.Equal(PlayerSeat.Black, joinedBlack.AssignedSeat);
        Assert.NotNull(joinedBlack.SeatSecret);

        JoinRoomResponse joinedSpec = await spectatorHub.InvokeAsync<JoinRoomResponse>(
            "JoinRoom",
            new JoinRoomRequest(created.RoomCode, null));
        Assert.Equal(PlayerSeat.Spectator, joinedSpec.AssignedSeat);

        // Spectator cannot submit moves.
        ActionResponse specAttempt = await spectatorHub.InvokeAsync<ActionResponse>(
            "SubmitMove",
            new SubmitMoveRequest(created.RoomCode, "forged-secret", 0, Guid.NewGuid(), new MoveDto("f5", "f6")));
        Assert.False(specAttempt.Accepted);

        // White plays 1. f6.
        Guid move1Id = Guid.NewGuid();
        ActionResponse move1 = await whiteHub.InvokeAsync<ActionResponse>(
            "SubmitMove",
            new SubmitMoveRequest(created.RoomCode, created.SeatSecret, 0, move1Id, new MoveDto("f5", "f6")));
        Assert.True(move1.Accepted);
        Assert.False(move1.WasDuplicate);
        Assert.Equal(1, move1.Snapshot!.Ply);

        RoomSnapshot broadcast = await blackSawMove.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, broadcast.Ply);

        // Idempotent retry with exact same (ExpectedPly, ClientMoveId) succeeds without double-moving.
        ActionResponse retry = await whiteHub.InvokeAsync<ActionResponse>(
            "SubmitMove",
            new SubmitMoveRequest(created.RoomCode, created.SeatSecret, 0, move1Id, new MoveDto("f5", "f6")));
        Assert.True(retry.Accepted);
        Assert.True(retry.WasDuplicate);
        Assert.Equal(1, retry.Snapshot!.Ply);

        // Black resigns and requests rematch -> colors swap cleanly while keeping existing seat secrets!
        ActionResponse resign = await blackHub.InvokeAsync<ActionResponse>(
            "Resign",
            new RoomActionRequest(created.RoomCode, joinedBlack.SeatSecret!));
        Assert.True(resign.Accepted);
        Assert.Equal("Resigned", resign.Snapshot!.Status);
        Assert.Equal("White", resign.Snapshot.Winner);

        RematchResponse rematch = await blackHub.InvokeAsync<RematchResponse>(
            "RequestRematch",
            new RoomActionRequest(created.RoomCode, joinedBlack.SeatSecret!));
        Assert.True(rematch.Accepted);
        Assert.NotNull(rematch.RematchRoomCode);

        JoinRoomResponse formerBlackInRematch = await blackHub.InvokeAsync<JoinRoomResponse>(
            "JoinRoom",
            new JoinRoomRequest(rematch.RematchRoomCode!, joinedBlack.SeatSecret));
        Assert.Equal(PlayerSeat.White, formerBlackInRematch.AssignedSeat);
    }

    [Fact]
    public async Task Cold_start_and_disconnects_preserve_game_across_full_server_restart()
    {
        string roomCode;
        string whiteSecret;
        string blackSecret;

        // Instance 1: create room, join Black, play 2 moves, then dispose (simulating scale-to-zero RAM wipe).
        await using (TestServerFactory factory1 = new(_tempDir))
        {
            await using HubConnection white1 = BuildHubConnection(factory1);
            await using HubConnection black1 = BuildHubConnection(factory1);
            await white1.StartAsync();
            await black1.StartAsync();

            CreateRoomResponse created = await white1.InvokeAsync<CreateRoomResponse>(
                "CreateRoom",
                new CreateRoomRequest(SeatPreference.White));
            roomCode = created.RoomCode;
            whiteSecret = created.SeatSecret;

            JoinRoomResponse joined = await black1.InvokeAsync<JoinRoomResponse>(
                "JoinRoom",
                new JoinRoomRequest(roomCode, null));
            blackSecret = joined.SeatSecret!;

            await white1.InvokeAsync<ActionResponse>(
                "SubmitMove",
                new SubmitMoveRequest(roomCode, whiteSecret, 0, Guid.NewGuid(), new MoveDto("f5", "f6")));
            await black1.InvokeAsync<ActionResponse>(
                "SubmitMove",
                new SubmitMoveRequest(roomCode, blackSecret, 1, Guid.NewGuid(), new MoveDto("e7", "e5")));
        }

        // Instance 2: brand-new host with empty RAM wakes up and reloads from FileRoomStore.
        await using TestServerFactory factory2 = new(_tempDir);
        await using HubConnection white2 = BuildHubConnection(factory2);
        await white2.StartAsync();

        JoinRoomResponse whiteRejoined = await white2.InvokeAsync<JoinRoomResponse>(
            "JoinRoom",
            new JoinRoomRequest(roomCode, whiteSecret));
        Assert.True(whiteRejoined.Found);
        Assert.Equal(PlayerSeat.White, whiteRejoined.AssignedSeat);
        Assert.Equal(2, whiteRejoined.Snapshot!.Ply);
        Assert.True(whiteRejoined.Snapshot.WhiteConnected);
        Assert.False(whiteRejoined.Snapshot.BlackConnected);

        // White plays move 3 while Black is offline.
        ActionResponse move3 = await white2.InvokeAsync<ActionResponse>(
            "SubmitMove",
            new SubmitMoveRequest(roomCode, whiteSecret, 2, Guid.NewGuid(), new MoveDto("f2", "g3")));
        Assert.True(move3.Accepted);
        Assert.Equal(3, move3.Snapshot!.Ply);

        // Black reconnects later and immediately receives ply 3.
        await using HubConnection black2 = BuildHubConnection(factory2);
        await black2.StartAsync();
        JoinRoomResponse blackRejoined = await black2.InvokeAsync<JoinRoomResponse>(
            "JoinRoom",
            new JoinRoomRequest(roomCode, blackSecret));
        Assert.Equal(PlayerSeat.Black, blackRejoined.AssignedSeat);
        Assert.Equal(3, blackRejoined.Snapshot!.Ply);
        Assert.True(blackRejoined.Snapshot.BlackConnected);
    }

    private static HubConnection BuildHubConnection(TestServerFactory factory)
    {
        Uri hubUri = new(factory.Server.BaseAddress, "hubs/game");
        return new HubConnectionBuilder()
            .WithUrl(hubUri, options =>
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler())
            .AddJsonProtocol(options =>
                options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, HexChessJsonContext.Default))
            .Build();
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private sealed class TestServerFactory(string storageDir) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                ServiceDescriptor? existing = services.FirstOrDefault(d => d.ServiceType == typeof(IRoomStore));
                if (existing is not null)
                {
                    services.Remove(existing);
                }

                services.AddSingleton<IRoomStore>(_ => new FileRoomStore(storageDir));
            });
        }
    }
}
