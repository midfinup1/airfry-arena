using System.Text.Json;
using System.Text.Json.Serialization;
using AirFryArena.Network.Protocol;

namespace AirFryArena.Client.Game;

// Данные аэрогриля игрока, которые передаются в PlayerState.Details.
// Формат предложен для согласования с Core (участник 1) и графикой (участник 3).
public sealed record IngredientDetails(
    Guid Id,
    IngredientKind Kind,
    int? Slot,
    double Doneness,
    double Crust,
    double Burn,
    bool Flipped);

public sealed record BoardDetails(
    bool BasketOpen,
    double TargetTemperature,
    double AirTemperature,
    int SlotCount,
    int OrderNumber,
    IReadOnlyList<IngredientKind> OrderItems,
    IReadOnlyList<IngredientDetails> Basket,
    IReadOnlyList<IngredientDetails> Plate);

public static class BoardDetailsJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
    };

    public static JsonElement ToElement(BoardDetails details) =>
        JsonSerializer.SerializeToElement(details, Options);

    // Возвращает null, если состояние не содержит данных аэрогриля (например, от DemoRound).
    public static BoardDetails? Read(JsonElement? element)
    {
        if (element is not { ValueKind: JsonValueKind.Object } value)
            return null;
        try
        {
            return value.Deserialize<BoardDetails>(Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
