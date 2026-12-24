using System.Globalization;
using System.Text;
using AirFryArena.Simulation;

Console.OutputEncoding = Encoding.UTF8;

var settings = SimulationSettings.CreateDefault();
var dt = settings.DefaultTimeStepSeconds;

RunMainScenario(settings, dt);
Console.WriteLine();
RunLoadComparisonScenario(settings, dt);
Console.WriteLine();
RunFlipComparisonScenario(settings, dt);
Console.WriteLine();
RunMaxTemperatureBroccoliScenario(settings, dt);
Console.WriteLine();
RunTimeStepComparisonScenario(settings);
Console.WriteLine();
RunRoundBalanceTimingsScenario(settings, dt);

static void RunMainScenario(SimulationSettings settings, double dt)
{
    var simulation = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
    var chickenId = simulation.AddProduct(ProductType.Chicken);
    var potatoId = simulation.AddProduct(ProductType.Potato);
    var broccoliId = simulation.AddProduct(ProductType.Broccoli);

    Console.WriteLine("=== Сценарий 1: 1D-МКЭ (3-е КУ), камера, открытие корзины, извлечение/возврат и цвета ===");
    Console.WriteLine(
        string.Create(
            CultureInfo.InvariantCulture,
            $"Цель камеры: {simulation.ChamberState.TargetAirTemperatureC:F0} °C | Шаг dt: {dt:F1} с | Сетка МКЭ: {settings.FemElementCount} эл. ({settings.FemElementCount + 1} узл.)"));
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
            $"  {"Продукт",-10} | {"Корз.",-5} | {"Tср",5} | {"Низ/Центр/Верх",17} | {"Готовн.",7} | {"Короч.",6} | {"Подг.",5} | {"Стадия",-10} | {"Цвет",-7}");

        foreach (var visual in simulation.GetVisualStates())
        {
            var state = simulation.GetProductState(visual.ProductId);
            var name = settings.GetProductProfile(visual.Type).DisplayName;
            var location = visual.IsInBasket ? "да" : "нет";
            var profileText = string.Create(
                CultureInfo.InvariantCulture,
                $"{state.BottomSurfaceTemperatureC:F0}/{state.CoreTemperatureC:F0}/{state.TopSurfaceTemperatureC:F0}");

            Console.WriteLine(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"  {name,-10} | {location,-5} | {visual.TemperatureC,5:F1} | {profileText,17} | {visual.Doneness * 100,6:F0}% | {visual.Crust * 100,5:F0}% | {visual.Burn * 100,4:F0}% | {visual.Stage,-10} | {visual.Color.ToHex(),-7}"));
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

    simulation.RemoveProductFromBasket(broccoliId);
    AdvanceFor(5.0, ref currentTime);
    PrintSnapshot(currentTime, "Брокколи вынута на 25 с (прошло 5 с снаружи)");

    simulation.SetBasketOpen(true);
    AdvanceFor(5.0, ref currentTime);
    PrintSnapshot(currentTime, "Корзина была открыта 5 с (потеря тепла)");

    simulation.SetBasketOpen(false);
    AdvanceFor(15.0, ref currentTime);
    PrintSnapshot(currentTime, "Корзина закрыта 15 с (брокколи снаружи, прогресс сохранён)");

    simulation.ReturnProductToBasket(broccoliId);
    AdvanceFor(25.0, ref currentTime);
    PrintSnapshot(currentTime, "Брокколи возвращена на 50 с и дожарена ещё 25 с");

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

static void RunFlipComparisonScenario(SimulationSettings settings, double dt)
{
    const double durationSeconds = 75.0;
    const double flipAtSeconds = 35.0;
    var totalSteps = (int)Math.Round(durationSeconds / dt);
    var flipStep = (int)Math.Round(flipAtSeconds / dt);

    var unflippedSim = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
    var unflippedId = unflippedSim.AddProduct(ProductType.Potato);

    var flippedSim = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
    var flippedId = flippedSim.AddProduct(ProductType.Potato);

    for (var step = 1; step <= totalSteps; step++)
    {
        if (step == flipStep)
        {
            flippedSim.FlipProduct(flippedId);
        }

        unflippedSim.Step(dt);
        flippedSim.Step(dt);
    }

    var unflipped = unflippedSim.GetVisualStates().Single(v => v.ProductId == unflippedId);
    var flipped = flippedSim.GetVisualStates().Single(v => v.ProductId == flippedId);

    Console.WriteLine("=== Сценарий 3: влияние переворота (картофель за 75 с при 180 °C) ===");
    Console.WriteLine(
        $"{"Режим",-22} | {"Готовн.",7} | {"Корочка",7} | {"Низ/Верх",11} | {"Подгор.",7} | {"Стадия",-10} | {"Цвет",-7}");
    Console.WriteLine(new string('-', 88));

    PrintFlipRow("Без переворота", unflipped);
    PrintFlipRow("С переворотом на 35 с", flipped);

    static void PrintFlipRow(string label, ProductVisualState v)
    {
        var sides = string.Create(
            CultureInfo.InvariantCulture,
            $"{v.BottomCrust * 100:F0}%/{v.TopCrust * 100:F0}%");
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{label,-22} | {v.Doneness * 100,6:F0}% | {v.Crust * 100,6:F0}% | {sides,11} | {v.Burn * 100,6:F0}% | {v.Stage,-10} | {v.Color.ToHex(),-7}"));
    }
}

