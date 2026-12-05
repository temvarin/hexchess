using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using HexChess.Contracts;
using HexChess.Domain;
using HexChess.Server.Storage;

namespace HexChess.Server.Rooms;

/// <summary>
/// Server-authoritative coordinator for online rooms.
/// Persists every state change via <see cref="IRoomStore"/> ETag compare-and-set so rooms survive
/// single/double disconnects and container scale-to-zero restarts.
/// </summary>
public sealed class RoomService
{
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int RoomCodeLength = 6;
    private const int MaxCasAttempts = 3;

    private readonly IRoomStore _store;
    private readonly RoomPresenceTracker _presence;
    private readonly TimeProvider _timeProvider;
    private readonly Random _random;
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _roomLocks =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Initializes the room coordinator.</summary>
    public RoomService(
        IRoomStore store,
        RoomPresenceTracker presence,
        TimeProvider timeProvider,
        Random random)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _presence = presence ?? throw new ArgumentNullException(nameof(presence));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        _random = random ?? throw new ArgumentNullException(nameof(random));
    }

    /// <summary>Creates a new private room and returns the creator's seat and secret token.</summary>
    public async Task<CreateRoomResponse> CreateRoomAsync(
        CreateRoomRequest request,
        CancellationToken cancellationToken)
    {
        PlayerSeat creatorSeat = request.PreferredSeat switch
        {
            SeatPreference.White => PlayerSeat.White,
            SeatPreference.Black => PlayerSeat.Black,
            SeatPreference.Random => _random.Next(2) == 0 ? PlayerSeat.White : PlayerSeat.Black,
            _ => PlayerSeat.White
        };

        string seatSecret = GenerateSecretToken();
        string seatHash = HashSecret(seatSecret);
        DateTimeOffset now = _timeProvider.GetUtcNow();

        for (int attempt = 0; attempt < 6; attempt++)
        {
            string code = GenerateRoomCode();
            StoredRoom room = new()
            {
                RoomCode = code,
                WhiteSeatHash = creatorSeat == PlayerSeat.White ? seatHash : null,
                BlackSeatHash = creatorSeat == PlayerSeat.Black ? seatHash : null,
                CreatedUtc = now,
                UpdatedUtc = now
            };

            if (await _store.TryCreateAsync(room, cancellationToken).ConfigureAwait(false))
            {
                return new CreateRoomResponse(code, creatorSeat, seatSecret, BuildSnapshot(room));
            }
        }

        throw new InvalidOperationException("Failed to allocate a unique room code.");
    }

    /// <summary>Joins an existing room, reclaiming an existing seat via token or claiming an open seat.</summary>
    public async Task<JoinRoomResponse> JoinRoomAsync(
        JoinRoomRequest request,
        CancellationToken cancellationToken)
    {
        string code = NormalizeCode(request.RoomCode);
        if (code.Length == 0)
        {
            return new JoinRoomResponse(false, PlayerSeat.Spectator, null, null);
        }

        SemaphoreSlim gate = _roomLocks.GetOrAdd(code, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (int attempt = 0; attempt < MaxCasAttempts; attempt++)
            {
                RoomReadResult? read = await _store.TryReadAsync(code, cancellationToken).ConfigureAwait(false);
                if (read is null)
                {
                    return new JoinRoomResponse(false, PlayerSeat.Spectator, null, null);
                }

                StoredRoom room = read.Room;
                PlayerSeat matched = MatchSeat(room, request.SeatSecret);
                if (matched != PlayerSeat.Spectator)
                {
                    return new JoinRoomResponse(true, matched, request.SeatSecret, BuildSnapshot(room));
                }

                // Claim the first open seat if available; otherwise join as a read-only spectator.
                if (room.WhiteSeatHash is null || room.BlackSeatHash is null)
                {
                    string newSecret = GenerateSecretToken();
                    string newHash = HashSecret(newSecret);
                    PlayerSeat claimedSeat;
                    if (room.WhiteSeatHash is null)
                    {
                        room.WhiteSeatHash = newHash;
                        claimedSeat = PlayerSeat.White;
                    }
                    else
                    {
                        room.BlackSeatHash = newHash;
                        claimedSeat = PlayerSeat.Black;
                    }

                    room.UpdatedUtc = _timeProvider.GetUtcNow();
                    RoomWriteResult write = await _store
                        .TryUpdateAsync(room, read.ETag, cancellationToken)
                        .ConfigureAwait(false);

                    if (write.Succeeded)
                    {
                        return new JoinRoomResponse(true, claimedSeat, newSecret, BuildSnapshot(room));
                    }

                    continue;
                }

                return new JoinRoomResponse(true, PlayerSeat.Spectator, null, BuildSnapshot(room));
            }

            return new JoinRoomResponse(false, PlayerSeat.Spectator, null, null);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Loads the current snapshot for a room without modifying seat claims.</summary>
    public async Task<RoomSnapshot?> GetSnapshotAsync(string roomCode, CancellationToken cancellationToken)
    {
        string code = NormalizeCode(roomCode);
        if (code.Length == 0)
        {
            return null;
        }

        RoomReadResult? read = await _store.TryReadAsync(code, cancellationToken).ConfigureAwait(false);
        return read is null ? null : BuildSnapshot(read.Room);
    }

    /// <summary>
    /// Validates and commits a move idempotently using <see cref="SubmitMoveRequest.ExpectedPly"/>
    /// and <see cref="SubmitMoveRequest.ClientMoveId"/>.
    /// </summary>
    public Task<ActionResponse> SubmitMoveAsync(SubmitMoveRequest request, CancellationToken cancellationToken) =>
        MutateRoomAsync(
            request.RoomCode,
            request.SeatSecret,
            (room, seat) =>
            {
                // Idempotent replay check: return success without duplicating the move (DDIA ch12 p.528).
                if (room.LastClientMoveId == request.ClientMoveId &&
                    request.ExpectedPly == room.LastAppliedPly - 1)
                {
                    return (MutationOutcome.Duplicate, null);
                }

                if (room.Moves.Count != request.ExpectedPly)
                {
                    return (MutationOutcome.Rejected, "Position has already advanced.");
                }

                if (!TryParseDomainMove(request.Move, out Move domainMove))
                {
                    return (MutationOutcome.Rejected, "Malformed move coordinates.");
                }

                if (room.TerminalStatus is not null)
                {
                    return (MutationOutcome.Rejected, "Game has already ended.");
                }

                GameState state = ReplayGame(room.Moves);
                if (state.Result.IsGameOver)
                {
                    return (MutationOutcome.Rejected, "Game has already ended.");
                }

                PieceColor expectedColor = seat == PlayerSeat.White ? PieceColor.White : PieceColor.Black;
                if (state.SideToMove != expectedColor)
                {
                    return (MutationOutcome.Rejected, "It is not your turn.");
                }

                if (!state.TryApplyMove(domainMove, out _))
                {
                    return (MutationOutcome.Rejected, "Illegal move.");
                }

                room.Moves.Add(request.Move);
                room.LastClientMoveId = request.ClientMoveId;
                room.LastAppliedPly = room.Moves.Count;
                room.DrawOfferedBy = null;
                room.UpdatedUtc = _timeProvider.GetUtcNow();
                return (MutationOutcome.Commit, null);
            },
            cancellationToken);

    /// <summary>Records a draw offer from the calling seat.</summary>
    public Task<ActionResponse> OfferDrawAsync(RoomActionRequest request, CancellationToken cancellationToken) =>
        MutateRoomAsync(
            request.RoomCode,
            request.SeatSecret,
            (room, seat) =>
            {
                if (IsTerminal(room))
                {
                    return (MutationOutcome.Rejected, "Game has already ended.");
                }

                room.DrawOfferedBy = seat.ToString();
                room.UpdatedUtc = _timeProvider.GetUtcNow();
                return (MutationOutcome.Commit, null);
            },
            cancellationToken);

    /// <summary>Accepts an opponent's pending draw offer.</summary>
    public Task<ActionResponse> AcceptDrawAsync(RoomActionRequest request, CancellationToken cancellationToken) =>
        MutateRoomAsync(
            request.RoomCode,
            request.SeatSecret,
            (room, seat) =>
            {
                if (IsTerminal(room))
                {
                    return (MutationOutcome.Rejected, "Game has already ended.");
                }

                string opponent = seat == PlayerSeat.White ? nameof(PlayerSeat.Black) : nameof(PlayerSeat.White);
                if (!string.Equals(room.DrawOfferedBy, opponent, StringComparison.Ordinal))
                {
                    return (MutationOutcome.Rejected, "No pending draw offer from opponent.");
                }

                room.TerminalStatus = nameof(GameStatus.AgreedDraw);
                room.TerminalWinner = null;
                room.DrawOfferedBy = null;
                room.UpdatedUtc = _timeProvider.GetUtcNow();
                return (MutationOutcome.Commit, null);
            },
            cancellationToken);

    /// <summary>Declines a pending draw offer.</summary>
    public Task<ActionResponse> DeclineDrawAsync(RoomActionRequest request, CancellationToken cancellationToken) =>
        MutateRoomAsync(
            request.RoomCode,
            request.SeatSecret,
            (room, _) =>
            {
                room.DrawOfferedBy = null;
                room.UpdatedUtc = _timeProvider.GetUtcNow();
                return (MutationOutcome.Commit, null);
            },
            cancellationToken);

    /// <summary>Resigns the game in favor of the opponent.</summary>
    public Task<ActionResponse> ResignAsync(RoomActionRequest request, CancellationToken cancellationToken) =>
        MutateRoomAsync(
            request.RoomCode,
            request.SeatSecret,
            (room, seat) =>
            {
                if (IsTerminal(room))
                {
                    return (MutationOutcome.Rejected, "Game has already ended.");
                }

                room.TerminalStatus = nameof(GameStatus.Resigned);
                room.TerminalWinner = seat == PlayerSeat.White ? nameof(PieceColor.Black) : nameof(PieceColor.White);
                room.DrawOfferedBy = null;
                room.UpdatedUtc = _timeProvider.GetUtcNow();
                return (MutationOutcome.Commit, null);
            },
            cancellationToken);

    /// <summary>Creates (or returns) a linked rematch room with colors swapped.</summary>
    public async Task<RematchResponse> RequestRematchAsync(RoomActionRequest request, CancellationToken cancellationToken)
    {
        string code = NormalizeCode(request.RoomCode);
        if (code.Length == 0)
        {
            return new RematchResponse(false, null, "Room not found.");
        }

        SemaphoreSlim gate = _roomLocks.GetOrAdd(code, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            RoomReadResult? read = await _store.TryReadAsync(code, cancellationToken).ConfigureAwait(false);
            if (read is null)
            {
                return new RematchResponse(false, null, "Room not found.");
            }

            StoredRoom room = read.Room;
            if (MatchSeat(room, request.SeatSecret) == PlayerSeat.Spectator)
            {
                return new RematchResponse(false, null, "Only seated players can request a rematch.");
            }

            if (!string.IsNullOrEmpty(room.RematchRoomCode))
            {
                return new RematchResponse(true, room.RematchRoomCode, null);
            }

            // Swap colors so both players keep their existing browser seatSecrets in the new room!
            DateTimeOffset now = _timeProvider.GetUtcNow();
            string? nextCode = null;
            for (int i = 0; i < 6; i++)
            {
                string candidate = GenerateRoomCode();
                StoredRoom nextRoom = new()
                {
                    RoomCode = candidate,
                    WhiteSeatHash = room.BlackSeatHash,
                    BlackSeatHash = room.WhiteSeatHash,
                    CreatedUtc = now,
                    UpdatedUtc = now
                };

                if (await _store.TryCreateAsync(nextRoom, cancellationToken).ConfigureAwait(false))
                {
                    nextCode = candidate;
                    break;
                }
            }

            if (nextCode is null)
            {
                return new RematchResponse(false, null, "Could not allocate rematch room.");
            }

            room.RematchRoomCode = nextCode;
            room.UpdatedUtc = now;
            await _store.TryUpdateAsync(room, read.ETag, cancellationToken).ConfigureAwait(false);
            return new RematchResponse(true, nextCode, null);
        }
        finally
        {
            gate.Release();
        }
    }

    private enum MutationOutcome
    {
        Commit,
        Duplicate,
        Rejected
    }

    private async Task<ActionResponse> MutateRoomAsync(
        string rawRoomCode,
        string seatSecret,
        Func<StoredRoom, PlayerSeat, (MutationOutcome Outcome, string? Error)> mutate,
        CancellationToken cancellationToken)
    {
        string code = NormalizeCode(rawRoomCode);
        if (code.Length == 0)
        {
            return new ActionResponse(false, false, "Room not found.", null);
        }

        SemaphoreSlim gate = _roomLocks.GetOrAdd(code, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (int attempt = 0; attempt < MaxCasAttempts; attempt++)
            {
                RoomReadResult? read = await _store.TryReadAsync(code, cancellationToken).ConfigureAwait(false);
                if (read is null)
                {
                    return new ActionResponse(false, false, "Room not found.", null);
                }

                StoredRoom room = read.Room;
                PlayerSeat seat = MatchSeat(room, seatSecret);
                if (seat == PlayerSeat.Spectator)
                {
                    return new ActionResponse(false, false, "Unauthorized seat token.", BuildSnapshot(room));
                }

                (MutationOutcome outcome, string? error) = mutate(room, seat);
                if (outcome == MutationOutcome.Duplicate)
                {
                    return new ActionResponse(true, true, null, BuildSnapshot(room));
                }

                if (outcome == MutationOutcome.Rejected)
                {
                    return new ActionResponse(false, false, error, BuildSnapshot(room));
                }

                RoomWriteResult write = await _store
                    .TryUpdateAsync(room, read.ETag, cancellationToken)
                    .ConfigureAwait(false);

                if (write.Succeeded)
                {
                    return new ActionResponse(true, false, null, BuildSnapshot(room));
                }
            }

            return new ActionResponse(false, false, "Concurrent update conflict; please retry.", null);
        }
        finally
        {
            gate.Release();
        }
    }

    private RoomSnapshot BuildSnapshot(StoredRoom room)
    {
        GameState state = ReplayGame(room.Moves);
        string status = room.TerminalStatus ?? state.Result.Status.ToString();
        string? winner = room.TerminalStatus is not null
            ? room.TerminalWinner
            : state.Result.Winner?.ToString();

        (bool whiteConnected, bool blackConnected) = _presence.GetConnectedSeats(room.RoomCode);

        return new RoomSnapshot(
            room.RoomCode,
            room.SchemaVersion,
            room.Moves.Count,
            room.Moves,
            status,
            winner,
            room.WhiteSeatHash is not null,
            room.BlackSeatHash is not null,
            whiteConnected,
            blackConnected,
            room.DrawOfferedBy,
            room.RematchRoomCode,
            room.UpdatedUtc);
    }

    private static bool IsTerminal(StoredRoom room) =>
        room.TerminalStatus is not null || ReplayGame(room.Moves).Result.IsGameOver;

    private static GameState ReplayGame(List<MoveDto> moveDtos)
    {
        List<Move> moves = new(moveDtos.Count);
        foreach (MoveDto dto in moveDtos)
        {
            if (TryParseDomainMove(dto, out Move move))
            {
                moves.Add(move);
            }
        }

        return GameState.FromMoves(moves);
    }

    private static bool TryParseDomainMove(MoveDto dto, out Move move)
    {
        move = default;
        if (!Hex.TryParse(dto.From, out Hex from) || !Hex.TryParse(dto.To, out Hex to))
        {
            return false;
        }

        PieceKind? promotion = null;
        if (!string.IsNullOrEmpty(dto.Promotion))
        {
            promotion = char.ToUpperInvariant(dto.Promotion[0]) switch
            {
                'Q' => PieceKind.Queen,
                'R' => PieceKind.Rook,
                'B' => PieceKind.Bishop,
                'N' => PieceKind.Knight,
                _ => null
            };
            if (!promotion.HasValue)
            {
                return false;
            }
        }

        move = new Move(from, to, promotion);
        return true;
    }

    private static PlayerSeat MatchSeat(StoredRoom room, string? seatSecret)
    {
        if (string.IsNullOrWhiteSpace(seatSecret))
        {
            return PlayerSeat.Spectator;
        }

        string hash = HashSecret(seatSecret);
        if (room.WhiteSeatHash is not null && FixedTimeEquals(room.WhiteSeatHash, hash))
        {
            return PlayerSeat.White;
        }

        if (room.BlackSeatHash is not null && FixedTimeEquals(room.BlackSeatHash, hash))
        {
            return PlayerSeat.Black;
        }

        return PlayerSeat.Spectator;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        byte[] aBytes = Encoding.UTF8.GetBytes(a);
        byte[] bBytes = Encoding.UTF8.GetBytes(b);
        return CryptographicOperations.FixedTimeEquals(aBytes, bBytes);
    }

    private static string HashSecret(string secret) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret)));

    private static string GenerateSecretToken()
    {
        Span<byte> bytes = stackalloc byte[24];
        RandomNumberGenerator.Fill(bytes);
        return Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    }

    private string GenerateRoomCode()
    {
        Span<char> chars = stackalloc char[RoomCodeLength];
        for (int i = 0; i < RoomCodeLength; i++)
        {
            chars[i] = CodeAlphabet[_random.Next(CodeAlphabet.Length)];
        }

        return new string(chars);
    }

    private static string NormalizeCode(string raw) =>
        string.Concat(raw.Where(char.IsLetterOrDigit)).ToUpperInvariant();
}
