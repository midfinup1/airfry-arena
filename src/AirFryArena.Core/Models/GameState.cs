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
        if (player.CurrentOrderIndex < 0 || player.CurrentOrderIndex >= Orders.Count)
            return null;
        return Orders[player.CurrentOrderIndex];
    }
}
