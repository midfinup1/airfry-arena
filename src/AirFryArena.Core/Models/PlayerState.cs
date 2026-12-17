namespace AirFryArena.Core.Models;

public class Basket
{
    public const int DefaultSlotCount = 4; // Фиксированные места в корзине

    public bool IsOpen { get; set; }
    public double AirTemperature { get; set; } = 20.0;
    public double TargetTemperature { get; set; } = 180.0;

    // Фиксированный массив слотов (null = место свободно)
    public Product?[] Slots { get; init; } = new Product?[DefaultSlotCount];
}

public class PlayerState
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; init; } = string.Empty;
    public bool IsReady { get; set; }
    public int Score { get; set; }
    public int CurrentOrderIndex { get; set; }

    public Basket Basket { get; init; } = new();
    public List<Product> Plate { get; init; } = [];
}
