using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;
using static AirFryArena.Network.Protocol.IngredientKind;

namespace AirFryArena.Client.Game;

// ВРЕМЕННАЯ реализация правил и приготовления для проверки интерфейса.
// Заменяется адаптером Core (участник 1) и Simulation (участник 2), когда они будут готовы:
// интерфейс работает только через IHostedRound и BoardDetails.
public sealed class PracticeRound(TimeSpan duration) : IHostedRound
{
    public const int SlotCount = 6;
    public const int PlateLimit = 6;
    public const double MinTemperature = 80;
    public const double MaxTemperature = 200;
    private const double RoomTemperature = 25;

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

    private sealed record Profile(double CookSeconds, double BurnSeconds);

    private static Profile ProfileOf(IngredientKind kind) => kind switch
    {
        Chicken => new Profile(40, 22),
        Potato => new Profile(28, 18),
        _ => new Profile(16, 12),
    };

    private sealed class Item(IngredientKind kind)
    {
        public Guid Id { get; } = Guid.NewGuid();
        public IngredientKind Kind { get; } = kind;
        public int? Slot { get; set; }
        public double Doneness { get; set; }
        public double CrustBottom { get; set; }
        public double CrustTop { get; set; }
        public double Burn { get; set; }
        public bool Flipped { get; set; }

        public IngredientDetails ToDetails() => new(Id, Kind, Slot, Math.Round(Doneness, 3),
            Math.Round(Math.Min(1, (CrustBottom + CrustTop) / 2), 3), Math.Round(Math.Min(1, Burn), 3), Flipped);
    }

    private sealed class Board(Guid playerId)
    {
        private readonly List<Item> _items = [];
        private int _orderIndex;
        private TimeSpan _orderStarted;
        private bool _open;
        private double _target = 180;
        private double _air = RoomTemperature;

        public Guid PlayerId { get; } = playerId;
        public int Score { get; private set; }
        private IngredientKind[] Order => Orders[_orderIndex % Orders.Length];

        public void Cook(double seconds)
        {
            // Воздух нагревается при закрытой корзине и остывает при открытой.
            var goal = _open ? RoomTemperature : _target;
            _air += (goal - _air) * Math.Min(1, seconds * (_open ? 0.15 : 0.25));
            if (_open)
                return;

            var heat = Math.Max(0, (_air - 70) / 110);
            var inBasket = _items.Where(item => item.Slot != null).ToList();
            var fill = 1 - 0.06 * Math.Max(0, inBasket.Count - 1);
            foreach (var item in inBasket)
            {
                var profile = ProfileOf(item.Kind);
                var rate = seconds * heat * fill;
                item.Doneness += rate / profile.CookSeconds;
                if (item.Flipped)
                {
                    item.CrustTop += rate / profile.CookSeconds;
                    item.CrustBottom += 0.4 * rate / profile.CookSeconds;
                }
                else
                {
                    item.CrustBottom += rate / profile.CookSeconds;
                    item.CrustTop += 0.4 * rate / profile.CookSeconds;
                }
                // Подгорает пережаренный продукт или сторона, которую давно не переворачивали.
                var over = Math.Max(item.Doneness - 1.15, Math.Max(item.CrustBottom, item.CrustTop) - 1.3);
                if (over > 0)
                    item.Burn += rate / profile.BurnSeconds;
            }
        }

        public string? Apply(PlayerAction command, TimeSpan now)
        {
            switch (command.Action)
            {
                case PlayerActionKind.OpenBasket:
                    if (_open)
                        return "Корзина уже открыта.";
                    _open = true;
                    return null;
                case PlayerActionKind.CloseBasket:
                    if (!_open)
                        return "Корзина уже закрыта.";
                    _open = false;
                    return null;
                case PlayerActionKind.SetTemperature:
                    if (command.Temperature is not { } value || value < MinTemperature || value > MaxTemperature)
                        return $"Температура должна быть от {MinTemperature:0} до {MaxTemperature:0} °C.";
                    _target = value;
                    return null;
                case PlayerActionKind.SubmitOrder:
                    return Submit(now);
            }

            if (!_open)
                return "Сначала откройте корзину.";

            if (command.Action == PlayerActionKind.AddIngredient)
            {
                if (CheckFreeSlot(command.SlotIndex) is { } slotError)
                    return slotError;
                _items.Add(new Item(command.Ingredient!.Value) { Slot = command.SlotIndex });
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
                    item.Flipped = !item.Flipped;
                    return null;
                case PlayerActionKind.TakeIngredient:
                    if (item.Slot == null)
                        return "Продукт уже на тарелке.";
                    if (_items.Count(candidate => candidate.Slot == null) >= PlateLimit)
                        return "На тарелке нет места.";
                    item.Slot = null;
                    return null;
                case PlayerActionKind.ReturnIngredient:
                    if (item.Slot != null)
                        return "Продукт уже в корзине.";
                    if (CheckFreeSlot(command.SlotIndex) is { } returnError)
                        return returnError;
                    item.Slot = command.SlotIndex;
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

            var points = plate.Sum(item => item.Burn >= 1 ? 1 : item.Doneness < 0.9 ? 3 : item.Burn > 0.3 ? 6 : 10);
            var seconds = (now - _orderStarted).TotalSeconds;
            points += (int)Math.Max(0, 10 - seconds / 6);
            Score += points;
            _items.RemoveAll(item => item.Slot == null);
            _orderIndex++;
            _orderStarted = now;
            return null;
        }

        public PlayerState ToState()
        {
            var details = new BoardDetails(_open, _target, Math.Round(_air, 1), SlotCount, _orderIndex + 1, Order,
                _items.Where(item => item.Slot != null).Select(item => item.ToDetails()).ToList(),
                _items.Where(item => item.Slot == null).Select(item => item.ToDetails()).ToList());
            return new PlayerState(PlayerId, Score, IngredientNames.Describe(Order), BoardDetailsJson.ToElement(details));
        }
    }
}
