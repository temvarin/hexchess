using System.Text.Json.Serialization;

namespace HexChess.Contracts;

/// <summary>
/// Trimming-safe source-generated JSON serializer context for <see cref="HexChess.Contracts"/>.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(MoveDto))]
[JsonSerializable(typeof(RoomSnapshot))]
[JsonSerializable(typeof(CreateRoomRequest))]
[JsonSerializable(typeof(CreateRoomResponse))]
[JsonSerializable(typeof(JoinRoomRequest))]
[JsonSerializable(typeof(JoinRoomResponse))]
[JsonSerializable(typeof(SubmitMoveRequest))]
[JsonSerializable(typeof(RoomActionRequest))]
[JsonSerializable(typeof(ActionResponse))]
[JsonSerializable(typeof(RematchResponse))]
public partial class HexChessJsonContext : JsonSerializerContext;
