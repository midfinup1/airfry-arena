namespace AirFryArena.Simulation;

public sealed class ThermalCalculator
{
    private readonly SimulationSettings _settings;

    public ThermalCalculator(SimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.FemElementCount < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                "Число конечных элементов должно быть не меньше 2.");
        }

        if (!double.IsFinite(settings.ThermalTimeScale) || settings.ThermalTimeScale <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                "Масштаб физического времени должен быть положительным.");
        }

        _settings = settings;
    }

    public int NodeCount => _settings.FemElementCount + 1;

    public IReadOnlyList<double> CreateInitialTemperatureProfile(ProductType type)
    {
        var profile = _settings.GetProductProfile(type);
        return CreateUniformTemperatureProfile(profile.InitialTemperatureC);
    }

    public IReadOnlyList<double> CreateUniformTemperatureProfile(double temperatureC) =>
        OneDimensionalFemHeatSolver.CreateUniformProfile(_settings.FemElementCount, temperatureC);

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

    public double CalculateAverageTemperature(IReadOnlyList<double> temperatureNodesC) =>
        OneDimensionalFemHeatSolver.CalculateAverageTemperature(temperatureNodesC);

    public IReadOnlyList<double> AdvanceTemperatureProfile(
        ProductType type,
        IReadOnlyList<double> currentNodesC,
        double airTemperatureC,
        double deltaSeconds,
        bool isInBasket,
        bool isFlipped,
        double basketFillRatio = 0.0)
    {
        ArgumentNullException.ThrowIfNull(currentNodesC);

        if (currentNodesC.Count != NodeCount)
        {
            throw new ArgumentException(
                $"Ожидалось {NodeCount} узлов сетки МКЭ, получено {currentNodesC.Count}.",
                nameof(currentNodesC));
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
            return currentNodesC;
        }

        var profile = _settings.GetProductProfile(type);
        var physicalDeltaSeconds = deltaSeconds * _settings.ThermalTimeScale;

        var (betaBottom, betaTop) = ResolveBoundaryConvection(
            profile,
            currentNodesC[0],
            currentNodesC[^1],
            airTemperatureC,
            isInBasket,
            isFlipped,
            heatingEfficiency);

        return OneDimensionalFemHeatSolver.AdvanceStep(
            currentNodesC,
            profile.ThicknessMeters,
            profile.VolumetricHeatCapacityJPerM3K,
            profile.ThermalConductivityWPerMK,
            physicalDeltaSeconds,
            betaBottom,
            airTemperatureC,
            betaTop,
            airTemperatureC);
    }

    private (double BetaBottom, double BetaTop) ResolveBoundaryConvection(
        ProductThermalProfile profile,
        double bottomSurfaceTempC,
        double topSurfaceTempC,
        double airTemperatureC,
        bool isInBasket,
        bool isFlipped,
        double heatingEfficiency)
    {
        if (!isInBasket)
        {
            return (
                profile.CoolingConvectionCoefficientWPerM2K,
                profile.CoolingConvectionCoefficientWPerM2K);
        }

        var activeHeatingBeta = profile.HeatingConvectionCoefficientWPerM2K * heatingEfficiency;
        var passiveHeatingBeta = activeHeatingBeta * _settings.PassiveSideConvectionFactor;

        var bottomHeatingBeta = isFlipped ? passiveHeatingBeta : activeHeatingBeta;
        var topHeatingBeta = isFlipped ? activeHeatingBeta : passiveHeatingBeta;

        var betaBottom = airTemperatureC >= bottomSurfaceTempC
            ? bottomHeatingBeta
            : profile.CoolingConvectionCoefficientWPerM2K;

        var betaTop = airTemperatureC >= topSurfaceTempC
            ? topHeatingBeta
            : profile.CoolingConvectionCoefficientWPerM2K;

        return (betaBottom, betaTop);
    }
}