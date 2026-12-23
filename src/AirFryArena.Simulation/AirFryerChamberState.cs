namespace AirFryArena.Simulation;

public sealed record AirFryerChamberState(
    double CurrentAirTemperatureC,
    double TargetAirTemperatureC,
    bool IsBasketOpen,
    IReadOnlyList<double>? AirTemperatureNodesC = null)
{
    public double HeaterZoneTemperatureC =>
        AirTemperatureNodesC is { Count: > 0 } ? AirTemperatureNodesC[0] : CurrentAirTemperatureC;

    public double DoorZoneTemperatureC =>
        AirTemperatureNodesC is { Count: > 0 } ? AirTemperatureNodesC[^1] : CurrentAirTemperatureC;

    public static AirFryerChamberState CreateInitial(
        SimulationSettings settings,
        double? initialTargetAirTemperatureC = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var target = initialTargetAirTemperatureC ?? settings.DefaultTargetAirTemperatureC;
        if (!double.IsFinite(target))
        {
            throw new ArgumentOutOfRangeException(
                nameof(initialTargetAirTemperatureC),
                "Целевая температура воздуха должна быть конечным числом.");
        }

        var clampedTarget = Math.Clamp(target, settings.MinAirTemperatureC, settings.MaxAirTemperatureC);
        var nodes = OneDimensionalFemHeatSolver.CreateUniformProfile(
            settings.FemElementCount,
            settings.AmbientTemperatureC);

        return new AirFryerChamberState(
            CurrentAirTemperatureC: settings.AmbientTemperatureC,
            TargetAirTemperatureC: clampedTarget,
            IsBasketOpen: false,
            AirTemperatureNodesC: nodes);
    }
}