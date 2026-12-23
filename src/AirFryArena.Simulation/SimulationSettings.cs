using AirFryArena.Core.Models;

namespace AirFryArena.Simulation;

public sealed class SimulationSettings
{
    public double AmbientTemperatureC { get; } = 20.0;
    public double MinAirTemperatureC { get; } = Basket.MinTemperature;
    public double MaxAirTemperatureC { get; } = Basket.MaxTemperature;
    public double DefaultTargetAirTemperatureC { get; } = Basket.DefaultTemperature;
    public double RoundDurationSeconds { get; } = 180.0;
    public double DefaultTimeStepSeconds { get; } = 0.1;

    // Параметры 1D-сетки МКЭ и масштаба физического времени под 3-минутный раунд
    public int FemElementCount { get; } = 6;
    public double ThermalTimeScale { get; } = 18.0;

    // Физические параметры 1D-МКЭ камеры аэрогриля (x = 0 — зона ТЭНа, x = L — передняя стенка/корзина)
    public double ChamberDepthMeters { get; } = 0.20;
    public double ChamberVolumetricHeatCapacityJPerM3K { get; } = 1200.0;
    public double ChamberEffectiveConductivityWPerMK { get; } = 14.0;
    public double ChamberHeatingConvectionWPerM2K { get; } = 42.0;
    public double ChamberClosedCoolingConvectionWPerM2K { get; } = 12.0;
    public double ChamberOpenCoolingConvectionWPerM2K { get; } = 16.0;
    public int BasketCapacity { get; } = Basket.DefaultSlotCount;
    public double MaxLoadHeatingPenalty { get; } = 0.35;

    // Пороги и базовые скорости готовности, корочки и подгорания
    public double CookingStartTemperatureC { get; } = 60.0;
    public double CrustStartTemperatureC { get; } = 110.0;
    public double BurnTemperatureSpanC { get; } = 15.0;
    public double BaseCookingRatePerSecond { get; } = 0.025;
    public double BaseCrustRatePerSecond { get; } = 0.035;
    public double BaseBurnRatePerSecond { get; } = 0.040;
    public double CookingStartedDonenessThreshold { get; } = 0.05;
    public double ReadyDonenessThreshold { get; } = Product.ReadyThreshold;
    public double OvercookedBurnThreshold { get; } = 0.25;
    public double BurntThreshold { get; } = 0.65;

    // Параметры переворота и равномерности обжарки
    public double PassiveSideConvectionFactor { get; } = 0.35;
    public double PassiveSideCrustFactor { get; } = 0.55;
    public double UnevenCookingPenalty { get; } = 0.20;
    public double UnflippedBurnPenalty { get; } = 0.85;
    public double OverexposedSideCrustThreshold { get; } = 0.95;
    public double OverexposedSideBurnIntensity { get; } = 0.45;

    public IReadOnlyDictionary<ProductType, ProductThermalProfile> Products { get; }

    private SimulationSettings(IReadOnlyDictionary<ProductType, ProductThermalProfile> products)
    {
        Products = products;
    }

    public ProductThermalProfile GetProductProfile(ProductType type)
    {
        if (!Products.TryGetValue(type, out var profile))
        {
            throw new KeyNotFoundException($"Не найден профиль продукта для типа: {type}");
        }

        return profile;
    }

    public static SimulationSettings CreateDefault() => new(
        new Dictionary<ProductType, ProductThermalProfile>
        {
            // Плотное мясо (ломтик 16 мм): прогревается медленнее всего, выраженный градиент по толщине
            [ProductType.Chicken] = new ProductThermalProfile(
                Type: ProductType.Chicken,
                DisplayName: "Курица",
                InitialTemperatureC: 8.0,
                ThicknessMeters: 0.016,
                VolumetricHeatCapacityJPerM3K: 3_500_000.0,
                ThermalConductivityWPerMK: 0.50,
                HeatingConvectionCoefficientWPerM2K: 100.0,
                CoolingConvectionCoefficientWPerM2K: 30.0,
                TargetCookingTemperatureC: 130.0,
                BurnStartTemperatureC: 165.0,
                CookingSpeedFactor: 1.0,
                CrustSpeedFactor: 0.9,
                BurnSpeedFactor: 0.7),

            // Долька картофеля (12 мм): средний темп прогрева
            [ProductType.Potato] = new ProductThermalProfile(
                Type: ProductType.Potato,
                DisplayName: "Картофель",
                InitialTemperatureC: 20.0,
                ThicknessMeters: 0.012,
                VolumetricHeatCapacityJPerM3K: 3_600_000.0,
                ThermalConductivityWPerMK: 0.55,
                HeatingConvectionCoefficientWPerM2K: 110.0,
                CoolingConvectionCoefficientWPerM2K: 30.0,
                TargetCookingTemperatureC: 130.0,
                BurnStartTemperatureC: 165.0,
                CookingSpeedFactor: 1.25,
                CrustSpeedFactor: 1.2,
                BurnSpeedFactor: 0.9),

            // Соцветие брокколи (8 мм): малое сечение и высокая пористость, греется быстрее всех
            [ProductType.Broccoli] = new ProductThermalProfile(
                Type: ProductType.Broccoli,
                DisplayName: "Брокколи",
                InitialTemperatureC: 10.0,
                ThicknessMeters: 0.008,
                VolumetricHeatCapacityJPerM3K: 3_000_000.0,
                ThermalConductivityWPerMK: 0.40,
                HeatingConvectionCoefficientWPerM2K: 95.0,
                CoolingConvectionCoefficientWPerM2K: 28.0,
                TargetCookingTemperatureC: 110.0,
                BurnStartTemperatureC: 165.0,
                CookingSpeedFactor: 2.2,
                CrustSpeedFactor: 0.85,
                BurnSpeedFactor: 1.1)
        });
}