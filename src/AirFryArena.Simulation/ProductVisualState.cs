namespace AirFryArena.Simulation;

public sealed record ProductVisualState(
    int ProductId,
    ProductType Type,
    ProductStage Stage,
    double TemperatureC,
    double Doneness,
    double Crust,
    double Burn,
    bool IsInBasket,
    RgbColor Color,
    bool IsFlipped = false,
    double BottomCrust = 0.0,
    double TopCrust = 0.0);