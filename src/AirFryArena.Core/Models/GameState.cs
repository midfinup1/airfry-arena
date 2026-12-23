using AirFryArena.Core.Enums;

namespace AirFryArena.Core.Models;

public class GameState
{
    public Guid SessionId { get; init; } = Guid.NewGuid();
    public SessionPhase Phase { get; set; } = SessionPhase.Waiting;

    // Базовый раунд — 3 минуты (180 секунд)
    public TimeSpan RemainingTime { get; set; } = TimeSpan.FromMinutes(3);

    public List<PlayerState> Players { get; init; } = [];
    public List<Order> Orders { get; init; } = [];

    public Order? GetCurrentOrder(PlayerState player)
    {
        if (player.CurrentOrderIndex < 0 || Orders.Count == 0)
            return null;
        return Orders[player.CurrentOrderIndex % Orders.Count];
    }
}
///  победитель или ничья
public sealed record RoundResult(
    bool IsDraw,
    Guid? WinnerId,
    string? WinnerName,
    int WinningScore,
    IReadOnlyList<(Guid PlayerId, string Name, int Score)> Standings
);

