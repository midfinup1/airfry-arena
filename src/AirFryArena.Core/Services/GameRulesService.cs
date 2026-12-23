using AirFryArena.Core.Commands;
using AirFryArena.Core.Enums;
using AirFryArena.Core.Models;

namespace AirFryArena.Core.Services;

public sealed class GameRulesService
{
    private readonly ICookingSimulator _cookingSimulator;

    public GameRulesService(ICookingSimulator cookingSimulator)
    {
        _cookingSimulator = cookingSimulator ?? throw new ArgumentNullException(nameof(cookingSimulator));
    }

    /// Запускает раунд для обоих игроков и выдаёт первый заказ.
    public CommandResult StartRound(GameState state, IEnumerable<Order> ordersQueue, TimeSpan? duration = null)
    {
        if (state.Phase == SessionPhase.Playing)
            return CommandResult.Fail("Раунд уже запущен.");

        var roundDuration = duration ?? TimeSpan.FromMinutes(3);
        if (roundDuration <= TimeSpan.Zero)
            return CommandResult.Fail("Длительность раунда должна быть положительной.");

        var orders = ordersQueue.ToList();
        if (orders.Count == 0)
            return CommandResult.Fail("Список заказов пуст — невозможно начать раунд.");

        state.Phase = SessionPhase.Playing;
        state.RemainingTime = roundDuration;
        state.Orders.Clear();
        state.Orders.AddRange(orders);

        foreach (var player in state.Players)
        {
            player.Score = 0;
            player.CurrentOrderIndex = 0;
            player.Plate.Clear();
            player.Basket.IsOpen = false;
            player.Basket.TargetTemperature = Basket.DefaultTemperature;
            player.Basket.AirTemperature = 20.0;
            Array.Clear(player.Basket.Slots, 0, player.Basket.Slots.Length);
        }

        return CommandResult.Ok();
    }

    /// Продвигает игровой таймер и вызывает расчёт приготовления участника 2.
 
