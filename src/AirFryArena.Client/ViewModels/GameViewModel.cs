using System.Collections.ObjectModel;
using AirFryArena.Client.Game;
using AirFryArena.Client.Services;
using AirFryArena.Network.Protocol;
using Basket = AirFryArena.Core.Models.Basket;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace AirFryArena.Client.ViewModels;

// Игровой экран. Все значения берутся из снимков состояния партии,
// действия игрока отправляются командами PlayerAction в сессию.
public class GameViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly ActiveMatch _match;
    private readonly Dictionary<Guid, IngredientViewModel> _ingredients = [];
    private readonly ObservableAsPropertyHelper<string> _remainingText;
    private BoardDetails? _board;
    private TimeSpan _remaining;
    private int _score;
    private int _opponentScore;
    private string _order = "—";
    private int _orderNumber;
    private bool _basketOpen;
    private double _airTemperature;
    private double _targetTemperature = Basket.DefaultTemperature;
    private bool _hasState;
    private IngredientViewModel? _selectedIngredient;
    private int? _selectedSlot;
    private string? _status;
    private bool _statusIsError;
    private bool _selectedInBasket;
    private bool _selectedOnPlate;

    public GameViewModel(MainViewModel main, ActiveMatch match)
    {
        _main = main;
        _match = match;
        PlayerName = match.Session.LocalName;
        OpponentName = match.Session.OpponentName;
        IsNetwork = match.Session.IsNetwork;

        _remainingText = Track(this.WhenAnyValue(x => x.Remaining)
            .Select(time => time.ToString(@"m\:ss"))
            .ToProperty(this, x => x.RemainingText));

        // Доступность команд зависит от состояния корзины, выбора и тарелки.
        var selectedInBasket = this.WhenAnyValue(x => x.SelectedInBasket, x => x.BasketOpen,
            (inBasket, open) => open && inBasket);
        var selectedOnPlate = this.WhenAnyValue(x => x.SelectedOnPlate, x => x.BasketOpen, x => x.FreeSlots,
            (onPlate, open, free) => open && onPlate && free > 0);
        var canAdd = this.WhenAnyValue(x => x.BasketOpen, x => x.FreeSlots, (open, free) => open && free > 0);
        var canSubmit = this.WhenAnyValue(x => x.PlateCount, x => x.HasState, (count, ready) => count > 0 && ready);

        AddCommand = ReactiveCommand.CreateFromTask<IngredientKind>(kind =>
            SendAsync(PlayerActionKind.AddIngredient, ingredient: kind, slot: TargetSlot()), canAdd);
        FlipCommand = ReactiveCommand.CreateFromTask(() =>
            SendAsync(PlayerActionKind.FlipIngredient, SelectedIngredient?.Id), selectedInBasket);
        TakeCommand = ReactiveCommand.CreateFromTask(() =>
            SendAsync(PlayerActionKind.TakeIngredient, SelectedIngredient?.Id), selectedInBasket);
        ReturnCommand = ReactiveCommand.CreateFromTask(() =>
            SendAsync(PlayerActionKind.ReturnIngredient, SelectedIngredient?.Id, slot: TargetSlot()), selectedOnPlate);
        ToggleBasketCommand = ReactiveCommand.CreateFromTask(() =>
            SendAsync(BasketOpen ? PlayerActionKind.CloseBasket : PlayerActionKind.OpenBasket),
            this.WhenAnyValue(x => x.HasState));
        SubmitCommand = ReactiveCommand.CreateFromTask(() => SendAsync(PlayerActionKind.SubmitOrder), canSubmit);
        SlotClickCommand = ReactiveCommand.CreateFromTask<SlotViewModel>(slot => ClickSlotAsync(slot.Index));
        PlateClickCommand = ReactiveCommand.Create<IngredientViewModel>(item => SelectIngredient(item.Id));
        ExitCommand = ReactiveCommand.Create(() => _main.LeaveMatch("Вы вышли из партии."));

        for (var index = 0; index < Basket.DefaultSlotCount; index++)
            Slots.Add(new SlotViewModel(index));

        // Температура отправляется после того, как игрок перестал двигать ползунок.
        Track(this.WhenAnyValue(x => x.TargetTemperature)
            .Throttle(TimeSpan.FromMilliseconds(300))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(value =>
            {
                if (_board != null && Math.Abs(_board.TargetTemperature - value) > 0.5)
                    _ = SendAsync(PlayerActionKind.SetTemperature, temperature: value);
            }));

        Track(Signal.FromEvent<ProtocolMessage>(
                handler => _match.MessageReceived += handler,
                handler => _match.MessageReceived -= handler)
            .Subscribe(OnMessage));

        if (_match.LatestSnapshot is { } snapshot)
            Apply(snapshot.State);
    }

    public string PlayerName { get; }
    public string OpponentName { get; }
    public bool IsNetwork { get; }

    public ObservableCollection<SlotViewModel> Slots { get; } = [];
    public ObservableCollection<IngredientViewModel> Plate { get; } = [];

    // Текущие данные аэрогриля игрока. По ним графика (участник 3) строит сцену.
    public BoardDetails? Board
    {
        get => _board;
        private set => this.RaiseAndSetIfChanged(ref _board, value);
    }

    public bool HasState
    {
        get => _hasState;
        private set => this.RaiseAndSetIfChanged(ref _hasState, value);
    }

    public TimeSpan Remaining
    {
        get => _remaining;
        private set => this.RaiseAndSetIfChanged(ref _remaining, value);
    }

    public string RemainingText => _remainingText.Value;

    public int Score
    {
        get => _score;
        private set => this.RaiseAndSetIfChanged(ref _score, value);
    }

    public int OpponentScore
    {
        get => _opponentScore;
        private set => this.RaiseAndSetIfChanged(ref _opponentScore, value);
    }

    public string Order
    {
        get => _order;
        private set => this.RaiseAndSetIfChanged(ref _order, value);
    }

    public int OrderNumber
    {
        get => _orderNumber;
        private set => this.RaiseAndSetIfChanged(ref _orderNumber, value);
    }

    public bool BasketOpen
    {
        get => _basketOpen;
        private set
        {
            this.RaiseAndSetIfChanged(ref _basketOpen, value);
            this.RaisePropertyChanged(nameof(BasketText));
            this.RaisePropertyChanged(nameof(BasketButtonText));
        }
    }

    public string BasketText => BasketOpen ? "Корзина открыта — нагрев остановлен" : "Корзина закрыта — идёт нагрев";
    public string BasketButtonText => BasketOpen ? "Закрыть корзину" : "Открыть корзину";

    public double AirTemperature
    {
        get => _airTemperature;
        private set => this.RaiseAndSetIfChanged(ref _airTemperature, value);
    }

    public double TargetTemperature
    {
        get => _targetTemperature;
        set => this.RaiseAndSetIfChanged(ref _targetTemperature, value);
    }

    public double MinTemperature => Basket.MinTemperature;
    public double MaxTemperature => Basket.MaxTemperature;

    public int FreeSlots => Slots.Count(slot => slot.IsEmpty);
    public int PlateCount => Plate.Count;

    public IngredientViewModel? SelectedIngredient
    {
        get => _selectedIngredient;
        private set
        {
            if (_selectedIngredient != null)
                _selectedIngredient.IsSelected = false;
            this.RaiseAndSetIfChanged(ref _selectedIngredient, value);
            if (value != null)
                value.IsSelected = true;
            this.RaisePropertyChanged(nameof(HasSelection));
            UpdateSelectionFlags();
        }
    }

    public bool HasSelection => SelectedIngredient != null;

    public bool SelectedInBasket
    {
        get => _selectedInBasket;
        private set => this.RaiseAndSetIfChanged(ref _selectedInBasket, value);
    }

    public bool SelectedOnPlate
    {
        get => _selectedOnPlate;
        private set => this.RaiseAndSetIfChanged(ref _selectedOnPlate, value);
    }

    private void UpdateSelectionFlags()
    {
        SelectedInBasket = SelectedIngredient is { InBasket: true };
        SelectedOnPlate = SelectedIngredient is { InBasket: false };
    }

    public int? SelectedSlot
    {
        get => _selectedSlot;
        private set
        {
            this.RaiseAndSetIfChanged(ref _selectedSlot, value);
            foreach (var slot in Slots)
                slot.IsSelected = slot.Index == value;
        }
    }

    public string? Status
    {
        get => _status;
        private set => this.RaiseAndSetIfChanged(ref _status, value);
    }

    public bool StatusIsError
    {
        get => _statusIsError;
        private set => this.RaiseAndSetIfChanged(ref _statusIsError, value);
    }

    public ReactiveCommand<IngredientKind, RxVoid> AddCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> FlipCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> TakeCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> ReturnCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> ToggleBasketCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> SubmitCommand { get; }
    public ReactiveCommand<SlotViewModel, RxVoid> SlotClickCommand { get; }
    public ReactiveCommand<IngredientViewModel, RxVoid> PlateClickCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> ExitCommand { get; }

    // Выбор продукта из сцены или из панели. null снимает выбор.
    public void SelectIngredient(Guid? id)
    {
        SelectedIngredient = id is { } key && _ingredients.TryGetValue(key, out var item) ? item : null;
        if (SelectedIngredient != null)
            SelectedSlot = null;
    }

    // Нажатие на место в корзине (кнопка или объект в сцене):
    // занятое место выбирает продукт, свободное — перемещает или возвращает выбранный продукт.
    public Task ClickSlotAsync(int index)
    {
        if (index < 0 || index >= Slots.Count)
            return Task.CompletedTask;
        var slot = Slots[index];
        if (slot.Ingredient != null)
        {
            SelectIngredient(slot.Ingredient.Id);
            return Task.CompletedTask;
        }
        if (SelectedIngredient is { } selected)
            return SendAsync(selected.InBasket ? PlayerActionKind.MoveIngredient : PlayerActionKind.ReturnIngredient,
                selected.Id, slot: index);
        SelectedSlot = SelectedSlot == index ? null : index;
        return Task.CompletedTask;
    }

    private int TargetSlot() =>
        SelectedSlot is { } index && Slots[index].IsEmpty ? index : Slots.FirstOrDefault(slot => slot.IsEmpty)?.Index ?? 0;

    private async Task SendAsync(PlayerActionKind action, Guid? ingredientId = null,
        int? slot = null, double? temperature = null, IngredientKind? ingredient = null)
    {
        try
        {
            await _match.Session.SubmitAsync(new PlayerAction(Guid.NewGuid(), action,
                ingredientId, slot, temperature, ingredient));
            SetStatus(null, false);
        }
        catch (Exception error) when (error is System.Threading.Channels.ChannelClosedException
            or ObjectDisposedException or OperationCanceledException or ProtocolException)
        {
            SetStatus("Команда не отправлена: партия уже завершена.", true);
        }
    }

    private void OnMessage(ProtocolMessage message)
    {
        switch (message)
        {
            case StateSnapshot snapshot:
                Apply(snapshot.State);
                break;
            case ProtocolError error:
                SetStatus(error.Message, true);
                break;
        }
    }

    private void Apply(RoundState state)
    {
        var mine = state.Host.PlayerId == _match.Session.LocalId ? state.Host : state.Guest;
        var other = ReferenceEquals(mine, state.Host) ? state.Guest : state.Host;
        Remaining = TimeSpan.FromMilliseconds(state.RemainingMilliseconds);
        Score = mine.Score;
        OpponentScore = other.Score;
        Order = mine.Order;

        var board = BoardDetailsJson.Read(mine.Details);
        if (board == null)
            return;
        if (!HasState)
            TargetTemperature = board.TargetTemperature;
        HasState = true;
        Board = board;
        OrderNumber = board.OrderNumber;
        BasketOpen = board.BasketOpen;
        AirTemperature = board.AirTemperature;
        SyncIngredients(board);
    }

    private void SyncIngredients(BoardDetails board)
    {
        var present = new HashSet<Guid>();
        IngredientViewModel Get(IngredientDetails details)
        {
            present.Add(details.Id);
            if (!_ingredients.TryGetValue(details.Id, out var item))
                _ingredients[details.Id] = item = new IngredientViewModel(details.Id, details.Kind);
            item.Update(details);
            return item;
        }

        var bySlot = board.Basket.Where(item => item.Slot != null).ToDictionary(item => item.Slot!.Value, Get);
        foreach (var slot in Slots)
            slot.Ingredient = bySlot.GetValueOrDefault(slot.Index);

        var plate = board.Plate.Select(Get).ToList();
        if (!plate.SequenceEqual(Plate))
        {
            Plate.Clear();
            foreach (var item in plate)
                Plate.Add(item);
        }

        foreach (var id in _ingredients.Keys.Where(id => !present.Contains(id)).ToList())
        {
            if (SelectedIngredient?.Id == id)
                SelectedIngredient = null;
            _ingredients.Remove(id);
        }
        if (SelectedSlot is { } selected && !Slots[selected].IsEmpty)
            SelectedSlot = null;

        this.RaisePropertyChanged(nameof(FreeSlots));
        this.RaisePropertyChanged(nameof(PlateCount));
        // Продукт мог переместиться между корзиной и тарелкой.
        UpdateSelectionFlags();
    }

    private void SetStatus(string? text, bool isError)
    {
        Status = text;
        StatusIsError = isError;
    }
}
