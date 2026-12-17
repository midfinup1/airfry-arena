using AirFryArena.Core.Enums;

namespace AirFryArena.Core.Models;

public class Product
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid OwnerId { get; init; } // Понадобится на Этапе 3 для проверки владельца
    public ProductType Type { get; init; }

    // Положение: либо индекс слота в корзине (0..3), либо null, если продукт на тарелке
    public int? BasketSlotIndex { get; set; }
    public bool IsFlipped { get; set; }

    // Параметры приготовления (обновляются модулем Simulation участника 2)
    public double Temperature { get; set; } = 20.0; // Комнатная температура по умолчанию
    public double Readiness { get; set; }           // 0.0 .. 1.0 (или 0..100%)
    public double Crust { get; set; }               // 0.0 .. 1.0
    public double Burn { get; set; }                // 0.0 .. 1.0
}
