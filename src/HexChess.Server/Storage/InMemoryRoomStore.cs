using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace HexChess.Server.Storage;

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(StoredRoom))]
internal partial class StoredRoomJsonContext : JsonSerializerContext;

/// <summary>
/// Thread-safe in-memory <see cref="IRoomStore"/> implementing exact ETag compare-and-set semantics for tests.
/// </summary>
public sealed class InMemoryRoomStore : IRoomStore
{
    private readonly Lock _gate = new();
    private readonly ConcurrentDictionary<string, (string Json, string ETag)> _entries =
        new(StringComparer.OrdinalIgnoreCase);

    private long _etagCounter;

    /// <inheritdoc />
    public Task<RoomReadResult?> TryReadAsync(string roomCode, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_entries.TryGetValue(roomCode, out (string Json, string ETag) entry))
        {
            return Task.FromResult<RoomReadResult?>(null);
        }

        StoredRoom room = JsonSerializer.Deserialize(entry.Json, StoredRoomJsonContext.Default.StoredRoom)!;
        return Task.FromResult<RoomReadResult?>(new RoomReadResult(room, entry.ETag));
    }

    /// <inheritdoc />
    public Task<bool> TryCreateAsync(StoredRoom room, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string json = JsonSerializer.Serialize(room, StoredRoomJsonContext.Default.StoredRoom);

        lock (_gate)
        {
            if (_entries.ContainsKey(room.RoomCode))
            {
                return Task.FromResult(false);
            }

            string etag = $"\"mem-{Interlocked.Increment(ref _etagCounter)}\"";
            _entries[room.RoomCode] = (json, etag);
            return Task.FromResult(true);
        }
    }

    /// <inheritdoc />
    public Task<RoomWriteResult> TryUpdateAsync(StoredRoom room, string expectedEtag, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        string json = JsonSerializer.Serialize(room, StoredRoomJsonContext.Default.StoredRoom);

        lock (_gate)
        {
            if (!_entries.TryGetValue(room.RoomCode, out (string Json, string ETag) existing) ||
                !string.Equals(existing.ETag, expectedEtag, StringComparison.Ordinal))
            {
                return Task.FromResult(RoomWriteResult.Conflict);
            }

            string newEtag = $"\"mem-{Interlocked.Increment(ref _etagCounter)}\"";
            _entries[room.RoomCode] = (json, newEtag);
            return Task.FromResult(RoomWriteResult.Success(newEtag));
        }
    }
}
