using System.Globalization;
using System.Text;
using AirFryArena.Simulation;

Console.OutputEncoding = Encoding.UTF8;

var settings = SimulationSettings.CreateDefault();
var calculator = new ThermalCalculator(settings);

var productTypes = new[]
{
    ProductType.Chicken,
    ProductType.Potato,
    ProductType.Broccoli
};

var airTemperatureC = settings.DefaultTargetAirTemperatureC;
var dt = settings.DefaultTimeStepSeconds;
const double heatingDurationSeconds = 90.0;
const double reportIntervalSeconds = 10.0;
const double coolingDurationSeconds = 20.0;

Console.WriteLine("=== Демонстрация нагрева продуктов (AirFryArena.Simulation) ===");
Console.WriteLine(
    string.Create(
        CultureInfo.InvariantCulture,
        $"Температура воздуха: {airTemperatureC:F0} °C | Шаг времени dt: {dt:F1} с | Длительность: {heatingDurationSeconds:F0} с"));
Console.WriteLine();

Console.WriteLine("Параметры продуктов:");
Console.WriteLine($"{"Продукт",-12} | {"Старт, °C",9} | {"k нагрева",9} | {"Цель, °C",8} | {"Подгорание, °C",14}");
Console.WriteLine(new string('-', 64));

foreach (var type in productTypes)
{
    var p = settings.GetProductProfile(type);
    Console.WriteLine(
        string.Create(
            CultureInfo.InvariantCulture,
            $"{p.DisplayName,-12} | {p.InitialTemperatureC,9:F1} | {p.HeatingCoefficient,9:F3} | {p.TargetCookingTemperatureC,8:F1} | {p.BurnStartTemperatureC,14:F1}"));
}

Console.WriteLine();
Console.WriteLine("Динамика нагрева (температура продукта, °C):");
Console.WriteLine($"{"Время, с",8} | {"Курица",10} | {"Картофель",10} | {"Брокколи",10}");
Console.WriteLine(new string('-', 47));

var states = productTypes.ToDictionary(
    type => type,
    type => ProductThermalState.CreateInitial(type, settings));

var targetReachedAt = productTypes.ToDictionary(type => type, _ => (double?)null);
var burnReachedAt = productTypes.ToDictionary(type => type, _ => (double?)null);

void PrintRow(double timeSeconds)
{
    Console.WriteLine(
        string.Create(
            CultureInfo.InvariantCulture,
            $"{timeSeconds,8:F1} | {states[ProductType.Chicken].TemperatureC,10:F1} | {states[ProductType.Potato].TemperatureC,10:F1} | {states[ProductType.Broccoli].TemperatureC,10:F1}"));
}

PrintRow(0.0);

var totalSteps = (int)Math.Round(heatingDurationSeconds / dt);
var reportEverySteps = (int)Math.Round(reportIntervalSeconds / dt);

for (var step = 1; step <= totalSteps; step++)
{
    var currentTime = step * dt;

    foreach (var type in productTypes)
    {
        var updated = calculator.Advance(states[type], airTemperatureC, dt);
        states[type] = updated;

        var profile = settings.GetProductProfile(type);

        if (targetReachedAt[type] is null && updated.TemperatureC >= profile.TargetCookingTemperatureC)
        {
            targetReachedAt[type] = currentTime;
        }

        if (burnReachedAt[type] is null && updated.TemperatureC >= profile.BurnStartTemperatureC)
        {
            burnReachedAt[type] = currentTime;
        }
    }

    if (step % reportEverySteps == 0)
    {
        PrintRow(currentTime);
    }
}

Console.WriteLine();
Console.WriteLine("Ключевые отметки времени при 180 °C:");
foreach (var type in productTypes)
{
    var profile = settings.GetProductProfile(type);
    var targetText = targetReachedAt[type] is double t1
        ? string.Create(CultureInfo.InvariantCulture, $"{t1:F1} с")
        : "не достигнута";
    var burnText = burnReachedAt[type] is double t2
        ? string.Create(CultureInfo.InvariantCulture, $"{t2:F1} с")
        : "не достигнута";

    Console.WriteLine($"- {profile.DisplayName,-10}: целевая температура ({profile.TargetCookingTemperatureC:F0} °C) — {targetText}; начало подгорания ({profile.BurnStartTemperatureC:F0} °C) — {burnText}");
}

Console.WriteLine();
Console.WriteLine(
    string.Create(
        CultureInfo.InvariantCulture,
        $"Остывание на воздухе ({settings.AmbientTemperatureC:F0} °C) в течение {coolingDurationSeconds:F0} с:"));

var coolingSteps = (int)Math.Round(coolingDurationSeconds / dt);
for (var step = 1; step <= coolingSteps; step++)
{
    foreach (var type in productTypes)
    {
        states[type] = calculator.Advance(states[type], settings.AmbientTemperatureC, dt);
    }
}

foreach (var type in productTypes)
{
    var profile = settings.GetProductProfile(type);
    Console.WriteLine(
        string.Create(
            CultureInfo.InvariantCulture,
            $"- {profile.DisplayName,-10}: {states[type].TemperatureC:F1} °C"));
}