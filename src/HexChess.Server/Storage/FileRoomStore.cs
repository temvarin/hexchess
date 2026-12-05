using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;

namespace HexChess.Server.Storage;

/// <summary>
/// Local development <see cref="IRoomStore"/> persisting room JSON documents under <c>.dev-data/rooms/</c>
/// with SHA-256 content ETags so server restarts preserve games identically to Azure Blob Storage.
/// </summary>
public sealed class FileRoomStore : IRoomStore
{
    private readonly string _directory;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _fileLocks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes the file-backed store rooted at <paramref name="directory"/>.</summary>
    public FileRoomStore(string directory)
    {
        _directory = directory;
        Directory.CreateDirectory(_directory);
    }

    /// <inheritdoc />
    public async Task<RoomReadResult?> TryReadAsync(string roomCode, CancellationToken cancellationToken)
    {
        string path = GetSafePath(roomCode);
        SemaphoreSlim gate = _fileLocks.GetOrAdd(roomCode, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            byte[] bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            StoredRoom room = JsonSerializer.Deserialize(bytes, StoredRoomJsonContext.Default.StoredRoom)!;
            return new RoomReadResult(room, ComputeETag(bytes));
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> TryCreateAsync(StoredRoom room, CancellationToken cancellationToken)
    {
        string path = GetSafePath(room.RoomCode);
        SemaphoreSlim gate = _fileLocks.GetOrAdd(room.RoomCode, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(path))
            {
                return false;
            }

            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(room, StoredRoomJsonContext.Default.StoredRoom);
            await AtomicWriteAsync(path, bytes, cancellationToken).ConfigureAwait(false);
            return true;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<RoomWriteResult> TryUpdateAsync(
        StoredRoom room,
        string expectedEtag,
        CancellationToken cancellationToken)
    {
        string path = GetSafePath(room.RoomCode);
        SemaphoreSlim gate = _fileLocks.GetOrAdd(room.RoomCode, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(path))
            {
                return RoomWriteResult.Conflict;
            }

            byte[] currentBytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(ComputeETag(currentBytes), expectedEtag, StringComparison.Ordinal))
            {
                return RoomWriteResult.Conflict;
            }

            byte[] nextBytes = JsonSerializer.SerializeToUtf8Bytes(room, StoredRoomJsonContext.Default.StoredRoom);
            await AtomicWriteAsync(path, nextBytes, cancellationToken).ConfigureAwait(false);
            return RoomWriteResult.Success(ComputeETag(nextBytes));
        }
        finally
        {
            gate.Release();
        }
    }

    private string GetSafePath(string roomCode)
    {
        string sanitized = string.Concat(roomCode.Where(char.IsLetterOrDigit));
        if (string.IsNullOrEmpty(sanitized))
        {
            throw new ArgumentException("Invalid room code.", nameof(roomCode));
        }

        return Path.Combine(_directory, $"{sanitized.ToUpperInvariant()}.json");
    }

    private static async Task AtomicWriteAsync(string targetPath, byte[] bytes, CancellationToken cancellationToken)
    {
        string tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(tempPath, bytes, cancellationToken).ConfigureAwait(false);
        File.Move(tempPath, targetPath, overwrite: true);
    }

    private static string ComputeETag(byte[] bytes) =>
        $"\"{Convert.ToHexString(SHA256.HashData(bytes))}\"";
}
