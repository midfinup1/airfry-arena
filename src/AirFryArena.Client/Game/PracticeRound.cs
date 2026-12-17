using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;
using AirFryArena.Simulation;
using static AirFryArena.Network.Protocol.IngredientKind;

namespace AirFryArena.Client.Game;

// Игровой раунд, использующий физическую модель приготовления из AirFryArena.Simulation.
public sealed class PracticeRound(TimeSpan duration) : IHostedRound
{
    public const int SlotCount = 6;
    public const int PlateLimit = 6;
    public const double MinTemperature = 80;
    public const double MaxTemperature = 200;

    private static readonly SimulationSettings Settings = SimulationSettings.CreateDefault();

    private static readonly IngredientKind[][] Orders =
    [
        [Potato, Potato],
        [Chicken, Potato],
        [Broccoli, Chicken],
        [Chicken, Potato, Broccoli],
        [Broccoli, Broccoli, Potato],
        [Chicken, Chicken, Broccoli],
    ];

    private readonly Dictionary<Guid, Board> _boards = [];
    private TimeSpan _elapsed;

    public MatchFinished? Result { get; private set; }

    public void Start(Guid hostId, Guid guestId)
    {
        _boards[hostId] = new Board(hostId);
        _boards[guestId] = new Board(guestId);
    }

    public void Advance(TimeSpan elapsed)
    {
        if (Result != null || elapsed <= TimeSpan.Zero)
            return;
        var step = elapsed > duration - _elapsed ? duration - _elapsed : elapsed;
        _elapsed += step;
        foreach (var board in _boards.Values)
            board.Cook(step.TotalSeconds);
        if (_elapsed < duration)
            return;

        var players = _boards.Values.ToArray();
        var draw = players[0].Score == players[1].Score;
        var winner = players[0].Score > players[1].Score ? players[0] : players[1];
        Result = new MatchFinished(draw ? null : winner.PlayerId, draw,
            players.ToDictionary(board => board.PlayerId, board => board.Score));
    }

    public string? Apply(Guid playerId, PlayerAction command)
    {
        if (Result != null)
            return "Раунд уже завершён.";
        if (!_boards.TryGetValue(playerId, out var board))
            return "Игрок не участвует в раунде.";
        return board.Apply(command, _elapsed);
    }

    public RoundState Snapshot()
    {
        var players = _boards.Values.ToArray();
        var remaining = duration - _elapsed;
        return new RoundState((int)Math.Ceiling(remaining.TotalMilliseconds),
            players[0].ToState(), players[1].ToState());
    }

    private static ProductType ToProductType(IngredientKind kind) => kind switch
    {
        Chicken => ProductType.Chicken,
        Potato => ProductType.Potato,
        Broccoli => ProductType.Broccoli,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Неизвестный тип ингредиента."),
    };

