using System.Collections.Concurrent;
using HexChess.Contracts;

namespace HexChess.Server.Rooms;

/// <summary>
/// Ephemeral per-process SignalR connection tracker for online presence badges.
/// Presence is intentionally kept in memory rather than written to Blob Storage on every socket event.
/// </summary>
public sealed class RoomPresenceTracker
{
    private readonly ConcurrentDictionary<string, (string RoomCode, PlayerSeat Seat)> _connections = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, PlayerSeat>> _roomSeats =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers a SignalR connection as viewing <paramref name="roomCode"/> in <paramref name="seat"/>.</summary>
    public void SetConnection(string connectionId, string roomCode, PlayerSeat seat)
    {
        if (_connections.TryGetValue(connectionId, out (string RoomCode, PlayerSeat Seat) previous) &&
            !string.Equals(previous.RoomCode, roomCode, StringComparison.OrdinalIgnoreCase) &&
            _roomSeats.TryGetValue(previous.RoomCode, out ConcurrentDictionary<string, PlayerSeat>? prevRoom))
        {
            prevRoom.TryRemove(connectionId, out _);
        }

        _connections[connectionId] = (roomCode, seat);
        ConcurrentDictionary<string, PlayerSeat> roomMap = _roomSeats.GetOrAdd(
            roomCode,
            static _ => new ConcurrentDictionary<string, PlayerSeat>());
        roomMap[connectionId] = seat;
    }

    /// <summary>Removes a disconnected connection and returns the affected room code, if any.</summary>
    public string? RemoveConnection(string connectionId)
    {
        if (!_connections.TryRemove(connectionId, out (string RoomCode, PlayerSeat Seat) entry))
        {
            return null;
        }

        if (_roomSeats.TryGetValue(entry.RoomCode, out ConcurrentDictionary<string, PlayerSeat>? roomMap))
        {
            roomMap.TryRemove(connectionId, out _);
            if (roomMap.IsEmpty)
            {
                _roomSeats.TryRemove(entry.RoomCode, out _);
            }
        }

        return entry.RoomCode;
    }

    /// <summary>Returns whether White and Black currently have at least one active connection in <paramref name="roomCode"/>.</summary>
    public (bool WhiteConnected, bool BlackConnected) GetConnectedSeats(string roomCode)
    {
        if (!_roomSeats.TryGetValue(roomCode, out ConcurrentDictionary<string, PlayerSeat>? roomMap))
        {
            return (false, false);
        }

        bool white = false;
        bool black = false;
        foreach (PlayerSeat seat in roomMap.Values)
        {
            if (seat == PlayerSeat.White)
            {
                white = true;
            }
            else if (seat == PlayerSeat.Black)
            {
                black = true;
            }
        }

        return (white, black);
    }
}
