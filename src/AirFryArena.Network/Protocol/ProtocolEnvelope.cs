using System.Text.Json.Serialization;

namespace AirFryArena.Network.Protocol;

public sealed record ProtocolEnvelope(
    [property: JsonRequired] int ProtocolVersion,
    [property: JsonRequired] Guid MessageId,
    [property: JsonRequired] ProtocolMessage Message)
{
    public const int CurrentVersion = 1;

    public static ProtocolEnvelope Create(ProtocolMessage message) =>
        new(CurrentVersion, Guid.NewGuid(), message);
}
