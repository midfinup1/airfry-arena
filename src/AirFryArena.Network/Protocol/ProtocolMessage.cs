using System.Text.Json;
using System.Text.Json.Serialization;

namespace AirFryArena.Network.Protocol;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ClientHello), "clientHello")]
[JsonDerivedType(typeof(ServerHello), "serverHello")]
[JsonDerivedType(typeof(PlayerReady), "playerReady")]
[JsonDerivedType(typeof(PlayerAction), "playerAction")]
[JsonDerivedType(typeof(StateSnapshot), "stateSnapshot")]
[JsonDerivedType(typeof(MatchFinished), "matchFinished")]
[JsonDerivedType(typeof(ProtocolError), "error")]
[JsonDerivedType(typeof(Ping), "ping")]
[JsonDerivedType(typeof(Pong), "pong")]
public abstract record ProtocolMessage;

public sealed record ClientHello(
    [property: JsonRequired] string PlayerName) : ProtocolMessage;

public sealed record ServerHello(
    [property: JsonRequired] Guid SessionId,
    [property: JsonRequired] Guid PlayerId,
    [property: JsonRequired] string HostName) : ProtocolMessage;

public sealed record PlayerReady(
    [property: JsonRequired] bool IsReady) : ProtocolMessage;

public sealed record PlayerAction(
    [property: JsonRequired] Guid CommandId,
    [property: JsonRequired] PlayerActionKind Action,
    Guid? IngredientId = null,
    int? SlotIndex = null,
    double? Temperature = null,
    IngredientKind? Ingredient = null) : ProtocolMessage;

// Содержимое State согласуется с Core при подключении настоящей игровой сессии.
public sealed record StateSnapshot(
    [property: JsonRequired] long Sequence,
    [property: JsonRequired] JsonElement State) : ProtocolMessage;

public sealed record MatchFinished(
    [property: JsonRequired] Guid? WinnerPlayerId,
    [property: JsonRequired] bool IsDraw,
    [property: JsonRequired] Dictionary<Guid, int> Scores) : ProtocolMessage;

public sealed record ProtocolError(
    [property: JsonRequired] ProtocolErrorCode Code,
    [property: JsonRequired] string Message,
    Guid? RelatedMessageId = null) : ProtocolMessage;

public sealed record Ping(
    [property: JsonRequired] Guid PingId) : ProtocolMessage;

public sealed record Pong(
    [property: JsonRequired] Guid PingId) : ProtocolMessage;

public enum PlayerActionKind
{
    AddIngredient,
    MoveIngredient,
    FlipIngredient,
    TakeIngredient,
    ReturnIngredient,
    SetTemperature,
    OpenBasket,
    CloseBasket,
    SubmitOrder
}

public enum IngredientKind
{
    Chicken,
    Potato,
    Broccoli
}

public enum ProtocolErrorCode
{
    InvalidMessage,
    UnexpectedMessage,
    UnsupportedMessage,
    ActionRejected
}
