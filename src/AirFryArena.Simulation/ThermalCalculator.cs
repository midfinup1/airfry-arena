namespace AirFryArena.Simulation;

public sealed class ThermalCalculator
{
    private readonly SimulationSettings _settings;

    public ThermalCalculator(SimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
    }

    public double CalculateBasketFillRatio(int activeProductCount)
    {
        if (activeProductCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(activeProductCount),
                "Количество продуктов в корзине не может быть отрицательным.");
        }

        if (_settings.BasketCapacity <= 0)
        {
            return 0.0;
        }

        return Math.Clamp(
            (double)activeProductCount / _settings.BasketCapacity,
            0.0,
            1.0);
    }

    public double CalculateHeatingEfficiency(double basketFillRatio)
    {
        if (!double.IsFinite(basketFillRatio) || basketFillRatio < 0.0 || basketFillRatio > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(basketFillRatio),
                "Заполнение корзины должно находиться в диапазоне от 0 до 1.");
        }

        return 1.0 - _settings.MaxLoadHeatingPenalty * basketFillRatio;
    }

    public double CalculateNextTemperature(
        ProductType type,
        double currentTemperatureC,
        double airTemperatureC,
        double deltaSeconds,
        double basketFillRatio = 0.0)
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

        var heatingEfficiency = CalculateHeatingEfficiency(basketFillRatio);

        if (deltaSeconds == 0.0)
        {
            return currentTemperatureC;
        }

        var profile = _settings.GetProductProfile(type);
        var coefficient = airTemperatureC >= currentTemperatureC
            ? profile.HeatingCoefficient * heatingEfficiency
            : profile.CoolingCoefficient;

        var factor = Math.Exp(-coefficient * deltaSeconds);
        return airTemperatureC + (currentTemperatureC - airTemperatureC) * factor;
    }

    public ProductThermalState Advance(
        ProductThermalState state,
        double airTemperatureC,
        double deltaSeconds,
        double basketFillRatio = 0.0)
    {
        ArgumentNullException.ThrowIfNull(state);

        var nextTemperatureC = CalculateNextTemperature(
            state.Type,
            state.TemperatureC,
            airTemperatureC,
            deltaSeconds,
            basketFillRatio);

        return state with { TemperatureC = nextTemperatureC };
    }
}