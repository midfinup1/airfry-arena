namespace AirFryArena.Simulation;

public sealed class ChamberCalculator
{
    private readonly SimulationSettings _settings;

    public ChamberCalculator(SimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (settings.FemElementCount < 2)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                "Число конечных элементов должно быть не меньше 2.");
        }

        _settings = settings;
    }

    public int NodeCount => _settings.FemElementCount + 1;

    public IReadOnlyList<double> CreateUniformTemperatureProfile(double temperatureC) =>
        OneDimensionalFemHeatSolver.CreateUniformProfile(_settings.FemElementCount, temperatureC);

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

        var currentNodes = state.AirTemperatureNodesC is { Count: > 0 } existing && existing.Count == NodeCount
            ? existing
            : CreateUniformTemperatureProfile(state.CurrentAirTemperatureC);

        double leftBeta;
        double leftExternalTemp;
        double rightBeta;
        double rightExternalTemp;

        if (state.IsBasketOpen)
        {
            // Корзина открыта: ТЭН отключён (x = 0), конвективное остывание через открытый фронт (x = L)
            leftBeta = 0.0;
            leftExternalTemp = _settings.AmbientTemperatureC;
            rightBeta = _settings.ChamberOpenCoolingConvectionWPerM2K;
            rightExternalTemp = _settings.AmbientTemperatureC;
        }
        else
        {
            // Корзина закрыта: 3-е КУ на стороне ТЭНа (x = 0), теплоизоляция на дверце (x = L)
            var clampedTarget = Math.Clamp(
                state.TargetAirTemperatureC,
                _settings.MinAirTemperatureC,
                _settings.MaxAirTemperatureC);

            leftBeta = clampedTarget >= currentNodes[0]
                ? _settings.ChamberHeatingConvectionWPerM2K
                : _settings.ChamberClosedCoolingConvectionWPerM2K;
            leftExternalTemp = clampedTarget;
            rightBeta = 0.0;
            rightExternalTemp = _settings.AmbientTemperatureC;
        }

        var nextNodes = OneDimensionalFemHeatSolver.AdvanceStep(
            currentNodes,
            _settings.ChamberDepthMeters,
            _settings.ChamberVolumetricHeatCapacityJPerM3K,
            _settings.ChamberEffectiveConductivityWPerMK,
            deltaSeconds,
            leftBeta,
            leftExternalTemp,
            rightBeta,
            rightExternalTemp);

        var nextAverageTemperatureC = OneDimensionalFemHeatSolver.CalculateAverageTemperature(nextNodes);

        return state with
        {
            CurrentAirTemperatureC = nextAverageTemperatureC,
            AirTemperatureNodesC = nextNodes
        };
    }
}