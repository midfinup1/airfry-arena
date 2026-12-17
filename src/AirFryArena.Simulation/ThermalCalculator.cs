namespace AirFryArena.Simulation;

public sealed class ThermalCalculator
{
    private readonly SimulationSettings _settings;

    public ThermalCalculator(SimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
    }

    public double CalculateNextTemperature(
        ProductType type,
        double currentTemperatureC,
        double airTemperatureC,
        double deltaSeconds)
    {
        if (!double.IsFinite(currentTemperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(currentTemperatureC),
                "Температура продукта должна быть конечным числом.");
        }

        if (!double.IsFinite(airTemperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(airTemperatureC),
                "Температура воздуха должна быть конечным числом.");
        }

        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(deltaSeconds),
                "Шаг времени должен быть конечным и неотрицательным.");
        }

        if (deltaSeconds == 0.0)
        {
            return currentTemperatureC;
        }

        var profile = _settings.GetProductProfile(type);
        var coefficient = airTemperatureC >= currentTemperatureC
            ? profile.HeatingCoefficient
            : profile.CoolingCoefficient;

        var factor = Math.Exp(-coefficient * deltaSeconds);
        return airTemperatureC + (currentTemperatureC - airTemperatureC) * factor;
    }

    public ProductThermalState Advance(
        ProductThermalState state,
        double airTemperatureC,
        double deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(state);

        var nextTemperatureC = CalculateNextTemperature(
            state.Type,
            state.TemperatureC,
            airTemperatureC,
            deltaSeconds);

        return state with { TemperatureC = nextTemperatureC };
    }
}