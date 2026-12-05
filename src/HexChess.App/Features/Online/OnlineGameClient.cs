using HexChess.App.Infrastructure;
using HexChess.Contracts;
using HexChess.Domain;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;

namespace HexChess.App.Features.Online;

/// <summary>
/// SignalR multiplayer client handling silent server warm-up, cold-start detection,
/// automatic reconnect catch-up, seat token persistence, and idempotent move submission.
/// </summary>
public sealed class OnlineGameClient : IAsyncDisposable
{
    private const string SeatStoragePrefix = "hexchess.seat.";
    private static readonly TimeSpan ColdStartThreshold = TimeSpan.FromMilliseconds(2500);

    private readonly NavigationManager _nav;
    private readonly HttpClient _http;
    private readonly IBrowserInterop _browser;
    private readonly TimeProvider _timeProvider;
    private HubConnection? _hub;
    private string? _activeRoomCode;
    private string? _seatSecret;

    /// <summary>Initializes the online multiplayer client.</summary>
    public OnlineGameClient(
        NavigationManager nav,
        HttpClient http,
        IBrowserInterop browser,
        TimeProvider timeProvider)
    {
        _nav = nav ?? throw new ArgumentNullException(nameof(nav));
        _http = http ?? throw new ArgumentNullException(nameof(http));
        _browser = browser ?? throw new ArgumentNullException(nameof(browser));
        _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    }

    /// <summary>Latest authoritative room snapshot received from the server.</summary>
    public RoomSnapshot? Snapshot { get; private set; }

    /// <summary>Current board state replayed deterministically from <see cref="Snapshot"/>.</summary>
    public GameState GameState { get; private set; } = GameState.CreateInitial();

    /// <summary>Seat assigned to this browser in the active room.</summary>
    public PlayerSeat AssignedSeat { get; private set; } = PlayerSeat.Spectator;

    /// <summary>True when connecting to a scaled-to-zero server takes longer than 2.5s.</summary>
    public bool IsWakingServer { get; private set; }

    /// <summary>True while SignalR is automatically reconnecting after a network drop.</summary>
    public bool IsReconnecting { get; private set; }

    /// <summary>True if the requested room was not found or expired.</summary>
    public bool NotFound { get; private set; }

    /// <summary>Last user-facing error message, if any.</summary>
    public string? LastError { get; private set; }

    /// <summary>True if the viewer holds an active seat and it is their turn to move.</summary>
    public bool CanPlayMove =>
        Snapshot is not null &&
        AssignedSeat != PlayerSeat.Spectator &&
        Snapshot.Status is nameof(GameStatus.InProgress) or nameof(GameStatus.Check) &&
        !GameState.Result.IsGameOver &&
        ((AssignedSeat == PlayerSeat.White && GameState.SideToMove == PieceColor.White) ||
         (AssignedSeat == PlayerSeat.Black && GameState.SideToMove == PieceColor.Black));

    /// <summary>Raised whenever connection status, room snapshot, or game state updates.</summary>
    public event Action? Changed;

    /// <summary>
    /// Fires a lightweight background <c>/healthz</c> ping to wake a scaled-to-zero container early
    /// while the user picks options in the online lobby.
    /// </summary>
    public async Task WarmUpServerAsync()
    {
        try
        {
            await _http.GetAsync("healthz").ConfigureAwait(false);
        }
        catch
        {
            // Warm-up failure is non-fatal; actual connection attempt reports status cleanly.
        }
    }

    /// <summary>Creates a new private room and returns its 6-character code.</summary>
    public async Task<string?> CreateRoomAsync(SeatPreference preference)
    {
        LastError = null;
        await EnsureConnectedAsync().ConfigureAwait(false);
        if (_hub is null)
        {
            return null;
        }

        CreateRoomResponse response = await _hub
            .InvokeAsync<CreateRoomResponse>("CreateRoom", new CreateRoomRequest(preference))
            .ConfigureAwait(false);

        _activeRoomCode = response.RoomCode;
        _seatSecret = response.SeatSecret;
        AssignedSeat = response.AssignedSeat;
        await _browser.SetStorageItemAsync($"{SeatStoragePrefix}{response.RoomCode}", response.SeatSecret).ConfigureAwait(false);
        ApplySnapshot(response.Snapshot);
        return response.RoomCode;
    }

