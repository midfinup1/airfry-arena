namespace AirFryArena.Simulation;

public sealed record ProductCookingState(
    ProductType Type,
    double TemperatureC,
    double Doneness,
    double Crust,
    double Burn,
    bool IsInBasket,
    ProductStage Stage,
    bool IsFlipped = false,
    double BottomCrust = 0.0,
    double TopCrust = 0.0,
    IReadOnlyList<double>? TemperatureNodesC = null)
{
    public double BottomSurfaceTemperatureC =>
        TemperatureNodesC is { Count: > 0 } ? TemperatureNodesC[0] : TemperatureC;

    public double CoreTemperatureC =>
        TemperatureNodesC is { Count: > 0 } ? TemperatureNodesC[TemperatureNodesC.Count / 2] : TemperatureC;

    public double TopSurfaceTemperatureC =>
        TemperatureNodesC is { Count: > 0 } ? TemperatureNodesC[^1] : TemperatureC;

    public static ProductCookingState CreateInitial(
        ProductType type,
        SimulationSettings settings,
        bool isInBasket = true)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var thermalCalculator = new ThermalCalculator(settings);
        var profile = settings.GetProductProfile(type);
        var nodes = thermalCalculator.CreateInitialTemperatureProfile(type);

        return new ProductCookingState(
            Type: type,
            TemperatureC: profile.InitialTemperatureC,
            Doneness: 0.0,
            Crust: 0.0,
            Burn: 0.0,
            IsInBasket: isInBasket,
            Stage: ProductStage.Raw,
            IsFlipped: false,
            BottomCrust: 0.0,
            TopCrust: 0.0,
            TemperatureNodesC: nodes);
    }
}