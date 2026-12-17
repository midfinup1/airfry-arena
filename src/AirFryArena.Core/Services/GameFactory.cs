using AirFryArena.Core.Enums;
using AirFryArena.Core.Models;

namespace AirFryArena.Core.Services;

public static class GameFactory
{
    public static GameState CreateTestSession(string player1Name = "Игрок 1", string player2Name = "Игрок 2")
    {
        var state = new GameState
        {
            Phase = SessionPhase.Waiting,
            RemainingTime = TimeSpan.FromMinutes(3),
            Players =
            [
                new PlayerState { Name = player1Name },
                new PlayerState { Name = player2Name }
            ],
            Orders =
            [
                new Order
                {
                    OrderNumber = 1,
                    BasePoints = 150,
                    RequiredItems =
                    [
                        new OrderItem { ProductType = ProductType.Chicken, Quantity = 1 },
                        new OrderItem { ProductType = ProductType.Potato, Quantity = 1 }
                    ]
                },
                new Order
                {
                    OrderNumber = 2,
                    BasePoints = 200,
                    RequiredItems =
                    [
                        new OrderItem { ProductType = ProductType.Chicken, Quantity = 1 },
                        new OrderItem { ProductType = ProductType.Potato, Quantity = 1 },
                        new OrderItem { ProductType = ProductType.Broccoli, Quantity = 1 }
                    ]
                }
            ]
        };

        return state;
    }
}
