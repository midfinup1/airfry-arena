using AirFryArena.Core.Commands;
using AirFryArena.Core.Enums;
using AirFryArena.Core.Models;

namespace AirFryArena.Core.Services;

public sealed class GameRulesService
{
    private readonly ICookingSimulator _cookingSimulator;

    public GameRulesService(ICookingSimulator? cookingSimulator = null)
    {
        _cookingSimulator = cookingSimulator ?? new DummyCookingSimulator();
    }

    /// <summary>
    /// Запускает раунд для обоих игроков и выдаёт первый заказ.
    /// </summary>
    public CommandResult StartRound(GameState state, IEnumerable<Order> ordersQueue)
    {
        if (state.Phase == SessionPhase.Playing)
            return CommandResult.Fail("Раунд уже запущен.");

        var orders = ordersQueue.ToList();
        if (orders.Count == 0)
            return CommandResult.Fail("Список заказов пуст — невозможно начать раунд.");

        state.Phase = SessionPhase.Playing;
        state.RemainingTime = TimeSpan.FromMinutes(3);
        state.Orders.Clear();
        state.Orders.AddRange(orders);

        foreach (var player in state.Players)
        {
            player.Score = 0;
            player.CurrentOrderIndex = 0;
            player.Plate.Clear();
            player.Basket.IsOpen = false;
            player.Basket.AirTemperature = 20.0;
            Array.Clear(player.Basket.Slots, 0, player.Basket.Slots.Length);
        }

        return CommandResult.Ok();
    }

    /// <summary>
    /// Продвигает игровой таймер и вызывает расчёт приготовления участника 2.
    /// </summary>
    public void Tick(GameState state, double deltaSeconds)
    {
        if (state.Phase != SessionPhase.Playing || deltaSeconds <= 0)
            return;

        var remaining = state.RemainingTime - TimeSpan.FromSeconds(deltaSeconds);
        state.RemainingTime = remaining < TimeSpan.Zero ? TimeSpan.Zero : remaining;

        foreach (var player in state.Players)
        {
            _cookingSimulator.UpdatePlayerCooking(player, deltaSeconds);
        }

        if (state.RemainingTime == TimeSpan.Zero)
        {
            state.Phase = SessionPhase.Finished;
        }
    }

    /// <summary>
    /// Единая точка обработки игровых команд.
    /// </summary>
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
            GameCommandType.SubmitOrder => HandleSubmitOrder(state, player),
            _ => CommandResult.Fail("Неизвестная команда.")
        };
    }

    private CommandResult HandleToggleBasket(PlayerState player, GameCommand command)
    {
        player.Basket.IsOpen = command.BasketOpenState ?? !player.Basket.IsOpen;
        return CommandResult.Ok();
    }

    private CommandResult HandleSetTemperature(PlayerState player, GameCommand command)
    {
        if (command.TargetTemperature is null)
            return CommandResult.Fail("Не указана температура.");

        double temp = command.TargetTemperature.Value;
        if (temp < 80.0 || temp > 220.0)
            return CommandResult.Fail("Температура должна быть в диапазоне от 80 до 220 °C.");

        player.Basket.TargetTemperature = temp;
        return CommandResult.Ok();
    }

    private CommandResult HandleAddProduct(PlayerState player, GameCommand command)
    {
        if (!player.Basket.IsOpen)
            return CommandResult.Fail("Сначала откройте корзину.");

        if (command.ProductType is null)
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
            BasketSlotIndex = slot,
            Temperature = 20.0,
            Readiness = 0.0,
            Crust = 0.0,
            Burn = 0.0,
            IsFlipped = false
        };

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

        player.Basket.Slots[slot]!.IsFlipped = !player.Basket.Slots[slot]!.IsFlipped;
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

        var product = player.Basket.Slots[slot]!;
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

    private CommandResult HandleSubmitOrder(GameState state, PlayerState player)
    {
        var order = state.GetCurrentOrder(player);
        if (order is null)
            return CommandResult.Fail("У игрока нет активного заказа.");

        if (player.Plate.Count == 0)
            return CommandResult.Fail("Тарелка пуста — сначала достаньте готовые продукты.");

        // Проверяем состав блюда и количество порций
        foreach (var item in order.RequiredItems)
        {
            int countOnPlate = player.Plate.Count(p => p.Type == item.ProductType);
            if (countOnPlate < item.Quantity)
                return CommandResult.Fail($"Не хватает продукта {item.ProductType}: нужно {item.Quantity}, на тарелке {countOnPlate}.");
        }

        // Расчёт очков: базовые очки заказа + бонус за готовность/корочку - штраф за подгорание
        double avgQuality = player.Plate.Average(p => p.Readiness >= 0.8 && p.Readiness <= 1.0 ? 1.0 : 0.6);
        double avgCrust = player.Plate.Average(p => p.Crust);
        double avgBurn = player.Plate.Average(p => p.Burn);

        int earnedPoints = (int)Math.Round(order.BasePoints * avgQuality + avgCrust * 25 - (avgBurn > 0.2 ? avgBurn * 50 : 0));
        player.Score += Math.Max(10, earnedPoints);

        player.Plate.Clear();
        player.CurrentOrderIndex++;

        return CommandResult.Ok();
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
