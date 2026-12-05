using HexChess.Contracts;

namespace HexChess.Server.Storage;

/// <summary>
/// Durable JSON document persisted per online room (system of record in Blob Storage or local file store).
/// </summary>
public sealed class StoredRoom
{
    /// <summary>Schema version for forward-compatible migrations.</summary>
    public int SchemaVersion { get; init; } = 1;

    /// <summary>Short shareable room identifier (e.g. <c>7K4M9P</c>).</summary>
    public required string RoomCode { get; init; }

    /// <summary>Base64 SHA-256 hash of White's secret seat token, or <see langword="null"/> if unclaimed.</summary>
    public string? WhiteSeatHash { get; set; }

    /// <summary>Base64 SHA-256 hash of Black's secret seat token, or <see langword="null"/> if unclaimed.</summary>
    public string? BlackSeatHash { get; set; }

    /// <summary>Authoritative ordered move log replayed by both client and server.</summary>
    public List<MoveDto> Moves { get; init; } = [];

    /// <summary>Idempotency key of the most recently committed move.</summary>
    public Guid? LastClientMoveId { get; set; }

    /// <summary>Ply count after the most recently committed move.</summary>
    public int LastAppliedPly { get; set; }

    /// <summary>Optional terminal status overriding board evaluation (resignation or agreed draw).</summary>
    public string? TerminalStatus { get; set; }

    /// <summary>Optional winner (<c>White</c> or <c>Black</c>) when <see cref="TerminalStatus"/> is <c>Resigned</c>.</summary>
    public string? TerminalWinner { get; set; }

    /// <summary>Side currently offering a draw (<c>White</c> or <c>Black</c>), if any.</summary>
    public string? DrawOfferedBy { get; set; }

    /// <summary>Room code created for a rematch, if requested.</summary>
    public string? RematchRoomCode { get; set; }

    /// <summary>Creation timestamp (UTC).</summary>
    public DateTimeOffset CreatedUtc { get; init; }

    /// <summary>Last mutation timestamp (UTC).</summary>
    public DateTimeOffset UpdatedUtc { get; set; }
}
