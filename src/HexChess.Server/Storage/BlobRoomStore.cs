using System.Net;
using System.Text.Json;
using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;

namespace HexChess.Server.Storage;

/// <summary>
/// Azure Blob Storage <see cref="IRoomStore"/> using HTTP ETag compare-and-set (<c>If-None-Match</c> / <c>If-Match</c>)
/// over <c>rooms/{code}.json</c> with Managed Identity authentication.
/// </summary>
public sealed class BlobRoomStore : IRoomStore
{
    private readonly BlobContainerClient _container;

    /// <summary>Initializes the Blob store against the <c>rooms</c> container client.</summary>
    public BlobRoomStore(BlobContainerClient container)
    {
        _container = container ?? throw new ArgumentNullException(nameof(container));
    }

    /// <inheritdoc />
    public async Task<RoomReadResult?> TryReadAsync(string roomCode, CancellationToken cancellationToken)
    {
        BlobClient blob = GetBlobClient(roomCode);
        try
        {
            Response<BlobDownloadResult> response = await blob.DownloadContentAsync(cancellationToken).ConfigureAwait(false);
            StoredRoom room = JsonSerializer.Deserialize(
                response.Value.Content.ToMemory().Span,
                StoredRoomJsonContext.Default.StoredRoom)!;
            return new RoomReadResult(room, response.Value.Details.ETag.ToString());
        }
        catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public async Task<bool> TryCreateAsync(StoredRoom room, CancellationToken cancellationToken)
    {
        BlobClient blob = GetBlobClient(room.RoomCode);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(room, StoredRoomJsonContext.Default.StoredRoom);

        BlobUploadOptions options = new()
        {
            Conditions = new BlobRequestConditions { IfNoneMatch = ETag.All },
            HttpHeaders = new BlobHttpHeaders { ContentType = "application/json" }
        };

        try
        {
            await blob.UploadAsync(BinaryData.FromBytes(bytes), options, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.PreconditionFailed)
        {
            return false;
        }
    }

    /// <inheritdoc />
    public async Task<RoomWriteResult> TryUpdateAsync(
        StoredRoom room,
        string expectedEtag,
        CancellationToken cancellationToken)
    {
        BlobClient blob = GetBlobClient(room.RoomCode);
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(room, StoredRoomJsonContext.Default.StoredRoom);

        BlobUploadOptions options = new()
        {
            Conditions = new BlobRequestConditions { IfMatch = new ETag(expectedEtag) },
            HttpHeaders = new BlobHttpHeaders { ContentType = "application/json" }
        };

        try
        {
            Response<BlobContentInfo> response = await blob
                .UploadAsync(BinaryData.FromBytes(bytes), options, cancellationToken)
                .ConfigureAwait(false);
            return RoomWriteResult.Success(response.Value.ETag.ToString());
        }
        catch (RequestFailedException ex) when (ex.Status == (int)HttpStatusCode.PreconditionFailed)
        {
            return RoomWriteResult.Conflict;
        }
    }

    private BlobClient GetBlobClient(string roomCode)
    {
        string normalized = string.Concat(roomCode.Where(char.IsLetterOrDigit)).ToUpperInvariant();
        return _container.GetBlobClient($"{normalized}.json");
    }
}
