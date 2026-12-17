using AirFryArena.Core.Enums;

namespace AirFryArena.Core.Models;

public class Product
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OwnerId { get; init; }
    public ProductType Type { get; init; }

    // Положение: либо индекс слота в корзине, либо null, если продукт на тарелке
    public int? BasketSlotIndex { get; set; }
    public bool IsFlipped { get; set; }

    public const double ReadyThreshold = 0.85;
    public double BottomCrust { get; set; }
    public double TopCrust { get; set; }
    public double Temperature { get; set; } = 20.0; // Комнатная температура по умолчанию
    public double Readiness { get; set; }
    public double Crust { get; set; }               // 0.0 .. 1.0
    public double Burn { get; set; }                // 0.0 .. 1.0
}
