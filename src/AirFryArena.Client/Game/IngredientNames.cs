using AirFryArena.Network.Protocol;

namespace AirFryArena.Client.Game;

public static class IngredientNames
{
    public static string Of(IngredientKind kind) => kind switch
    {
        IngredientKind.Chicken => "Курица",
        IngredientKind.Potato => "Картофель",
        IngredientKind.Broccoli => "Брокколи",
        _ => kind.ToString()
    };

    // «Курица, картофель ×2»
    public static string Describe(IEnumerable<IngredientKind> items)
    {
        var parts = items.GroupBy(kind => kind)
            .Select(group => group.Count() > 1 ? $"{Of(group.Key)} ×{group.Count()}" : Of(group.Key))
            .ToList();
        if (parts.Count == 0)
            return "—";
        var text = string.Join(", ", parts);
        return char.ToUpperInvariant(text[0]) + text[1..].ToLowerInvariant();
    }
}
