using System.Text.Json;
using System.Text.Json.Serialization;

namespace AirFryArena.Network.Protocol;

public static class MessageSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        MaxDepth = 16,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
        }
    };

    public static byte[] Serialize(ProtocolEnvelope envelope)
    {
        Validate(envelope);
        try
        {
            return JsonSerializer.SerializeToUtf8Bytes(envelope, Options);
        }
        catch (JsonException exception)
        {
            throw new ProtocolException("Не удалось записать сетевое сообщение.", exception);
        }
    }

    public static ProtocolEnvelope Deserialize(ReadOnlySpan<byte> payload)
    {
        ProtocolEnvelope envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<ProtocolEnvelope>(payload, Options)
                ?? throw new ProtocolException("Получен пустой конверт сообщения.");
        }
        catch (JsonException exception)
        {
            throw new ProtocolException("Получено некорректное сетевое сообщение.", exception);
        }

        Validate(envelope);
        return envelope;
    }

    private static void Validate(ProtocolEnvelope envelope)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        if (envelope.ProtocolVersion != ProtocolEnvelope.CurrentVersion)
            throw new ProtocolException($"Версия протокола {envelope.ProtocolVersion} не поддерживается.");
        if (envelope.MessageId == Guid.Empty || envelope.Message is null)
            throw new ProtocolException("У сообщения отсутствует идентификатор или содержимое.");

        var valid = envelope.Message switch
        {
            ClientHello hello => ValidName(hello.PlayerName),
            ServerHello hello => hello.SessionId != Guid.Empty
                && hello.PlayerId != Guid.Empty && ValidName(hello.HostName),
            PlayerReady => true,
            PlayerAction action => action.CommandId != Guid.Empty
                && Enum.IsDefined(action.Action)
                && action.IngredientId != Guid.Empty
                && (action.SlotIndex is null or >= 0)
                && (action.Temperature is null || double.IsFinite(action.Temperature.Value))
                && (action.Ingredient is null || Enum.IsDefined(action.Ingredient.Value)),
            StateSnapshot state => state.Sequence >= 0
                && state.State.ValueKind == JsonValueKind.Object,
            MatchFinished result => result.Scores is { Count: <= 2 }
                && result.Scores.All(pair => pair.Key != Guid.Empty)
                && (result.IsDraw ? result.WinnerPlayerId is null
                    : result.WinnerPlayerId is { } winner && result.Scores.ContainsKey(winner)),
            ProtocolError error => Enum.IsDefined(error.Code)
                && !string.IsNullOrWhiteSpace(error.Message) && error.Message.Length <= 512,
            Ping ping => ping.PingId != Guid.Empty,
            Pong pong => pong.PingId != Guid.Empty,
            _ => false
        };
        if (!valid)
            throw new ProtocolException("Поля сетевого сообщения не соответствуют протоколу.");
    }

    private static bool ValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 32;
}
