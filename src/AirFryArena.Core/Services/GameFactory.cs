using AirFryArena.Core.Enums;
using AirFryArena.Core.Models;
using static AirFryArena.Core.Enums.ProductType;

namespace AirFryArena.Core.Services;

public static class GameFactory
{
    public static GameState CreateTestSession(string player1Name = "Игрок 1", string player2Name = "Игрок 2") =>
        CreateSession(new PlayerState { Name = player1Name }, new PlayerState { Name = player2Name });

    public static GameState CreateSession(PlayerState host, PlayerState guest) => new()
    {
        Players = [host, guest],
        Orders =
        [
            Recipe(1, 100, Potato, Potato),
            Recipe(2, 150, Chicken, Potato),
            Recipe(3, 150, Broccoli, Chicken),
            Recipe(4, 200, Chicken, Potato, Broccoli),
            Recipe(5, 200, Broccoli, Broccoli, Potato),
            Recipe(6, 200, Chicken, Chicken, Broccoli)
        ]
    };

    private static Order Recipe(int number, int points, params ProductType[] products) => new()
    {
        OrderNumber = number,
        BasePoints = points,
        RequiredItems = products.GroupBy(type => type)
            .Select(group => new OrderItem { ProductType = group.Key, Quantity = group.Count() })
            .ToList()
    };
}
