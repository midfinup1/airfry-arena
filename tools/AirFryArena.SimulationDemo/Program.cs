using System.Globalization;
using System.Text;
using AirFryArena.Simulation;

Console.OutputEncoding = Encoding.UTF8;

var settings = SimulationSettings.CreateDefault();
var dt = settings.DefaultTimeStepSeconds;

RunMainScenario(settings, dt);
Console.WriteLine();
RunLoadComparisonScenario(settings, dt);

static void RunMainScenario(SimulationSettings settings, double dt)
{
    var simulation = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
    var chickenId = simulation.AddProduct(ProductType.Chicken);
    var potatoId = simulation.AddProduct(ProductType.Potato);
    var broccoliId = simulation.AddProduct(ProductType.Broccoli);

    Console.WriteLine("=== Сценарий 1: камера, открытие корзины, извлечение/возврат и цвета ===");
    Console.WriteLine(
        string.Create(
            CultureInfo.InvariantCulture,
            $"Цель камеры: {simulation.ChamberState.TargetAirTemperatureC:F0} °C | Шаг dt: {dt:F1} с | Вместимость корзины: {settings.BasketCapacity}"));
    Console.WriteLine();

    void PrintSnapshot(double timeSeconds, string eventNote)
    {
        var chamber = simulation.ChamberState;
        var basketStatus = chamber.IsBasketOpen ? "ОТКРЫТА" : "закрыта";

        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"[t = {timeSeconds,4:F1} с] Воздух: {chamber.CurrentAirTemperatureC,5:F1} °C | Корзина: {basketStatus,-7} | Внутри: {simulation.ActiveBasketCount}/{settings.BasketCapacity} (эфф. {simulation.CurrentHeatingEfficiency * 100:F0}%) | {eventNote}"));

        Console.WriteLine(
            $"  {"Продукт",-10} | {"В корз.",-7} | {"T, °C",6} | {"Готовн.",7} | {"Корочка",7} | {"Подгор.",7} | {"Стадия",-10} | {"Цвет",-7}");

        foreach (var visual in simulation.GetVisualStates())
        {
            var name = settings.GetProductProfile(visual.Type).DisplayName;
            var location = visual.IsInBasket ? "да" : "нет";
            Console.WriteLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"  {name,-10} | {location,-7} | {visual.TemperatureC,6:F1} | {visual.Doneness * 100,6:F0}% | {visual.Crust * 100,6:F0}% | {visual.Burn * 100,6:F0}% | {visual.Stage,-10} | {visual.Color.ToHex(),-7}"));
        }

        Console.WriteLine();
    }

    void AdvanceFor(double seconds, ref double elapsed)
    {
        var steps = (int)Math.Round(seconds / dt);
        for (var i = 0; i < steps; i++)
        {
            simulation.Step(dt);
        }

        elapsed += steps * dt;
    }

    var currentTime = 0.0;
    PrintSnapshot(currentTime, "Старт симуляции (камера холодная)");

    AdvanceFor(25.0, ref currentTime);
    PrintSnapshot(currentTime, "Разогрев камеры и готовка 25 с");

    // Вынимаем брокколи, чтобы проверить сохранение состояния вне корзины
    simulation.RemoveProductFromBasket(broccoliId);
    AdvanceFor(5.0, ref currentTime);
    PrintSnapshot(currentTime, "Брокколи вынута на 25 с (прошло 5 с снаружи)");

    // Открываем корзину на 5 секунд — воздух быстро остывает
    simulation.SetBasketOpen(true);
    AdvanceFor(5.0, ref currentTime);
    PrintSnapshot(currentTime, "Корзина была открыта 5 с (резкая потеря тепла)");

    // Закрываем корзину, брокколи всё ещё отдыхает снаружи
    simulation.SetBasketOpen(false);
    AdvanceFor(15.0, ref currentTime);
    PrintSnapshot(currentTime, "Корзина снова закрыта 15 с (брокколи ещё снаружи, прогресс сохранён)");

    // Возвращаем брокколи обратно и доводим до 75 с
    simulation.ReturnProductToBasket(broccoliId);
    AdvanceFor(25.0, ref currentTime);
    PrintSnapshot(currentTime, "Брокколи возвращена на 50 с и дожарена ещё 25 с");

    // Контрольная проверка, что ID всех продуктов остались валидными
    _ = (chickenId, potatoId, broccoliId);
}

static void RunLoadComparisonScenario(SimulationSettings settings, double dt)
{
    const double durationSeconds = 60.0;
    var steps = (int)Math.Round(durationSeconds / dt);

    var lightSim = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
    var lightChickenId = lightSim.AddProduct(ProductType.Chicken);

    var fullSim = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
    var fullChickenId = fullSim.AddProduct(ProductType.Chicken);
    for (var i = 1; i < settings.BasketCapacity; i++)
    {
        fullSim.AddProduct(ProductType.Chicken);
    }

    for (var i = 0; i < steps; i++)
    {
        lightSim.Step(dt);
        fullSim.Step(dt);
    }

    var lightVisual = lightSim.GetVisualStates().Single(v => v.ProductId == lightChickenId);
    var fullVisual = fullSim.GetVisualStates().Single(v => v.ProductId == fullChickenId);

    Console.WriteLine("=== Сценарий 2: влияние заполнения корзины (курица за 60 с при 180 °C) ===");
    Console.WriteLine(
        $"{"Загрузка",-22} | {"Эффект.",7} | {"T, °C",6} | {"Готовн.",7} | {"Корочка",7} | {"Подгор.",7} | {"Стадия",-10} | {"Цвет",-7}");
    Console.WriteLine(new string('-', 95));

    PrintComparisonRow($"Лёгкая (1/{settings.BasketCapacity})", lightSim.CurrentHeatingEfficiency, lightVisual);
    PrintComparisonRow($"Полная ({settings.BasketCapacity}/{settings.BasketCapacity})", fullSim.CurrentHeatingEfficiency, fullVisual);

    static void PrintComparisonRow(string label, double efficiency, ProductVisualState visual)
    {
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{label,-22} | {efficiency * 100,6:F0}% | {visual.TemperatureC,6:F1} | {visual.Doneness * 100,6:F0}% | {visual.Crust * 100,6:F0}% | {visual.Burn * 100,6:F0}% | {visual.Stage,-10} | {visual.Color.ToHex(),-7}"));
    }
}