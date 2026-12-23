using System.Collections.ObjectModel;
using AirFryArena.Client.Game;
using AirFryArena.Client.Services;
using AirFryArena.Network.Protocol;
using Basket = AirFryArena.Core.Models.Basket;

namespace AirFryArena.Client.ViewModels;

// Игровой экран. Все значения берутся из снимков состояния партии,
// действия игрока отправляются командами PlayerAction в сессию.
public class GameViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly ActiveMatch _match;
    private readonly Dictionary<Guid, IngredientViewModel> _ingredients = [];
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
    private string _hint = "";
    private int _orderSize;
    private int _readyOnPlate;
    private bool _canServe;
    private TimeSpan _rewardUntil;

    public GameViewModel(MainViewModel main, ActiveMatch match)
    {
        _main = main;
        _match = match;
        PlayerName = match.Session.LocalName;
        OpponentName = match.Session.OpponentName;
        IsNetwork = match.Session.IsNetwork;

        for (var index = 0; index < Basket.DefaultSlotCount; index++)
            Slots.Add(new SlotViewModel(index));

        _match.MessageReceived += OnMessage;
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
        private set => Set(ref _board, value);
    }

    public bool HasState
    {
        get => _hasState;
        private set => Set(ref _hasState, value);
    }

    public TimeSpan Remaining
    {
        get => _remaining;
        private set
        {
            var seconds = Math.Ceiling(Remaining.TotalSeconds);
            if (Set(ref _remaining, value) && seconds != Math.Ceiling(value.TotalSeconds))
            {
                Changed(nameof(RemainingText));
                Changed(nameof(FinalSeconds));
            }
        }
    }

    public string RemainingText => TimeSpan.FromSeconds(Math.Ceiling(Remaining.TotalSeconds)).ToString(@"mm\:ss");
    public bool FinalSeconds => Remaining.TotalSeconds <= 30;

    public int Score
    {
        get => _score;
        private set => Set(ref _score, value);
    }

    public int OpponentScore
    {
        get => _opponentScore;
        private set => Set(ref _opponentScore, value);
    }

    public string Order
    {
        get => _order;
        private set => Set(ref _order, value);
    }

    public int OrderNumber
    {
        get => _orderNumber;
        private set => Set(ref _orderNumber, value);
    }

    public bool BasketOpen
    {
        get => _basketOpen;
        private set
        {
            if (!Set(ref _basketOpen, value)) return;
            if (!value)
            {
                Moving = false;
                SelectedSlot = null;
            }
            Changed(nameof(BasketText));
            Changed(nameof(BasketButtonText));
            RefreshControls();
        }
    }

    public string BasketText => BasketOpen ? "Корзина открыта" : "Идёт нагрев";
    public string BasketButtonText => BasketOpen ? "Закрыть корзину" : "Открыть корзину";

    public double AirTemperature
    {
        get => _airTemperature;
        private set => Set(ref _airTemperature, value);
    }

    public double TargetTemperature
    {
        get => _targetTemperature;
        set
        {
            // Ползунок меняет значение только шагами по 10 градусов.
            var temperature = Math.Clamp(Math.Round(value / 10) * 10, MinTemperature, MaxTemperature);
            if (Set(ref _targetTemperature, temperature) && HasState)
                _ = SendAsync(PlayerActionKind.SetTemperature, temperature: temperature);
        }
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
            Set(ref _selectedIngredient, value);
            if (value != null)
                value.IsSelected = true;
            Changed(nameof(HasSelection));
            RefreshControls();
        }
    }

    public bool HasSelection => SelectedIngredient != null;

    public bool SelectedInBasket => SelectedIngredient is { InBasket: true };
    public bool SelectedOnPlate => SelectedIngredient is { InBasket: false };
    public bool CanAdd => BasketOpen && !Moving && FreeSlots > 0;
    public bool CanHandle => BasketOpen && SelectedInBasket;
    public bool CanTake => CanHandle && Plate.Count < Slots.Count;
    public bool CanReturn => CanAdd && SelectedOnPlate;
    public bool CanSubmit => HasState && Plate.Count > 0;
    public string SlotHint => SelectedSlot is int slot ? $"Место {slot + 1}" : "";
    public string BasketCount => $"{Slots.Count - FreeSlots} / {Slots.Count}";
    public string PlateProgress => $"{_readyOnPlate} / {_orderSize}";
    public bool CanServe => _canServe;
    public string Hint => Moving ? "Выберите свободное место. Esc — отменить."
        : SelectedSlot is int slot ? $"Место {slot + 1} выбрано. Добавьте продукт справа." : _hint;
    private bool _moving;
    public bool Moving
    {
        get => _moving;
        private set
        {
            if (!Set(ref _moving, value)) return;
            Changed(nameof(CanAdd));
            Changed(nameof(Hint));
            Changed(nameof(QuickActions));
        }
    }

    public bool QuickActions => CanHandle && !Moving;
    public bool CanMove => CanHandle && FreeSlots > 0;
    public bool FromStrip { get; private set; }

    public void BeginMove()
    {
        if (!CanMove) return;
        SetStatus(null, false);
        Moving = true;
    }

    private void RefreshControls()
    {
        Changed(nameof(SelectedInBasket));
        Changed(nameof(SelectedOnPlate));
        Changed(nameof(CanAdd));
        Changed(nameof(CanHandle));
        Changed(nameof(QuickActions));
        Changed(nameof(CanMove));
        Changed(nameof(Hint));
        Changed(nameof(CanTake));
        Changed(nameof(CanReturn));
        Changed(nameof(CanSubmit));
        Changed(nameof(SlotHint));
        Changed(nameof(BasketCount));
        foreach (var slot in Slots)
            slot.IsSelected = slot.Index == (SelectedIngredient?.Slot ?? SelectedSlot);
    }

    public int? SelectedSlot
    {
        get => _selectedSlot;
        private set
        {
            Set(ref _selectedSlot, value);
            RefreshControls();
        }
    }

    public string? Status
    {
        get => _status;
        private set
        {
            if (!Set(ref _status, value)) return;
            Changed(nameof(HasStatus));
            Changed(nameof(ShowReward));
        }
    }

    public bool ShowReward => HasStatus && !StatusIsError;
    public bool HasStatus => Status != null;
    public bool StatusIsError
    {
        get => _statusIsError;
        private set => Set(ref _statusIsError, value);
    }

    public Task Add(IngredientKind kind)
    {
        if (!CanAdd) return Task.CompletedTask;
        // Если место не указано, ведущий выберет свободное при обработке команды.
        var target = SelectedSlot;
        ClearSelection();
        return SendAsync(PlayerActionKind.AddIngredient, ingredient: kind, slot: target);
    }
    public Task ToggleBasket() => SendAsync(BasketOpen ? PlayerActionKind.CloseBasket : PlayerActionKind.OpenBasket);
    public Task Flip() => CanHandle && !Moving ? SendAsync(PlayerActionKind.FlipIngredient, SelectedIngredient?.Id) : Task.CompletedTask;
    public Task Take() => CanTake && !Moving ? SendAsync(PlayerActionKind.TakeIngredient, SelectedIngredient?.Id) : Task.CompletedTask;
    public Task ReturnToBasket() => CanReturn ? SendAsync(PlayerActionKind.ReturnIngredient, SelectedIngredient?.Id) : Task.CompletedTask;
    public Task Submit() => SendAsync(PlayerActionKind.SubmitOrder);
    private bool _bookOpen;
    public bool BookOpen
    {
        get => _bookOpen;
        private set { if (Set(ref _bookOpen, value)) _main.Music.Suspended = value; }
    }
    public void ShowBook() => BookOpen = true;
    public void HideBook() => BookOpen = false;

    private bool _confirmExit;
    public bool ConfirmExit
    {
        get => _confirmExit;
        private set { if (Set(ref _confirmExit, value)) _main.Music.Suspended = value; }
    }

    public void AskExit() => ConfirmExit = true;

    private Guid? _discardId;
    public bool ConfirmDiscard => _discardId != null;
    public void AskDiscard()
    {
        if (!SelectedOnPlate) return;
        _discardId = SelectedIngredient!.Id;
        _main.Music.Suspended = true;
        Changed(nameof(ConfirmDiscard));
    }

    public void CancelDiscard()
    {
        _discardId = null;
        _main.Music.Suspended = false;
        Changed(nameof(ConfirmDiscard));
    }

    public Task Discard()
    {
        if (_discardId is not Guid id) return Task.CompletedTask;
        CancelDiscard();
        return SendAsync(PlayerActionKind.DiscardFromPlate, id);
    }

    public void Resume() => ConfirmExit = false;

    public IReadOnlyList<Avalonia.Media.Imaging.Bitmap> OrderIcons { get; private set; } = [];

    public void Exit() => _main.LeaveMatch("Вы вышли из партии.");
    public void Hotter() => TargetTemperature += 10;
    public void Cooler() => TargetTemperature -= 10;
    public void SelectPlate(IngredientViewModel item) => SelectIngredient(SelectedIngredient == item ? null : item.Id);
    public void ClearSelection() => SelectIngredient(null);
    public Task SelectCard(SlotViewModel slot) => ClickSlotAsync(slot.Index, true);
    public Task SelectSlot(SlotViewModel slot) => ClickSlotAsync(slot.Index);

    protected override void OnDisposing() => _match.MessageReceived -= OnMessage;

    // Выбор продукта из сцены или из панели. null снимает выбор.
    public void SelectIngredient(Guid? id)
    {
        SetStatus(null, false);
        SelectedIngredient = id is { } key && _ingredients.TryGetValue(key, out var item) ? item : null;
        Moving = false;
        SelectedSlot = null;
    }

    // Пустая ячейка становится местом для следующей порции. Перенос включается отдельно.
    public Task ClickSlotAsync(int index, bool fromStrip = false)
    {
        if (index < 0 || index >= Slots.Count) return Task.CompletedTask;
        if (Slots[index].Ingredient is { } item)
        {
            FromStrip = fromStrip;
            SelectIngredient(SelectedIngredient == item ? null : item.Id);
            return Task.CompletedTask;
        }
        if (!BasketOpen)
        {
            SetStatus("Откройте корзину, чтобы выбрать место.", true);
            return Task.CompletedTask;
        }
        var target = SelectedSlot == index ? (int?)null : index;
        var selected = SelectedIngredient;
        bool move = Moving;
        ClearSelection();
        if (move && selected != null)
            return SendAsync(PlayerActionKind.MoveIngredient, selected.Id, slot: index);
        SelectedSlot = target;
        return Task.CompletedTask;
    }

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
        if (mine.Score > Score)
        {
            _rewardUntil = Remaining - TimeSpan.FromSeconds(2);
            SetStatus($"Заказ подан! +{mine.Score - Score} очков", false);
        }
        else if (ShowReward && Remaining <= _rewardUntil)
            SetStatus(null, false);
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
        if (OrderNumber != board.OrderNumber || OrderIcons.Count == 0)
        {
            OrderIcons = board.OrderItems.Select(IngredientViewModel.IconFor).ToArray();
            Changed(nameof(OrderIcons));
        }
        OrderNumber = board.OrderNumber;
        BasketOpen = board.BasketOpen;
        AirTemperature = board.AirTemperature;
        SyncIngredients(board);
        UpdateOrder(board);
    }

    private void SyncIngredients(BoardDetails board)
    {
        var oldCount = _ingredients.Count;
        var oldPlateCount = Plate.Count;
        var oldSelection = SelectedIngredient?.Slot;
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

        if (_discardId is Guid pending && !Plate.Any(item => item.Id == pending))
            CancelDiscard();
        if ((oldSelection != null && SelectedOnPlate) || (oldSelection == null && SelectedInBasket))
            ClearSelection();
        if (oldCount != _ingredients.Count || oldPlateCount != Plate.Count || oldSelection != SelectedIngredient?.Slot)
            RefreshControls();
    }

    // Только подсказки для экрана. Окончательное решение о подаче принимает Core.
    private void UpdateOrder(BoardDetails board)
    {
        var needed = board.OrderItems.ToList();
        var extra = false;
        foreach (var item in Plate)
            if (item.Ready && !needed.Remove(item.Kind))
                extra = true;

        int ready = board.OrderItems.Count - needed.Count;
        if (_orderSize != board.OrderItems.Count || _readyOnPlate != ready)
        {
            _orderSize = board.OrderItems.Count;
            _readyOnPlate = ready;
            Changed(nameof(PlateProgress));
        }
        Set(ref _canServe, needed.Count == 0 && Plate.Count == ready, nameof(CanServe));
        var hint = Plate.Count == Slots.Count && FreeSlots == 0 && !CanServe
            ? "Выберите лишнюю порцию на тарелке и нажмите «Убрать»."
            : Slots.Any(slot => slot.Ingredient?.Danger == true) ? "Продукт подгорает! Откройте корзину и достаньте его."
            : CanServe ? "Всё готово. Подайте заказ!"
            : (extra || Plate.Any(x => !x.Ready)) && FreeSlots == 0 ? "Корзина полна. Выберите лишнюю порцию на тарелке, чтобы убрать её."
            : extra ? "Верните лишнюю порцию в корзину."
            : Plate.Any(x => !x.Ready) ? "Верните сырые порции в корзину. Готовность нужна от 85%."
            : board.Basket.Any(x => x.Doneness >= AirFryArena.Core.Models.Product.ReadyThreshold)
                ? "Готовые порции можно переложить на тарелку."
            : board.Basket.Count == 0 ? (BasketOpen ? "Добавьте продукты справа." : "Откройте корзину и добавьте продукты.")
            : BasketOpen ? "Закройте корзину, чтобы начать нагрев."
            : "Следите за готовностью. Для подачи нужно 85%.";
        Set(ref _hint, hint, nameof(Hint));
    }

    private void SetStatus(string? text, bool isError)
    {
        StatusIsError = isError;
        Status = text;
    }
}