    /// <summary>Joins or reconnects to <paramref name="roomCode"/>, reclaiming any saved seat token.</summary>
    public async Task JoinRoomAsync(string roomCode)
    {
        NotFound = false;
        LastError = null;
        _activeRoomCode = roomCode.Trim().ToUpperInvariant();
        _seatSecret = await _browser.GetStorageItemAsync($"{SeatStoragePrefix}{_activeRoomCode}").ConfigureAwait(false);

        await EnsureConnectedAsync().ConfigureAwait(false);
        await JoinActiveRoomOnHubAsync().ConfigureAwait(false);
    }

    /// <summary>Submits a move idempotently for the current ply.</summary>
    public async Task<bool> SubmitMoveAsync(Move move)
    {
        if (_hub is null || Snapshot is null || _seatSecret is null || !CanPlayMove)
        {
            return false;
        }

        string? promo = move.Promotion.HasValue
            ? new Piece(PieceColor.White, move.Promotion.Value).ToPieceLetter().ToString()
            : null;
        SubmitMoveRequest request = new(
            Snapshot.RoomCode,
            _seatSecret,
            Snapshot.Ply,
            Guid.NewGuid(),
            new MoveDto(move.From.ToNotation(), move.To.ToNotation(), promo));

        ActionResponse response = await InvokeWithSingleRetryAsync(
            () => _hub.InvokeAsync<ActionResponse>("SubmitMove", request),
            request).ConfigureAwait(false);

        if (response.Snapshot is not null)
        {
            ApplySnapshot(response.Snapshot);
        }

        if (!response.Accepted)
        {
            LastError = response.Error;
            Changed?.Invoke();
        }

        return response.Accepted;
    }

    /// <summary>Offers a draw to the opponent.</summary>
    public Task OfferDrawAsync() => InvokeSeatActionAsync("OfferDraw");

    /// <summary>Accepts a pending draw offer.</summary>
    public Task AcceptDrawAsync() => InvokeSeatActionAsync("AcceptDraw");

    /// <summary>Declines a pending draw offer.</summary>
    public Task DeclineDrawAsync() => InvokeSeatActionAsync("DeclineDraw");

    /// <summary>Resigns the current online game.</summary>
    public Task ResignAsync() => InvokeSeatActionAsync("Resign");

    /// <summary>Requests or navigates to a rematch room, carrying the seat token into the new room.</summary>
    public async Task<string?> RequestRematchAsync()
    {
        if (_hub is null || Snapshot is null || _seatSecret is null)
        {
            return null;
        }

        RematchResponse res = await _hub
            .InvokeAsync<RematchResponse>("RequestRematch", new RoomActionRequest(Snapshot.RoomCode, _seatSecret))
            .ConfigureAwait(false);

        if (res.Accepted && !string.IsNullOrEmpty(res.RematchRoomCode))
        {
            await _browser
                .SetStorageItemAsync($"{SeatStoragePrefix}{res.RematchRoomCode}", _seatSecret)
                .ConfigureAwait(false);
            return res.RematchRoomCode;
        }

        LastError = res.Error;
        Changed?.Invoke();
        return null;
    }

    /// <summary>Saves the current seat token for a rematch room created by the opponent.</summary>
    public async Task CarrySeatToRematchAsync(string rematchCode)
    {
        if (!string.IsNullOrEmpty(_seatSecret))
        {
            await _browser
                .SetStorageItemAsync($"{SeatStoragePrefix}{rematchCode}", _seatSecret)
                .ConfigureAwait(false);
        }
    }

    private async Task InvokeSeatActionAsync(string hubMethod)
    {
        if (_hub is null || Snapshot is null || _seatSecret is null)
        {
            return;
        }

        ActionResponse res = await _hub
            .InvokeAsync<ActionResponse>(hubMethod, new RoomActionRequest(Snapshot.RoomCode, _seatSecret))
            .ConfigureAwait(false);

        if (res.Snapshot is not null)
        {
            ApplySnapshot(res.Snapshot);
        }

        if (!res.Accepted)
        {
            LastError = res.Error;
            Changed?.Invoke();
        }
    }

