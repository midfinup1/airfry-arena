namespace AirFryArena.Simulation;

public sealed record AirFryerChamberState(
    double CurrentAirTemperatureC,
    double TargetAirTemperatureC,
    bool IsBasketOpen)
{
    public static AirFryerChamberState CreateInitial(
        SimulationSettings settings,
        double? targetAirTemperatureC = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var target = targetAirTemperatureC ?? settings.DefaultTargetAirTemperatureC;
        if (!double.IsFinite(target))
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetAirTemperatureC),
                "Целевая температура воздуха должна быть конечным числом.");
        }

        var clampedTarget = Math.Clamp(
            target,
            settings.MinAirTemperatureC,
            settings.MaxAirTemperatureC);

        return new AirFryerChamberState(
            CurrentAirTemperatureC: settings.AmbientTemperatureC,
            TargetAirTemperatureC: clampedTarget,
            IsBasketOpen: false);
    }
}