namespace AirFryArena.Simulation;

public sealed record ProductThermalProfile(
    ProductType Type,
    string DisplayName,
    double InitialTemperatureC,
    double ThicknessMeters,
    double VolumetricHeatCapacityJPerM3K,
    double ThermalConductivityWPerMK,
    double HeatingConvectionCoefficientWPerM2K,
    double CoolingConvectionCoefficientWPerM2K,
    double TargetCookingTemperatureC,
    double BurnStartTemperatureC,
    double CookingSpeedFactor,
    double CrustSpeedFactor,
    double BurnSpeedFactor);