    private async Task<ActionResponse> InvokeWithSingleRetryAsync(
        Func<Task<ActionResponse>> firstTry,
        SubmitMoveRequest request)
    {
        try
        {
            return await firstTry().ConfigureAwait(false);
        }
        catch when (_hub is not null)
        {
            // Re-submit with the exact same ClientMoveId after transient socket disruption (ADR-0003).
            await EnsureConnectedAsync().ConfigureAwait(false);
            return await _hub.InvokeAsync<ActionResponse>("SubmitMove", request).ConfigureAwait(false);
        }
    }

    private async Task EnsureConnectedAsync()
    {
        if (_hub is { State: HubConnectionState.Connected })
        {
            return;
        }

        if (_hub is null)
        {
            Uri hubUri = _nav.ToAbsoluteUri("hubs/game");
            _hub = new HubConnectionBuilder()
                .WithUrl(hubUri)
                .AddJsonProtocol(options =>
                    options.PayloadSerializerOptions.TypeInfoResolverChain.Insert(0, HexChessJsonContext.Default))
                .WithAutomaticReconnect([
                    TimeSpan.Zero,
                    TimeSpan.FromSeconds(2),
                    TimeSpan.FromSeconds(5),
                    TimeSpan.FromSeconds(10)
                ])
                .Build();

            _hub.On<RoomSnapshot>("RoomUpdated", ApplySnapshot);
            _hub.Reconnecting += _ =>
            {
                IsReconnecting = true;
                Changed?.Invoke();
                return Task.CompletedTask;
            };
            _hub.Reconnected += async _ =>
            {
                IsReconnecting = false;
                await JoinActiveRoomOnHubAsync().ConfigureAwait(false);
            };
            _hub.Closed += _ =>
            {
                IsReconnecting = false;
                Changed?.Invoke();
                return Task.CompletedTask;
            };
        }

        using CancellationTokenSource wakeTimerCts = new();
        Task wakeTask = ShowWakingAfterDelayAsync(wakeTimerCts.Token);

        try
        {
            using CancellationTokenSource connectTimeout = new(TimeSpan.FromSeconds(30), _timeProvider);
            await _hub.StartAsync(connectTimeout.Token).ConfigureAwait(false);
        }
        finally
        {
            await wakeTimerCts.CancelAsync().ConfigureAwait(false);
            IsWakingServer = false;
            try
            {
                await wakeTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected cancellation when connection finishes before threshold.
            }

            Changed?.Invoke();
        }
    }

    private async Task ShowWakingAfterDelayAsync(CancellationToken ct)
    {
        await Task.Delay(ColdStartThreshold, _timeProvider, ct).ConfigureAwait(false);
        IsWakingServer = true;
        Changed?.Invoke();
    }

    private async Task JoinActiveRoomOnHubAsync()
    {
        if (_hub is null || string.IsNullOrEmpty(_activeRoomCode))
        {
            return;
        }

        JoinRoomResponse response = await _hub
            .InvokeAsync<JoinRoomResponse>("JoinRoom", new JoinRoomRequest(_activeRoomCode, _seatSecret))
            .ConfigureAwait(false);

        if (!response.Found || response.Snapshot is null)
        {
            NotFound = true;
            Changed?.Invoke();
            return;
        }

        AssignedSeat = response.AssignedSeat;
        if (!string.IsNullOrEmpty(response.SeatSecret))
        {
            _seatSecret = response.SeatSecret;
            await _browser
                .SetStorageItemAsync($"{SeatStoragePrefix}{response.Snapshot.RoomCode}", response.SeatSecret)
                .ConfigureAwait(false);
        }

        ApplySnapshot(response.Snapshot);
    }

    private void ApplySnapshot(RoomSnapshot snapshot)
    {
        Snapshot = snapshot;
        List<Move> moves = new(snapshot.Moves.Count);
        foreach (MoveDto dto in snapshot.Moves)
        {
            if (Move.TryParseUci($"{dto.From}{dto.To}{dto.Promotion}", out Move move))
            {
                moves.Add(move);
            }
        }

        GameState = GameState.FromMoves(moves);
        LastError = null;
        Changed?.Invoke();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_hub is not null)
        {
            await _hub.DisposeAsync().ConfigureAwait(false);
        }
    }
}