    private sealed class Item(IngredientKind kind, int simId)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public IngredientKind Kind { get; } = kind;
        public int SimId { get; } = simId;
        public int? Slot { get; set; }
    }

    private sealed class Board(Guid playerId)
    {
        private readonly AirFryerSimulation _simulation = new(Settings);
        private readonly List<Item> _items = [];
        private int _orderIndex;
        private TimeSpan _orderStarted;

        public Guid PlayerId { get; } = playerId;
        public int Score { get; private set; }
        private IngredientKind[] Order => Orders[_orderIndex % Orders.Length];

        public void Cook(double seconds)
        {
            var remaining = seconds;
            var maxStep = Settings.DefaultTimeStepSeconds;
            while (remaining > 1e-9)
            {
                var dt = Math.Min(remaining, maxStep);
                _simulation.Step(dt);
                remaining -= dt;
            }
        }

        public string? Apply(PlayerAction command, TimeSpan now)
        {
            switch (command.Action)
            {
                case PlayerActionKind.OpenBasket:
                    if (_simulation.ChamberState.IsBasketOpen)
                        return "Корзина уже открыта.";
                    _simulation.SetBasketOpen(true);
                    return null;
                case PlayerActionKind.CloseBasket:
                    if (!_simulation.ChamberState.IsBasketOpen)
                        return "Корзина уже закрыта.";
                    _simulation.SetBasketOpen(false);
                    return null;
                case PlayerActionKind.SetTemperature:
                    if (command.Temperature is not { } value || value < MinTemperature || value > MaxTemperature)
                        return $"Температура должна быть от {MinTemperature:0} до {MaxTemperature:0} °C.";
                    _simulation.SetTargetTemperature(value);
                    return null;
                case PlayerActionKind.SubmitOrder:
                    return Submit(now);
            }

            if (!_simulation.ChamberState.IsBasketOpen)
                return "Сначала откройте корзину.";

            if (command.Action == PlayerActionKind.AddIngredient)
            {
                if (CheckFreeSlot(command.SlotIndex) is { } slotError)
                    return slotError;
                var kind = command.Ingredient!.Value;
                var simId = _simulation.AddProduct(ToProductType(kind), putInBasket: true);
                _items.Add(new Item(kind, simId) { Slot = command.SlotIndex });
                return null;
            }

            var item = _items.Find(candidate => candidate.Id == command.IngredientId);
            if (item == null)
                return "Продукт не найден среди ваших продуктов.";

            switch (command.Action)
            {
                case PlayerActionKind.MoveIngredient:
                    if (item.Slot == null)
                        return "Продукт лежит на тарелке. Верните его в корзину.";
                    if (CheckFreeSlot(command.SlotIndex) is { } moveError)
                        return moveError;
                    item.Slot = command.SlotIndex;
                    return null;
                case PlayerActionKind.FlipIngredient:
                    if (item.Slot == null)
                        return "Переворачивать можно только продукт в корзине.";
                    _simulation.FlipProduct(item.SimId);
                    return null;
                case PlayerActionKind.TakeIngredient:
                    if (item.Slot == null)
                        return "Продукт уже на тарелке.";
                    if (_items.Count(candidate => candidate.Slot == null) >= PlateLimit)
                        return "На тарелке нет места.";
                    item.Slot = null;
                    _simulation.RemoveProductFromBasket(item.SimId);
                    return null;
                case PlayerActionKind.ReturnIngredient:
                    if (item.Slot != null)
                        return "Продукт уже в корзине.";
                    if (CheckFreeSlot(command.SlotIndex) is { } returnError)
                        return returnError;
                    item.Slot = command.SlotIndex;
                    _simulation.ReturnProductToBasket(item.SimId);
                    return null;
                default:
                    return "Неизвестное действие.";
            }
        }

        private string? CheckFreeSlot(int? slot)
        {
            if (slot is not { } index || index < 0 || index >= SlotCount)
                return "В корзине нет такого места.";
            return _items.Any(item => item.Slot == index) ? "Это место в корзине занято." : null;
        }

        private string? Submit(TimeSpan now)
        {
            var plate = _items.Where(item => item.Slot == null).ToList();
            if (plate.Count == 0)
                return "Тарелка пуста. Достаньте продукты из корзины.";
            var needed = Order.OrderBy(kind => kind).ToArray();
            var served = plate.Select(item => item.Kind).OrderBy(kind => kind).ToArray();
            if (!needed.SequenceEqual(served))
                return $"Состав не совпадает с заказом: нужно {IngredientNames.Describe(Order).ToLowerInvariant()}.";

            var points = plate.Sum(item => _simulation.GetProductState(item.SimId).Stage switch
            {
                ProductStage.Burnt => 1,
                ProductStage.Overcooked => 6,
                ProductStage.Ready => 10,
                _ => 3,
            });
            var seconds = (now - _orderStarted).TotalSeconds;
            points += (int)Math.Max(0, 10 - seconds / 6);
            Score += points;
            foreach (var item in plate)
                _simulation.RemoveProduct(item.SimId);
            _items.RemoveAll(item => item.Slot == null);
            _orderIndex++;
            _orderStarted = now;
            return null;
        }

        private IngredientDetails ToDetails(Item item)
        {
            var state = _simulation.GetProductState(item.SimId);
            return new IngredientDetails(
                item.Id,
                item.Kind,
                item.Slot,
                Math.Round(state.Doneness, 3),
                Math.Round(state.Crust, 3),
                Math.Round(state.Burn, 3),
                state.IsFlipped);
        }

        public PlayerState ToState()
        {
            var chamber = _simulation.ChamberState;
            var details = new BoardDetails(
                chamber.IsBasketOpen,
                chamber.TargetAirTemperatureC,
                Math.Round(chamber.CurrentAirTemperatureC, 1),
                SlotCount,
                _orderIndex + 1,
                Order,
                _items.Where(item => item.Slot != null).Select(ToDetails).ToList(),
                _items.Where(item => item.Slot == null).Select(ToDetails).ToList());
            return new PlayerState(PlayerId, Score, IngredientNames.Describe(Order), BoardDetailsJson.ToElement(details));
        }
    }
}