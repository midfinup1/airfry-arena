namespace AirFryArena.Simulation;

public sealed class ProductCookingCalculator
{
    private readonly SimulationSettings _settings;
    private readonly ThermalCalculator _thermalCalculator;

    public ProductCookingCalculator(SimulationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _settings = settings;
        _thermalCalculator = new ThermalCalculator(settings);
    }

    public ProductCookingState RemoveFromBasket(ProductCookingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state with { IsInBasket = false };
    }

    public ProductCookingState ReturnToBasket(ProductCookingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state with { IsInBasket = true };
    }

    public ProductCookingState Flip(ProductCookingState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        return state with { IsFlipped = !state.IsFlipped };
    }

    public ProductStage DetermineStage(double doneness, double burn)
    {
        ValidateUnitRange(doneness, nameof(doneness), "Готовность");
        ValidateUnitRange(burn, nameof(burn), "Подгорание");

        return DetermineStageCore(doneness, burn);
    }

    public ProductCookingState Advance(
        ProductCookingState state,
        double chamberAirTemperatureC,
        double deltaSeconds,
        double basketFillRatio = 0.0)
    {
        ValidateAdvanceInput(state, chamberAirTemperatureC, deltaSeconds, basketFillRatio);

        if (deltaSeconds == 0.0)
        {
            return state;
        }

        return AdvanceCore(state, chamberAirTemperatureC, deltaSeconds, basketFillRatio);
    }

    private ProductCookingState AdvanceCore(
        ProductCookingState state,
        double chamberAirTemperatureC,
        double deltaSeconds,
        double basketFillRatio)
    {
        var currentNodes = state.TemperatureNodesC is { Count: > 0 } existing && existing.Count == _thermalCalculator.NodeCount
            ? existing
            : OneDimensionalFemHeatSolver.CreateUniformProfile(_settings.FemElementCount, state.TemperatureC);

        var effectiveAirTemperatureC = state.IsInBasket
            ? chamberAirTemperatureC
            : _settings.AmbientTemperatureC;

        var effectiveFillRatio = state.IsInBasket ? basketFillRatio : 0.0;

        var nextNodes = _thermalCalculator.AdvanceTemperatureProfileCore(
            state.Type,
            currentNodes,
            effectiveAirTemperatureC,
            deltaSeconds,
            state.IsInBasket,
            state.IsFlipped,
            effectiveFillRatio);

        var nextAverageTemperatureC = _thermalCalculator.CalculateAverageTemperatureCore(nextNodes);

        if (!state.IsInBasket)
        {
            return state with
            {
                TemperatureC = nextAverageTemperatureC,
                TemperatureNodesC = nextNodes
            };
        }

        var profile = _settings.GetProductProfile(state.Type);
        var coreIndex = nextNodes.Count / 2;

        var avgBottomSurfaceTempC = 0.5 * (currentNodes[0] + nextNodes[0]);
        var avgTopSurfaceTempC = 0.5 * (currentNodes[^1] + nextNodes[^1]);
        var avgCoreTempC = 0.5 * (currentNodes[coreIndex] + nextNodes[coreIndex]);
        var hottestSurfaceTempC = Math.Max(avgBottomSurfaceTempC, avgTopSurfaceTempC);

        var nextBottomCrust = state.BottomCrust;
        var nextTopCrust = state.TopCrust;

        var crustSpan = Math.Max(
            1.0,
            profile.BurnStartTemperatureC - _settings.CrustStartTemperatureC);

        if (avgBottomSurfaceTempC > _settings.CrustStartTemperatureC)
        {
            var bottomIntensity = Math.Clamp(
                (avgBottomSurfaceTempC - _settings.CrustStartTemperatureC) / crustSpan,
                0.0,
                1.5);
            var sideFactor = state.IsFlipped ? _settings.PassiveSideCrustFactor : 1.0;
            var bottomDelta = _settings.BaseCrustRatePerSecond
                * profile.CrustSpeedFactor
                * bottomIntensity
                * sideFactor
                * deltaSeconds;
            nextBottomCrust = Math.Clamp(state.BottomCrust + bottomDelta, 0.0, 1.0);
        }

        if (avgTopSurfaceTempC > _settings.CrustStartTemperatureC)
        {
            var topIntensity = Math.Clamp(
                (avgTopSurfaceTempC - _settings.CrustStartTemperatureC) / crustSpan,
                0.0,
                1.5);
            var sideFactor = state.IsFlipped ? 1.0 : _settings.PassiveSideCrustFactor;
            var topDelta = _settings.BaseCrustRatePerSecond
                * profile.CrustSpeedFactor
                * topIntensity
                * sideFactor
                * deltaSeconds;
            nextTopCrust = Math.Clamp(state.TopCrust + topDelta, 0.0, 1.0);
        }

        var nextCrust = 0.5 * (nextBottomCrust + nextTopCrust);

        var crustImbalance = Math.Abs(nextBottomCrust - nextTopCrust);
        var flipCookingFactor = 1.0 - _settings.UnevenCookingPenalty * crustImbalance;

        // Внутренняя готовность определяется прогревом сердцевины (центральный узел сетки МКЭ)
        var nextDoneness = state.Doneness;
        if (avgCoreTempC > _settings.CookingStartTemperatureC)
        {
            var cookingSpan = Math.Max(
                1.0,
                profile.TargetCookingTemperatureC - _settings.CookingStartTemperatureC);
            var cookingIntensity = Math.Clamp(
                (avgCoreTempC - _settings.CookingStartTemperatureC) / cookingSpan,
                0.0,
                1.5);

            nextDoneness = Math.Clamp(
                state.Doneness
                + _settings.BaseCookingRatePerSecond
                * profile.CookingSpeedFactor
                * cookingIntensity
                * flipCookingFactor
                * deltaSeconds,
                0.0,
                1.0);
        }

        // Подгорание определяется перегревом самой горячей поверхности продукта
        var nextBurn = state.Burn;
        var totalBurnIntensity = 0.0;

        if (hottestSurfaceTempC > profile.BurnStartTemperatureC)
        {
            var burnSpan = Math.Max(1.0, _settings.BurnTemperatureSpanC);
            var thermalBurnIntensity = Math.Clamp(
                (hottestSurfaceTempC - profile.BurnStartTemperatureC) / burnSpan,
                0.0,
                2.0);
            var flipBurnMultiplier = 1.0 + _settings.UnflippedBurnPenalty * crustImbalance;
            totalBurnIntensity += thermalBurnIntensity * flipBurnMultiplier;
        }

        var activeSideCrust = state.IsFlipped ? nextTopCrust : nextBottomCrust;
        var activeSideTempC = state.IsFlipped ? avgTopSurfaceTempC : avgBottomSurfaceTempC;
        if (activeSideTempC > _settings.CrustStartTemperatureC
            && activeSideCrust >= _settings.OverexposedSideCrustThreshold
            && crustImbalance >= 0.25)
        {
            totalBurnIntensity += _settings.OverexposedSideBurnIntensity * crustImbalance;
        }

        if (totalBurnIntensity > 0.0)
        {
            nextBurn = Math.Clamp(
                state.Burn + _settings.BaseBurnRatePerSecond * profile.BurnSpeedFactor * totalBurnIntensity * deltaSeconds,
                0.0,
                1.0);
        }

        var nextStage = DetermineStageCore(nextDoneness, nextBurn);

        return state with
        {
            TemperatureC = nextAverageTemperatureC,
            Doneness = nextDoneness,
            Crust = nextCrust,
            Burn = nextBurn,
            Stage = nextStage,
            BottomCrust = nextBottomCrust,
            TopCrust = nextTopCrust,
            TemperatureNodesC = nextNodes
        };
    }

