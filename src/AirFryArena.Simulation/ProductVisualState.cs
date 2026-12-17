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
    RgbColor Color);