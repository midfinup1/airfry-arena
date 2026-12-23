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

    internal static void Validate(ProtocolEnvelope envelope)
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
                && hello.PlayerId != Guid.Empty && hello.HostId != Guid.Empty
                && hello.PlayerId != hello.HostId && ValidName(hello.HostName),
            PlayerReady => true,
            PlayerAction action => action.CommandId != Guid.Empty
                && Enum.IsDefined(action.Action)
                && action.IngredientId != Guid.Empty
                && (action.SlotIndex is null or >= 0)
                && (action.Temperature is null || double.IsFinite(action.Temperature.Value))
                && (action.Ingredient is null || Enum.IsDefined(action.Ingredient.Value))
                && HasRequiredArguments(action),
            StateSnapshot state => state.Sequence >= 0
                && state.State is { RemainingMilliseconds: >= 0 } round
                && ValidPlayer(round.Host) && ValidPlayer(round.Guest)
                && round.Host.PlayerId != round.Guest.PlayerId,
            MatchFinished result => result.Scores is { Count: 2 }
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

    private static bool HasRequiredArguments(PlayerAction action) => action.Action switch
    {
        PlayerActionKind.AddIngredient => action.Ingredient != null,
        PlayerActionKind.MoveIngredient =>
            action.IngredientId != null && action.SlotIndex != null,
        PlayerActionKind.ReturnIngredient or PlayerActionKind.DiscardFromPlate or
            PlayerActionKind.FlipIngredient or PlayerActionKind.TakeIngredient => action.IngredientId != null,
        PlayerActionKind.SetTemperature => action.Temperature != null,
        _ => true
    };

    private static bool ValidPlayer(PlayerState? player) =>
        player != null && player.PlayerId != Guid.Empty && player.Order is { Length: <= 512 }
        && player.Details is null or { ValueKind: JsonValueKind.Object };

    private static bool ValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 32 && !name.Any(char.IsControl);
}
