namespace AirFryArena.Simulation;

public sealed record ProductCookingState(
    ProductType Type,
    double TemperatureC,
    double Doneness,
    double Crust,
    double Burn,
    bool IsInBasket,
    ProductStage Stage)
{
    public static ProductCookingState CreateInitial(
        ProductType type,
        SimulationSettings settings,
        bool isInBasket = true)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var profile = settings.GetProductProfile(type);
        return new ProductCookingState(
            Type: type,
            TemperatureC: profile.InitialTemperatureC,
            Doneness: 0.0,
            Crust: 0.0,
            Burn: 0.0,
            IsInBasket: isInBasket,
            Stage: ProductStage.Raw);
    }
}