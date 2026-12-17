namespace AirFryArena.Simulation;

public sealed record ProductThermalState(
    ProductType Type,
    double TemperatureC)
{
    public static ProductThermalState CreateInitial(
        ProductType type,
        SimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var profile = settings.GetProductProfile(type);
        return new ProductThermalState(type, profile.InitialTemperatureC);
    }
}