static void RunMaxTemperatureBroccoliScenario(SimulationSettings settings, double dt)
{
    var sim = new AirFryerSimulation(settings, settings.MaxAirTemperatureC);
    var preheatSteps = (int)Math.Round(30.0 / dt);
    for (var i = 0; i < preheatSteps; i++)
    {
        sim.Step(dt);
    }

    var broccoliId = sim.AddProduct(ProductType.Broccoli);
    var reachedStages = new List<string>();
    ProductStage? lastStage = null;

    var totalSteps = (int)Math.Round(45.0 / dt);
    for (var step = 1; step <= totalSteps; step++)
    {
        sim.Step(dt);
        var state = sim.GetProductState(broccoliId);
        if (state.Stage != lastStage)
        {
            lastStage = state.Stage;
            reachedStages.Add(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{state.Stage} ({step * dt:F1} с, Tср={state.TemperatureC:F1}°C, центр={state.CoreTemperatureC:F1}°C, готовн.={state.Doneness * 100:F0}%, подгор.={state.Burn * 100:F0}%)"));
        }
    }

    Console.WriteLine($"=== Сценарий 4: брокколи в разогретой камере ({settings.MaxAirTemperatureC:F0} °C) ===");
    foreach (var entry in reachedStages)
    {
        Console.WriteLine($"- {entry}");
    }
}

static void RunTimeStepComparisonScenario(SimulationSettings settings)
{
    const double durationSeconds = 50.0;
    double[] stepSizes = [0.05, 0.1, 0.25, 0.5];

    Console.WriteLine("=== Сценарий 5: устойчивость 1D-МКЭ при разных шагах времени dt (курица, 50 с при 180 °C) ===");
    Console.WriteLine($"{"Шаг dt",8} | {"Воздух",7} | {"Tср, °C",7} | {"Tцентр",7} | {"Готовн.",7} | {"Корочка",7} | {"Подгор.",7}");
    Console.WriteLine(new string('-', 68));

    foreach (var step in stepSizes)
    {
        var sim = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
        var id = sim.AddProduct(ProductType.Chicken);
        var count = (int)Math.Round(durationSeconds / step);
        for (var i = 0; i < count; i++)
        {
            sim.Step(step);
        }

        var state = sim.GetProductState(id);
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{step,6:F2} с | {sim.ChamberState.CurrentAirTemperatureC,6:F1}° | {state.TemperatureC,7:F2} | {state.CoreTemperatureC,7:F2} | {state.Doneness * 100,6:F1}% | {state.Crust * 100,6:F1}% | {state.Burn * 100,6:F1}%"));
    }
}

static void RunRoundBalanceTimingsScenario(SimulationSettings settings, double dt)
{
    Console.WriteLine($"=== Сценарий 6: тайминги приготовления под раунд {settings.RoundDurationSeconds:F0} с (180 °C, 1/6 корзины) ===");
    Console.WriteLine($"{"Продукт",-12} | {"Режим",-17} | {"Ready (85%)",12} | {"Overcooked",11} | {"Burnt",10}");
    Console.WriteLine(new string('-', 74));

    foreach (var type in Enum.GetValues<ProductType>())
    {
        PrintTimings(settings, type, dt, preheated: false);
        PrintTimings(settings, type, dt, preheated: true);
    }

    static void PrintTimings(SimulationSettings settings, ProductType type, double dt, bool preheated)
    {
        var sim = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
        if (preheated)
        {
            var preheatSteps = (int)Math.Round(30.0 / dt);
            for (var i = 0; i < preheatSteps; i++)
            {
                sim.Step(dt);
            }
        }

        var id = sim.AddProduct(type);
        double? readyAt = null;
        double? overcookedAt = null;
        double? burntAt = null;
        var flipped = false;

        var maxSteps = (int)Math.Round(settings.RoundDurationSeconds / dt);
        for (var step = 1; step <= maxSteps; step++)
        {
            sim.Step(dt);
            var elapsed = step * dt;
            var state = sim.GetProductState(id);

            // Имитируем переворот в середине готовки
            if (!flipped && state.Doneness >= 0.45)
            {
                sim.FlipProduct(id);
                flipped = true;
            }

            if (readyAt is null && state.Stage == ProductStage.Ready)
            {
                readyAt = elapsed;
            }

            if (overcookedAt is null && state.Stage == ProductStage.Overcooked)
            {
                overcookedAt = elapsed;
            }

            if (burntAt is null && state.Stage == ProductStage.Burnt)
            {
                burntAt = elapsed;
                break;
            }
        }

        var name = settings.GetProductProfile(type).DisplayName;
        var mode = preheated ? "Разогрет (180 °C)" : "Холодный старт";
        Console.WriteLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"{name,-12} | {mode,-17} | {FormatTime(readyAt),12} | {FormatTime(overcookedAt),11} | {FormatTime(burntAt),10}"));
    }

    static string FormatTime(double? seconds) =>
        seconds.HasValue ? string.Create(CultureInfo.InvariantCulture, $"{seconds.Value:F1} с") : "—";
}