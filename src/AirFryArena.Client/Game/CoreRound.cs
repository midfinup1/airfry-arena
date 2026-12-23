using AirFryArena.Core.Commands;
using AirFryArena.Core.Enums;
using AirFryArena.Core.Services;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;
using AirFryArena.Simulation;
using CoreModels = AirFryArena.Core.Models;
using ProductType = AirFryArena.Core.Enums.ProductType;

namespace AirFryArena.Client.Game;

// У ведущего и в тренировке один и тот же раунд. Сеть получает только снимки.
public sealed class CoreRound(TimeSpan duration) : IHostedRound
{
    private readonly GameRulesService _rules = new(new CookingSimulator(SimulationSettings.CreateDefault()));
    private CoreModels.GameState _state = null!;

    public MatchFinished? Result { get; private set; }

    public void Start(Guid hostId, Guid guestId)
    {
        _state = GameFactory.CreateSession(
            new CoreModels.PlayerState { Id = hostId, IsReady = true },
            new CoreModels.PlayerState { Id = guestId, IsReady = true });
        var start = _rules.StartRound(_state, _state.Orders, duration);
        if (!start.IsSuccess)
            throw new InvalidOperationException(start.ErrorMessage);
        Result = null;
    }

    public void Advance(TimeSpan elapsed)
    {
        if (Result != null)
            return;
        _rules.Tick(_state, elapsed.TotalSeconds);
        if (_state.Phase != SessionPhase.Finished)
            return;

        var host = _state.Players[0];
        var guest = _state.Players[1];
        var draw = host.Score == guest.Score;
        var winner = host.Score > guest.Score ? host.Id : guest.Id;
        Result = new MatchFinished(draw ? null : winner, draw,
            new() { [host.Id] = host.Score, [guest.Id] = guest.Score });
    }

    public string? Apply(Guid playerId, PlayerAction command)
    {
        var type = command.Action switch
        {
            PlayerActionKind.AddIngredient => GameCommandType.AddProduct,
            PlayerActionKind.MoveIngredient => GameCommandType.MoveProduct,
            PlayerActionKind.FlipIngredient => GameCommandType.FlipProduct,
            PlayerActionKind.TakeIngredient => GameCommandType.RemoveToPlate,
            PlayerActionKind.ReturnIngredient => GameCommandType.ReturnToBasket,
            PlayerActionKind.SetTemperature => GameCommandType.SetTemperature,
            PlayerActionKind.OpenBasket or PlayerActionKind.CloseBasket => GameCommandType.ToggleBasket,
            PlayerActionKind.DiscardFromPlate => GameCommandType.DiscardFromPlate,
            PlayerActionKind.SubmitOrder => GameCommandType.SubmitOrder,
            _ => throw new ArgumentOutOfRangeException(nameof(command))
        };
        ProductType? product = command.Ingredient switch
        {
            IngredientKind.Chicken => ProductType.Chicken,
            IngredientKind.Potato => ProductType.Potato,
            IngredientKind.Broccoli => ProductType.Broccoli,
            _ => null
        };
        var action = new GameCommand(type, playerId, command.IngredientId, product,
            command.SlotIndex, command.Temperature, command.Action == PlayerActionKind.OpenBasket);
        return _rules.ExecuteCommand(_state, action).ErrorMessage;
    }

    public RoundState Snapshot() => new((int)Math.Ceiling(_state.RemainingTime.TotalMilliseconds),
        ToState(_state.Players[0]), ToState(_state.Players[1]));

    private PlayerState ToState(CoreModels.PlayerState player)
    {
        var order = _state.GetCurrentOrder(player)!;
        var items = order.RequiredItems
            .SelectMany(item => Enumerable.Repeat(Kind(item.ProductType), item.Quantity)).ToArray();
        var basket = player.Basket;
        var details = new BoardDetails(basket.IsOpen, basket.TargetTemperature,
            Math.Round(basket.AirTemperature, 1), basket.Slots.Length, player.CurrentOrderIndex + 1, items,
            basket.Slots.OfType<CoreModels.Product>().Select(Details).ToArray(),
            player.Plate.Select(Details).ToArray());
        return new PlayerState(player.Id, player.Score, IngredientNames.Describe(items),
            BoardDetailsJson.ToElement(details));
    }

    private static IngredientDetails Details(CoreModels.Product product) =>
        new(product.Id, Kind(product.Type), product.BasketSlotIndex, product.Readiness,
            product.Crust, product.Burn, product.IsFlipped);

    private static IngredientKind Kind(ProductType type) => type switch
    {
        ProductType.Chicken => IngredientKind.Chicken,
        ProductType.Potato => IngredientKind.Potato,
        ProductType.Broccoli => IngredientKind.Broccoli,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}
