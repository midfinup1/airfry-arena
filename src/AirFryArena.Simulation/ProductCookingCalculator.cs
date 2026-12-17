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

        // Вне корзины продукт остывает при комнатной температуре и не меняет степень готовности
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
                state.Doneness + _settings.BaseCookingRatePerSecond * profile.CookingSpeedFactor * cookingIntensity * deltaSeconds,
                0.0,
                1.0);
        }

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

            nextCrust = Math.Clamp(
                state.Crust + _settings.BaseCrustRatePerSecond * profile.CrustSpeedFactor * crustIntensity * deltaSeconds,
                0.0,
                1.0);
        }

        var nextBurn = state.Burn;
        if (averageTemperatureC > profile.BurnStartTemperatureC)
        {
            var burnSpan = Math.Max(1.0, _settings.BurnTemperatureSpanC);
            var burnIntensity = Math.Clamp(
                (averageTemperatureC - profile.BurnStartTemperatureC) / burnSpan,
                0.0,
                2.0);

            nextBurn = Math.Clamp(
                state.Burn + _settings.BaseBurnRatePerSecond * profile.BurnSpeedFactor * burnIntensity * deltaSeconds,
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
            Stage = nextStage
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