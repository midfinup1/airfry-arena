using AirFryArena.Core.Commands;
using AirFryArena.Core.Enums;
using AirFryArena.Core.Models;
using AirFryArena.Core.Services;
using Xunit;

namespace AirFryArena.Tests;

public class GameRulesTests
{
    private sealed class FakeCookingSimulator : ICookingSimulator
    {
        public void InitializeProduct(Product product) { }
        public void UpdatePlayerCooking(PlayerState player, double deltaSeconds) { }
    }

    private static (GameState state, GameRulesService rules, PlayerState p1, PlayerState p2) SetupPlayingGame()
    {
        var state = GameFactory.CreateTestSession("Player 1", "Player 2");
        var rules = new GameRulesService(new FakeCookingSimulator());
        rules.StartRound(state, state.Orders);
        return (state, rules, state.Players[0], state.Players[1]);
    }

    [Fact]
    public void CannotSubmitOrderWithEmptyPlate()
    {
        var (state, rules, p1, _) = SetupPlayingGame();
        var cmd = new GameCommand(GameCommandType.SubmitOrder, p1.Id);

        var result = rules.ExecuteCommand(state, cmd);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void CannotManipulateForeignProduct()
    {
        var (state, rules, p1, p2) = SetupPlayingGame();
        var foreignProduct = new Product
        {
            OwnerId = p2.Id,
            Type = ProductType.Chicken,
            BasketSlotIndex = 0
        };
        p1.Basket.IsOpen = true;
        p1.Basket.Slots[0] = foreignProduct;

        var cmd = new GameCommand(
            GameCommandType.FlipProduct,
            p1.Id,
            ProductId: foreignProduct.Id);

        var result = rules.ExecuteCommand(state, cmd);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void CannotExecuteCommandAfterRoundFinished()
    {
        var (state, rules, p1, _) = SetupPlayingGame();
        rules.Tick(state, 180);

        var cmd = new GameCommand(GameCommandType.ToggleBasket, p1.Id);
        var result = rules.ExecuteCommand(state, cmd);

        Assert.Equal(SessionPhase.Finished, state.Phase);
        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void CannotDiscardUnknownProduct()
    {
        var (state, rules, p1, _) = SetupPlayingGame();
        var cmd = new GameCommand(
            GameCommandType.DiscardFromPlate,
            p1.Id,
            ProductId: Guid.NewGuid());

        var result = rules.ExecuteCommand(state, cmd);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public void GetRoundResult_DetectsDrawAndWinner()
    {
        var (state, rules, p1, p2) = SetupPlayingGame();
        p1.Score = 150;
        p2.Score = 150;
        Assert.True(rules.GetRoundResult(state).IsDraw);

        p2.Score = 200;
        var result = rules.GetRoundResult(state);
        Assert.False(result.IsDraw);
        Assert.Equal(p2.Id, result.WinnerId);
        Assert.Equal("Player 2", result.WinnerName);
    }
}
