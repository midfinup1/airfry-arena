namespace AirFryArena.Simulation;

public sealed class ChamberCalculator
{
    private readonly SimulationSettings _settings;

    public ChamberCalculator(SimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
    }

    public AirFryerChamberState SetTargetTemperature(
        AirFryerChamberState state,
        double targetAirTemperatureC)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (!double.IsFinite(targetAirTemperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(targetAirTemperatureC),
                "Целевая температура воздуха должна быть конечным числом.");
        }

        var clampedTarget = Math.Clamp(
            targetAirTemperatureC,
            _settings.MinAirTemperatureC,
            _settings.MaxAirTemperatureC);

        return state with { TargetAirTemperatureC = clampedTarget };
    }

    public AirFryerChamberState SetBasketOpen(
        AirFryerChamberState state,
        bool isBasketOpen)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state with { IsBasketOpen = isBasketOpen };
    }

    public AirFryerChamberState Advance(
        AirFryerChamberState state,
        double deltaSeconds)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (!double.IsFinite(state.CurrentAirTemperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(state),
                "Текущая температура воздуха должна быть конечным числом.");
        }

        if (!double.IsFinite(state.TargetAirTemperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(state),
                "Целевая температура воздуха должна быть конечным числом.");
        }

        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(deltaSeconds),
                "Шаг времени должен быть конечным и неотрицательным.");
        }

        if (deltaSeconds == 0.0)
        {
            return state;
        }

        double equilibriumTemperatureC;
        double coefficient;

        if (state.IsBasketOpen)
        {
            equilibriumTemperatureC = _settings.AmbientTemperatureC;
            coefficient = _settings.ChamberOpenCoolingCoefficient;
        }
        else
        {
            equilibriumTemperatureC = Math.Clamp(
                state.TargetAirTemperatureC,
                _settings.MinAirTemperatureC,
                _settings.MaxAirTemperatureC);

            coefficient = equilibriumTemperatureC >= state.CurrentAirTemperatureC
                ? _settings.ChamberHeatingCoefficient
                : _settings.ChamberClosedCoolingCoefficient;
        }

        var factor = Math.Exp(-coefficient * deltaSeconds);
        var nextTemperatureC = equilibriumTemperatureC
            + (state.CurrentAirTemperatureC - equilibriumTemperatureC) * factor;

        return state with { CurrentAirTemperatureC = nextTemperatureC };
    }
}