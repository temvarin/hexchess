using HexChess.Contracts;
using HexChess.Server.Storage;

namespace HexChess.Server.Tests;

public sealed class RoomStoreContractTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"hexchess-store-{Guid.NewGuid():N}");

    [Theory]
    [InlineData("memory")]
    [InlineData("file")]
    public async Task Store_enforces_create_if_absent_and_etag_compare_and_set(string kind)
    {
        IRoomStore store = kind == "memory" ? new InMemoryRoomStore() : new FileRoomStore(_tempDir);
        DateTimeOffset now = new(2026, 12, 5, 10, 0, 0, TimeSpan.Zero);

        StoredRoom room = new()
        {
            RoomCode = "ABC123",
            WhiteSeatHash = "hash-w",
            CreatedUtc = now,
            UpdatedUtc = now
        };

        Assert.True(await store.TryCreateAsync(room, CancellationToken.None));
        Assert.False(await store.TryCreateAsync(room, CancellationToken.None));

        RoomReadResult? firstRead = await store.TryReadAsync("ABC123", CancellationToken.None);
        Assert.NotNull(firstRead);

        // Concurrent writer updates first.
        firstRead.Room.Moves.Add(new MoveDto("f5", "f6"));
        RoomWriteResult winner = await store.TryUpdateAsync(firstRead.Room, firstRead.ETag, CancellationToken.None);
        Assert.True(winner.Succeeded);
        Assert.NotEqual(firstRead.ETag, winner.NewETag);

        // Stale writer using old ETag must fail with Conflict (412 semantics).
        RoomWriteResult stale = await store.TryUpdateAsync(firstRead.Room, firstRead.ETag, CancellationToken.None);
        Assert.False(stale.Succeeded);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