    public void Tick(GameState state, double deltaSeconds)
    {
        if (state.Phase != SessionPhase.Playing || deltaSeconds <= 0)
            return;

        if (!double.IsFinite(deltaSeconds))
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds));

        var step = deltaSeconds >= state.RemainingTime.TotalSeconds
            ? state.RemainingTime : TimeSpan.FromSeconds(deltaSeconds);
        state.RemainingTime -= step;

        foreach (var player in state.Players)
        {
            _cookingSimulator.UpdatePlayerCooking(player, step.TotalSeconds);
        }

        if (state.RemainingTime == TimeSpan.Zero)
        {
            state.Phase = SessionPhase.Finished;
        }
    }

    /// Единая точка обработки игровых команд.
    public CommandResult ExecuteCommand(GameState state, GameCommand command)
    {
        if (state.Phase != SessionPhase.Playing)
            return CommandResult.Fail("Команда недоступна: раунд не идёт.");

        var player = state.Players.FirstOrDefault(p => p.Id == command.PlayerId);
        if (player is null)
            return CommandResult.Fail("Игрок не найден.");

        return command.Type switch
        {
            GameCommandType.ToggleBasket => HandleToggleBasket(player, command),
            GameCommandType.SetTemperature => HandleSetTemperature(player, command),
            GameCommandType.AddProduct => HandleAddProduct(player, command),
            GameCommandType.MoveProduct => HandleMoveProduct(player, command),
            GameCommandType.FlipProduct => HandleFlipProduct(player, command),
            GameCommandType.RemoveToPlate => HandleRemoveToPlate(player, command),
            GameCommandType.ReturnToBasket => HandleReturnToBasket(player, command),
            GameCommandType.DiscardFromPlate => HandleDiscard(player, command),
            GameCommandType.SubmitOrder => HandleSubmitOrder(state, player),
            _ => CommandResult.Fail("Неизвестная команда.")
        };
    }

    private CommandResult HandleToggleBasket(PlayerState player, GameCommand command)
    {
        if (player.Basket.IsOpen == command.BasketOpenState)
            return CommandResult.Fail(player.Basket.IsOpen ? "Корзина уже открыта." : "Корзина уже закрыта.");
        player.Basket.IsOpen = command.BasketOpenState ?? !player.Basket.IsOpen;
        return CommandResult.Ok();
    }

    private CommandResult HandleSetTemperature(PlayerState player, GameCommand command)
    {
        if (command.TargetTemperature is null)
            return CommandResult.Fail("Не указана температура.");

        double temp = command.TargetTemperature.Value;
        if (!double.IsFinite(temp) || temp < Basket.MinTemperature || temp > Basket.MaxTemperature)
            return CommandResult.Fail($"Температура должна быть от {Basket.MinTemperature} до {Basket.MaxTemperature} °C.");

        player.Basket.TargetTemperature = temp;
        return CommandResult.Ok();
    }

    private CommandResult HandleAddProduct(PlayerState player, GameCommand command)
    {
        if (!player.Basket.IsOpen)
            return CommandResult.Fail("Сначала откройте корзину.");

        if (command.ProductType is null || !Enum.IsDefined(command.ProductType.Value))
            return CommandResult.Fail("Не указан тип продукта.");

        int slot = command.TargetSlotIndex ?? FindFirstFreeSlot(player.Basket);
        if (slot < 0 || slot >= player.Basket.Slots.Length)
            return CommandResult.Fail("В корзине нет свободного места или указан неверный слот.");

        if (player.Basket.Slots[slot] is not null)
            return CommandResult.Fail("Выбранное место в корзине уже занято.");

        var product = new Product
        {
            OwnerId = player.Id,
            Type = command.ProductType.Value,
            BasketSlotIndex = slot
        };
        _cookingSimulator.InitializeProduct(product);
        player.Basket.Slots[slot] = product;
        return CommandResult.Ok();
    }

    private CommandResult HandleMoveProduct(PlayerState player, GameCommand command)
    {
        if (!player.Basket.IsOpen)
            return CommandResult.Fail("Сначала откройте корзину.");

        if (command.ProductId is null)
            return CommandResult.Fail("Не указан продукт для перемещения.");

        int currentSlot = FindProductSlot(player.Basket, command.ProductId.Value);
        if (currentSlot < 0)
            return CommandResult.Fail("Продукт не найден в корзине.");

        if (command.TargetSlotIndex is null || command.TargetSlotIndex < 0 || command.TargetSlotIndex >= player.Basket.Slots.Length)
            return CommandResult.Fail("Некорректное целевое место.");

        int targetSlot = command.TargetSlotIndex.Value;
        if (player.Basket.Slots[targetSlot] is not null)
            return CommandResult.Fail("Целевое место уже занято.");

        var product = player.Basket.Slots[currentSlot]!;
        if (product.OwnerId != player.Id)
            return CommandResult.Fail("Нельзя перемещать чужой продукт.");
        player.Basket.Slots[currentSlot] = null;
        player.Basket.Slots[targetSlot] = product;
        product.BasketSlotIndex = targetSlot;

        return CommandResult.Ok();
    }

    private CommandResult HandleFlipProduct(PlayerState player, GameCommand command)
    {
        if (!player.Basket.IsOpen)
            return CommandResult.Fail("Сначала откройте корзину.");

        if (command.ProductId is null)
            return CommandResult.Fail("Не указан продукт для переворота.");

        int slot = FindProductSlot(player.Basket, command.ProductId.Value);
        if (slot < 0)
            return CommandResult.Fail("Продукт не найден в корзине.");

        var product = player.Basket.Slots[slot]!;
        if (product.OwnerId != player.Id)
            return CommandResult.Fail("Нельзя переворачивать чужой продукт.");

        product.IsFlipped = !product.IsFlipped;
        return CommandResult.Ok();
    }


    private CommandResult HandleRemoveToPlate(PlayerState player, GameCommand command)
    {
        if (!player.Basket.IsOpen)
            return CommandResult.Fail("Сначала откройте корзину.");

        if (command.ProductId is null)
            return CommandResult.Fail("Не указан продукт для извлечения.");

        int slot = FindProductSlot(player.Basket, command.ProductId.Value);
        if (slot < 0)
            return CommandResult.Fail("Продукт не найден в корзине.");

        if (player.Plate.Count >= Basket.DefaultSlotCount)
            return CommandResult.Fail("На тарелке нет места.");

        var product = player.Basket.Slots[slot]!;
        if (product.OwnerId != player.Id)
            return CommandResult.Fail("Нельзя забирать чужой продукт.");
        player.Basket.Slots[slot] = null;
        product.BasketSlotIndex = null;
        player.Plate.Add(product);

        return CommandResult.Ok();
    }

    private CommandResult HandleReturnToBasket(PlayerState player, GameCommand command)
    {
        if (!player.Basket.IsOpen)
            return CommandResult.Fail("Сначала откройте корзину.");

        if (command.ProductId is null)
            return CommandResult.Fail("Не указан продукт для возврата.");

        var product = player.Plate.FirstOrDefault(p => p.Id == command.ProductId.Value);
        if (product is null)
            return CommandResult.Fail("Продукт не найден на тарелке.");

        if (product.OwnerId != player.Id)
            return CommandResult.Fail("Нельзя возвращать чужой продукт.");

        int slot = command.TargetSlotIndex ?? FindFirstFreeSlot(player.Basket);
        if (slot < 0 || slot >= player.Basket.Slots.Length)
            return CommandResult.Fail("В корзине нет свободного места или указан неверный слот.");

        if (player.Basket.Slots[slot] is not null)
            return CommandResult.Fail("Указанное место в корзине уже занято.");

        player.Plate.Remove(product);
        product.BasketSlotIndex = slot;
        player.Basket.Slots[slot] = product;

        return CommandResult.Ok();
    }


    private static CommandResult HandleDiscard(PlayerState player, GameCommand command)
    {
        var product = player.Plate.FirstOrDefault(item => item.Id == command.ProductId);
        if (product is null)
            return CommandResult.Fail("Этой порции нет на тарелке.");

        if (product.OwnerId != player.Id)
            return CommandResult.Fail("Нельзя выбрасывать чужой продукт.");

        player.Plate.Remove(product);
        return CommandResult.Ok();
    }


    private CommandResult HandleSubmitOrder(GameState state, PlayerState player)
    {
        var order = state.GetCurrentOrder(player);
        if (order is null)
            return CommandResult.Fail("У игрока нет активного заказа.");

        if (player.Plate.Count == 0)
            return CommandResult.Fail("Тарелка пуста — сначала достаньте готовые продукты.");

        var required = order.RequiredItems
            .SelectMany(item => Enumerable.Repeat(item.ProductType, item.Quantity)).Order();
        if (!required.SequenceEqual(player.Plate.Select(product => product.Type).Order()))
            return CommandResult.Fail("Проверьте состав заказа и количество порций на тарелке.");

        if (player.Plate.Any(product => !(product.Readiness >= Product.ReadyThreshold)))
            return CommandResult.Fail("Блюдо ещё не готово. Верните недоготовленные продукты в корзину.");

        double avgCrust = player.Plate.Average(p => p.Crust);
        double avgBurn = player.Plate.Average(p => p.Burn);

        int earnedPoints = (int)Math.Round(order.BasePoints + avgCrust * 25 - (avgBurn > 0.2 ? avgBurn * 50 : 0));
        player.Score += Math.Max(10, earnedPoints);

        player.Plate.Clear();
        player.CurrentOrderIndex++;

        return CommandResult.Ok();
    }
    /// Определяет победителя или ничью по итогам раунда.
   
    public RoundResult GetRoundResult(GameState state)
    {
        var standings = state.Players
            .OrderByDescending(p => p.Score)
            .Select(p => (p.Id, p.Name, p.Score))
            .ToList();

        if (standings.Count == 0)
            return new RoundResult(true, null, null, 0, standings);

        int maxScore = standings[0].Score;
        var leaders = standings.Where(s => s.Score == maxScore).ToList();

        if (leaders.Count > 1)
            return new RoundResult(true, null, null, maxScore, standings);

        var winner = leaders[0];
        return new RoundResult(false, winner.Id, winner.Name, winner.Score, standings);
    }


    private static int FindFirstFreeSlot(Basket basket)
    {
        for (int i = 0; i < basket.Slots.Length; i++)
        {
            if (basket.Slots[i] is null)
                return i;
        }
        return -1;
    }

    private static int FindProductSlot(Basket basket, Guid productId)
    {
        for (int i = 0; i < basket.Slots.Length; i++)
        {
            if (basket.Slots[i]?.Id == productId)
                return i;
        }
        return -1;
    }
}
