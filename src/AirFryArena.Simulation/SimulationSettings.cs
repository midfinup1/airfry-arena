using AirFryArena.Core.Models;

namespace AirFryArena.Simulation;

public sealed class SimulationSettings
{
    public double AmbientTemperatureC { get; init; } = 20.0;
    public double MinAirTemperatureC { get; init; } = Basket.MinTemperature;
    public double MaxAirTemperatureC { get; init; } = Basket.MaxTemperature;
    public double DefaultTargetAirTemperatureC { get; init; } = Basket.DefaultTemperature;
    public double RoundDurationSeconds { get; init; } = 180.0;
    public double DefaultTimeStepSeconds { get; init; } = 0.1;

    // Параметры камеры аэрогриля и загрузки корзины
    public double ChamberHeatingCoefficient { get; init; } = 0.20;
    public double ChamberClosedCoolingCoefficient { get; init; } = 0.08;
    public double ChamberOpenCoolingCoefficient { get; init; } = 0.35;
    public int BasketCapacity { get; init; } = Basket.DefaultSlotCount;
    public double MaxLoadHeatingPenalty { get; init; } = 0.35;

    // Пороги и базовые скорости готовности, корочки и подгорания
    public double CookingStartTemperatureC { get; init; } = 60.0;
    public double CrustStartTemperatureC { get; init; } = 110.0;
    public double BurnTemperatureSpanC { get; init; } = 15.0;
    public double BaseCookingRatePerSecond { get; init; } = 0.025;
    public double BaseCrustRatePerSecond { get; init; } = 0.035;
    public double BaseBurnRatePerSecond { get; init; } = 0.040;
    public double CookingStartedDonenessThreshold { get; init; } = 0.05;
    public double ReadyDonenessThreshold { get; init; } = Product.ReadyThreshold;
    public double OvercookedBurnThreshold { get; init; } = 0.25;
    public double BurntThreshold { get; init; } = 0.65;

    // Параметры переворота и равномерности обжарки
    public double PassiveSideCrustFactor { get; init; } = 0.35;
    public double UnevenCookingPenalty { get; init; } = 0.20;
    public double UnflippedBurnPenalty { get; init; } = 0.85;
    public double OverexposedSideCrustThreshold { get; init; } = 0.95;
    public double OverexposedSideBurnIntensity { get; init; } = 0.45;

    public required IReadOnlyDictionary<ProductType, ProductThermalProfile> Products { get; init; }

    public ProductThermalProfile GetProductProfile(ProductType type)
    {
        if (!Products.TryGetValue(type, out var profile))
        {
            throw new KeyNotFoundException($"Не найден профиль продукта для типа: {type}");
        }

        return profile;
    }

    public static SimulationSettings CreateDefault() => new()
    {
        Products = new Dictionary<ProductType, ProductThermalProfile>
        {
            // Плотное мясо: прогревается медленнее всего
            [ProductType.Chicken] = new ProductThermalProfile(
                Type: ProductType.Chicken,
                DisplayName: "Курица",
                InitialTemperatureC: 8.0,
                HeatingCoefficient: 0.030,
                CoolingCoefficient: 0.015,
                TargetCookingTemperatureC: 145.0,
                BurnStartTemperatureC: 165.0,
                CookingSpeedFactor: 1.0,
                CrustSpeedFactor: 0.9,
                BurnSpeedFactor: 0.7),

            // Средний темп нагрева, заметно быстрее курицы
            [ProductType.Potato] = new ProductThermalProfile(
                Type: ProductType.Potato,
                DisplayName: "Картофель",
                InitialTemperatureC: 20.0,
                HeatingCoefficient: 0.045,
                CoolingCoefficient: 0.020,
                TargetCookingTemperatureC: 140.0,
                BurnStartTemperatureC: 165.0,
                CookingSpeedFactor: 1.25,
                CrustSpeedFactor: 1.2,
                BurnSpeedFactor: 0.9),

            // Легкие соцветия: быстро нагревается и раньше начинает подгорать
            [ProductType.Broccoli] = new ProductThermalProfile(
                Type: ProductType.Broccoli,
                DisplayName: "Брокколи",
                InitialTemperatureC: 10.0,
                HeatingCoefficient: 0.075,
                CoolingCoefficient: 0.035,
                TargetCookingTemperatureC: 115.0,
                BurnStartTemperatureC: 165.0,
                CookingSpeedFactor: 2.2,
                CrustSpeedFactor: 0.85,
                BurnSpeedFactor: 1.1)
        }
    };
}
