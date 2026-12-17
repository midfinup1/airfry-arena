namespace AirFryArena.Simulation;

public sealed record ProductThermalProfile(
    ProductType Type,
    string DisplayName,
    double InitialTemperatureC,
    double HeatingCoefficient,
    double CoolingCoefficient,
    double TargetCookingTemperatureC,
    double BurnStartTemperatureC,
    double CookingSpeedFactor,
    double CrustSpeedFactor,
    double BurnSpeedFactor);