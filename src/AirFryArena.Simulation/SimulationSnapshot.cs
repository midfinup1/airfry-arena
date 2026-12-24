namespace AirFryArena.Simulation;

public sealed record SimulationSnapshot(
    long SequenceNumber,
    double ElapsedSeconds,
    double RemainingSeconds,
    bool IsFinished,
    AirFryerChamberState Chamber,
    int ActiveBasketCount,
    double HeatingEfficiency,
    IReadOnlyList<ProductVisualState> Products);