namespace HexChess.Server.Storage;

/// <summary>
/// Result of reading a room document together with its optimistic-concurrency ETag.
/// </summary>
/// <param name="Room">Deserialized room state.</param>
/// <param name="ETag">Opaque store version tag required by <see cref="IRoomStore.TryUpdateAsync"/>.</param>
public sealed record RoomReadResult(StoredRoom Room, string ETag);

/// <summary>
/// Outcome of an optimistic compare-and-set room update.
/// </summary>
public sealed record RoomWriteResult(bool Succeeded, string? NewETag)
{
    /// <summary>Creates a successful CAS write result.</summary>
    public static RoomWriteResult Success(string etag) => new(true, etag);

    /// <summary>Represents a 412 Precondition Failed conflict requiring reload and retry.</summary>
    public static RoomWriteResult Conflict { get; } = new(false, null);
}

/// <summary>
/// Durable room persistence contract supporting atomic creation and ETag compare-and-set updates.
/// </summary>
public interface IRoomStore
{
    /// <summary>Reads a room and its current ETag, or returns <see langword="null"/> if absent.</summary>
    Task<RoomReadResult?> TryReadAsync(string roomCode, CancellationToken cancellationToken);

    /// <summary>Creates a new room only if <paramref name="room"/> does not already exist (<c>If-None-Match: *</c>).</summary>
    Task<bool> TryCreateAsync(StoredRoom room, CancellationToken cancellationToken);

    /// <summary>Updates a room only if its stored ETag still matches <paramref name="expectedEtag"/> (<c>If-Match</c>).</summary>
    Task<RoomWriteResult> TryUpdateAsync(StoredRoom room, string expectedEtag, CancellationToken cancellationToken);
}
