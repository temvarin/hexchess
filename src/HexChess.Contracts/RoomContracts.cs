namespace HexChess.Contracts;

/// <summary>
/// Preferred side when creating an online room.
/// </summary>
public enum SeatPreference
{
    /// <summary>Creator plays White.</summary>
    White = 0,

    /// <summary>Creator plays Black.</summary>
    Black = 1,

    /// <summary>Server assigns White or Black at random.</summary>
    Random = 2
}

/// <summary>
/// Role held by a participant in an online room.
/// </summary>
public enum PlayerSeat
{
    /// <summary>Read-only observer.</summary>
    Spectator = 0,

    /// <summary>Controls the White army.</summary>
    White = 1,

    /// <summary>Controls the Black army.</summary>
    Black = 2
}

/// <summary>
/// Wire representation of a single move.
/// </summary>
/// <param name="From">Origin notation (e.g. <c>f5</c>).</param>
/// <param name="To">Destination notation (e.g. <c>f6</c>).</param>
/// <param name="Promotion">Optional promoted piece letter (<c>Q</c>, <c>R</c>, <c>B</c>, <c>N</c>).</param>
public sealed record MoveDto(string From, string To, string? Promotion = null);

/// <summary>
/// Authoritative snapshot of an online room broadcast over SignalR and returned by room actions.
/// </summary>
public sealed record RoomSnapshot(
    string RoomCode,
    int SchemaVersion,
    int Ply,
    IReadOnlyList<MoveDto> Moves,
    string Status,
    string? Winner,
    bool WhiteClaimed,
    bool BlackClaimed,
    bool WhiteConnected,
    bool BlackConnected,
    string? DrawOfferedBy,
    string? RematchRoomCode,
    DateTimeOffset UpdatedUtc);

/// <summary>Request to create a new private online room.</summary>
public sealed record CreateRoomRequest(SeatPreference PreferredSeat);

/// <summary>Response returned to the creator containing their secret seat token.</summary>
public sealed record CreateRoomResponse(
    string RoomCode,
    PlayerSeat AssignedSeat,
    string SeatSecret,
    RoomSnapshot Snapshot);

/// <summary>Request to join or reconnect to an existing online room.</summary>
public sealed record JoinRoomRequest(string RoomCode, string? SeatSecret);

/// <summary>Response returned when joining or reconnecting to a room.</summary>
public sealed record JoinRoomResponse(
    bool Found,
    PlayerSeat AssignedSeat,
    string? SeatSecret,
    RoomSnapshot? Snapshot);

/// <summary>
/// Idempotent move submission carrying optimistic ply expectation and deduplication key.
/// </summary>
public sealed record SubmitMoveRequest(
    string RoomCode,
    string SeatSecret,
    int ExpectedPly,
    Guid ClientMoveId,
    MoveDto Move);

/// <summary>Request for non-move seat actions (resign, draw offer/response, rematch).</summary>
public sealed record RoomActionRequest(string RoomCode, string SeatSecret);

/// <summary>Result of a room mutation request.</summary>
public sealed record ActionResponse(
    bool Accepted,
    bool WasDuplicate,
    string? Error,
    RoomSnapshot? Snapshot);

/// <summary>Result of requesting a rematch room.</summary>
public sealed record RematchResponse(
    bool Accepted,
    string? RematchRoomCode,
    string? Error);
