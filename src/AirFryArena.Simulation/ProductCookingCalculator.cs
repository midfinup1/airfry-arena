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

    public ProductCookingState Advance(
        ProductCookingState state,
        double chamberAirTemperatureC,
        double deltaSeconds,
        double basketFillRatio = 0.0)
    {
        ArgumentNullException.ThrowIfNull(state);
        ValidateUnitRange(state.Doneness, nameof(state), "Готовность");
        ValidateUnitRange(state.Crust, nameof(state), "Корочка");
        ValidateUnitRange(state.Burn, nameof(state), "Подгорание");
        ValidateUnitRange(state.BottomCrust, nameof(state), "Нижняя корочка");
        ValidateUnitRange(state.TopCrust, nameof(state), "Верхняя корочка");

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

        var effectiveAirTemperatureC = state.IsInBasket
            ? chamberAirTemperatureC
            : _settings.AmbientTemperatureC;

        var effectiveFillRatio = state.IsInBasket ? basketFillRatio : 0.0;

        var nextTemperatureC = _thermalCalculator.CalculateNextTemperature(
            state.Type,
            state.TemperatureC,
            effectiveAirTemperatureC,
            deltaSeconds,
            effectiveFillRatio);

        if (!state.IsInBasket)
        {
            return state with { TemperatureC = nextTemperatureC };
        }

        var profile = _settings.GetProductProfile(state.Type);
        var averageTemperatureC = 0.5 * (state.TemperatureC + nextTemperatureC);

        var nextBottomCrust = state.BottomCrust;
        var nextTopCrust = state.TopCrust;
        var nextCrust = state.Crust;

        if (averageTemperatureC > _settings.CrustStartTemperatureC)
        {
            var crustSpan = Math.Max(
                1.0,
                profile.BurnStartTemperatureC - _settings.CrustStartTemperatureC);
            var crustIntensity = Math.Clamp(
                (averageTemperatureC - _settings.CrustStartTemperatureC) / crustSpan,
                0.0,
                1.5);
            var crustDelta = _settings.BaseCrustRatePerSecond
                * profile.CrustSpeedFactor
                * crustIntensity
                * deltaSeconds;

            if (state.IsFlipped)
            {
                nextTopCrust = Math.Clamp(state.TopCrust + crustDelta, 0.0, 1.0);
                nextBottomCrust = Math.Clamp(
                    state.BottomCrust + crustDelta * _settings.PassiveSideCrustFactor,
                    0.0,
                    1.0);
            }
            else
            {
                nextBottomCrust = Math.Clamp(state.BottomCrust + crustDelta, 0.0, 1.0);
                nextTopCrust = Math.Clamp(
                    state.TopCrust + crustDelta * _settings.PassiveSideCrustFactor,
                    0.0,
                    1.0);
            }

            nextCrust = 0.5 * (nextBottomCrust + nextTopCrust);
        }

        var crustImbalance = Math.Abs(nextBottomCrust - nextTopCrust);
        var flipCookingFactor = 1.0 - _settings.UnevenCookingPenalty * crustImbalance;

        var nextDoneness = state.Doneness;
        if (averageTemperatureC > _settings.CookingStartTemperatureC)
        {
            var cookingSpan = Math.Max(
                1.0,
                profile.TargetCookingTemperatureC - _settings.CookingStartTemperatureC);
            var cookingIntensity = Math.Clamp(
                (averageTemperatureC - _settings.CookingStartTemperatureC) / cookingSpan,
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

        var nextBurn = state.Burn;
        var totalBurnIntensity = 0.0;

        if (averageTemperatureC > profile.BurnStartTemperatureC)
        {
            var burnSpan = Math.Max(1.0, _settings.BurnTemperatureSpanC);
            var thermalBurnIntensity = Math.Clamp(
                (averageTemperatureC - profile.BurnStartTemperatureC) / burnSpan,
                0.0,
                2.0);
            var flipBurnMultiplier = 1.0 + _settings.UnflippedBurnPenalty * crustImbalance;
            totalBurnIntensity += thermalBurnIntensity * flipBurnMultiplier;
        }

        var activeSideCrust = state.IsFlipped ? nextTopCrust : nextBottomCrust;
        if (averageTemperatureC > _settings.CrustStartTemperatureC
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

        var nextStage = DetermineStage(nextDoneness, nextBurn);

        return state with
        {
            TemperatureC = nextTemperatureC,
            Doneness = nextDoneness,
            Crust = nextCrust,
            Burn = nextBurn,
            Stage = nextStage,
            BottomCrust = nextBottomCrust,
            TopCrust = nextTopCrust
        };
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