using HexChess.Contracts;
using HexChess.Server.Rooms;
using Microsoft.AspNetCore.SignalR;

namespace HexChess.Server.Hubs;

/// <summary>
/// Real-time SignalR transport adapter for online rooms.
/// Delegates all validation, fencing, and persistence to <see cref="RoomService"/>.
/// </summary>
public sealed class GameHub : Hub
{
    private readonly RoomService _rooms;
    private readonly RoomPresenceTracker _presence;

    /// <summary>Initializes the SignalR game hub.</summary>
    public GameHub(RoomService rooms, RoomPresenceTracker presence)
    {
        _rooms = rooms;
        _presence = presence;
    }

    /// <summary>Creates a new private room and binds the caller's connection to it.</summary>
    public async Task<CreateRoomResponse> CreateRoom(CreateRoomRequest request)
    {
        CreateRoomResponse response = await _rooms
            .CreateRoomAsync(request, Context.ConnectionAborted)
            .ConfigureAwait(false);

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(response.RoomCode)).ConfigureAwait(false);
        _presence.SetConnection(Context.ConnectionId, response.RoomCode, response.AssignedSeat);

        RoomSnapshot? refreshed = await _rooms
            .GetSnapshotAsync(response.RoomCode, Context.ConnectionAborted)
            .ConfigureAwait(false);
        return refreshed is not null ? response with { Snapshot = refreshed } : response;
    }

    /// <summary>Joins or reconnects to an existing room and broadcasts updated presence.</summary>
    public async Task<JoinRoomResponse> JoinRoom(JoinRoomRequest request)
    {
        JoinRoomResponse response = await _rooms
            .JoinRoomAsync(request, Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (!response.Found || response.Snapshot is null)
        {
            return response;
        }

        string code = response.Snapshot.RoomCode;
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(code)).ConfigureAwait(false);
        _presence.SetConnection(Context.ConnectionId, code, response.AssignedSeat);

        RoomSnapshot? refreshed = await _rooms
            .GetSnapshotAsync(code, Context.ConnectionAborted)
            .ConfigureAwait(false);
        if (refreshed is not null)
        {
            await Clients.Group(GroupName(code)).SendAsync("RoomUpdated", refreshed).ConfigureAwait(false);
            return response with { Snapshot = refreshed };
        }

        return response;
    }

    /// <summary>Submits a move idempotently and broadcasts the updated snapshot to the room.</summary>
    public async Task<ActionResponse> SubmitMove(SubmitMoveRequest request)
    {
        ActionResponse result = await _rooms
            .SubmitMoveAsync(request, Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (result.Accepted && result.Snapshot is not null && !result.WasDuplicate)
        {
            await BroadcastAsync(result.Snapshot).ConfigureAwait(false);
        }

        return result;
    }

    /// <summary>Offers a draw to the opponent.</summary>
    public Task<ActionResponse> OfferDraw(RoomActionRequest request) =>
        MutateAndBroadcastAsync(() => _rooms.OfferDrawAsync(request, Context.ConnectionAborted));

    /// <summary>Accepts a pending draw offer.</summary>
    public Task<ActionResponse> AcceptDraw(RoomActionRequest request) =>
        MutateAndBroadcastAsync(() => _rooms.AcceptDrawAsync(request, Context.ConnectionAborted));

    /// <summary>Declines a pending draw offer.</summary>
    public Task<ActionResponse> DeclineDraw(RoomActionRequest request) =>
        MutateAndBroadcastAsync(() => _rooms.DeclineDrawAsync(request, Context.ConnectionAborted));

    /// <summary>Resigns the game.</summary>
    public Task<ActionResponse> Resign(RoomActionRequest request) =>
        MutateAndBroadcastAsync(() => _rooms.ResignAsync(request, Context.ConnectionAborted));

    /// <summary>Creates a rematch room with swapped sides and notifies the current room.</summary>
    public async Task<RematchResponse> RequestRematch(RoomActionRequest request)
    {
        RematchResponse rematch = await _rooms
            .RequestRematchAsync(request, Context.ConnectionAborted)
            .ConfigureAwait(false);

        if (rematch.Accepted)
        {
            RoomSnapshot? snapshot = await _rooms
                .GetSnapshotAsync(request.RoomCode, Context.ConnectionAborted)
                .ConfigureAwait(false);
            if (snapshot is not null)
            {
                await BroadcastAsync(snapshot).ConfigureAwait(false);
            }
        }

        return rematch;
    }

    /// <inheritdoc />
    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        string? roomCode = _presence.RemoveConnection(Context.ConnectionId);
        if (roomCode is not null)
        {
            RoomSnapshot? snapshot = await _rooms
                .GetSnapshotAsync(roomCode, CancellationToken.None)
                .ConfigureAwait(false);
            if (snapshot is not null)
            {
                await Clients.Group(GroupName(roomCode)).SendAsync("RoomUpdated", snapshot).ConfigureAwait(false);
            }
        }

        await base.OnDisconnectedAsync(exception).ConfigureAwait(false);
    }

    private async Task<ActionResponse> MutateAndBroadcastAsync(Func<Task<ActionResponse>> action)
    {
        ActionResponse result = await action().ConfigureAwait(false);
        if (result.Accepted && result.Snapshot is not null)
        {
            await BroadcastAsync(result.Snapshot).ConfigureAwait(false);
        }

        return result;
    }

    private Task BroadcastAsync(RoomSnapshot snapshot) =>
        Clients.Group(GroupName(snapshot.RoomCode)).SendAsync("RoomUpdated", snapshot);

    private static string GroupName(string roomCode) => $"room:{roomCode}";
}