    private ProductStage DetermineStageCore(double doneness, double burn)
    {
        if (burn >= _settings.BurntThreshold)
        {
            return ProductStage.Burnt;
        }

        if (burn >= _settings.OvercookedBurnThreshold)
        {
            return ProductStage.Overcooked;
        }

        if (doneness >= _settings.ReadyDonenessThreshold)
        {
            return ProductStage.Ready;
        }

        if (doneness >= _settings.CookingStartedDonenessThreshold)
        {
            return ProductStage.Cooking;
        }

        return ProductStage.Raw;
    }

    private void ValidateAdvanceInput(
        ProductCookingState state,
        double chamberAirTemperatureC,
        double deltaSeconds,
        double basketFillRatio)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateUnitRange(state.Doneness, nameof(state), "Готовность");
        ValidateUnitRange(state.Crust, nameof(state), "Корочка");
        ValidateUnitRange(state.Burn, nameof(state), "Подгорание");
        ValidateUnitRange(state.BottomCrust, nameof(state), "Нижняя корочка");
        ValidateUnitRange(state.TopCrust, nameof(state), "Верхняя корочка");

        if (!double.IsFinite(state.TemperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(state),
                "Температура продукта должна быть конечным числом.");
        }

        if (state.TemperatureNodesC is { Count: > 0 } nodes && nodes.Count == _thermalCalculator.NodeCount)
        {
            for (var i = 0; i < nodes.Count; i++)
            {
                if (!double.IsFinite(nodes[i]))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(state),
                        "Температуры во всех узлах сетки должны быть конечными числами.");
                }
            }
        }

        if (state.IsInBasket && !double.IsFinite(chamberAirTemperatureC))
        {
            throw new ArgumentOutOfRangeException(
                nameof(chamberAirTemperatureC),
                "Температура воздуха должна быть конечным числом.");
        }

        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(deltaSeconds),
                "Шаг времени должен быть конечным и неотрицательным.");
        }

        if (state.IsInBasket)
        {
            ValidateUnitRange(basketFillRatio, nameof(basketFillRatio), "Заполнение корзины");
        }
    }

    private static void ValidateUnitRange(double value, string paramName, string label)
    {
        if (!double.IsFinite(value) || value < 0.0 || value > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                $"{label} должно находиться в диапазоне от 0 до 1.");
        }
    }
}