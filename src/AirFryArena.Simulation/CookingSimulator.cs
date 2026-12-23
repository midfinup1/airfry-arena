using System.Runtime.CompilerServices;
using AirFryArena.Core.Models;
using AirFryArena.Core.Services;
using CoreType = AirFryArena.Core.Enums.ProductType;

namespace AirFryArena.Simulation;

// Состояние хранится в Core, а профили узлов 1D-МКЭ для корзины и продуктов привязаны через ConditionalWeakTable.
public sealed class CookingSimulator(SimulationSettings settings) : ICookingSimulator
{
    private readonly ChamberCalculator _chamber = new(settings);
    private readonly ThermalCalculator _thermal = new(settings);
    private readonly ProductCookingCalculator _cooking = new(settings);
    private readonly ConditionalWeakTable<Basket, IReadOnlyList<double>> _chamberTemperatureProfiles = new();
    private readonly ConditionalWeakTable<Product, IReadOnlyList<double>> _temperatureProfiles = new();

    public void InitializeProduct(Product product)
    {
        var simType = ToSimulationType(product.Type);
        var profileNodes = _thermal.CreateInitialTemperatureProfile(simType);
        _temperatureProfiles.AddOrUpdate(product, profileNodes);
        product.Temperature = _thermal.CalculateAverageTemperature(profileNodes);
    }

    public void UpdatePlayerCooking(PlayerState player, double deltaSeconds)
    {
        if (!double.IsFinite(deltaSeconds) || deltaSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaSeconds));
        if (!double.IsFinite(settings.DefaultTimeStepSeconds) || settings.DefaultTimeStepSeconds <= 0)
            throw new InvalidOperationException("Шаг симуляции должен быть положительным.");

        var basket = player.Basket;
        var chamberNodes = _chamberTemperatureProfiles.TryGetValue(basket, out var existingChamberNodes)
            && existingChamberNodes.Count == _chamber.NodeCount
            ? existingChamberNodes
            : _chamber.CreateUniformTemperatureProfile(basket.AirTemperature);

        var chamber = new AirFryerChamberState(
            basket.AirTemperature,
            basket.TargetTemperature,
            basket.IsOpen,
            chamberNodes);

        var fill = _thermal.CalculateBasketFillRatio(basket.Slots.Count(product => product != null));
        while (deltaSeconds > 0)
        {
            var step = Math.Min(deltaSeconds, settings.DefaultTimeStepSeconds);
            var next = _chamber.Advance(chamber, step);
            var air = (chamber.CurrentAirTemperatureC + next.CurrentAirTemperatureC) / 2;
            foreach (var product in basket.Slots)
                if (product != null)
                    Advance(product, air, step, fill);
            foreach (var product in player.Plate)
                Advance(product, air, step, fill);
            chamber = next;
            deltaSeconds -= step;
        }

        if (chamber.AirTemperatureNodesC is not null)
            _chamberTemperatureProfiles.AddOrUpdate(basket, chamber.AirTemperatureNodesC);

        basket.AirTemperature = chamber.CurrentAirTemperatureC;
    }

    private void Advance(Product product, double air, double step, double fill)
    {
        var nodes = _temperatureProfiles.TryGetValue(product, out var existingNodes)
            ? existingNodes
            : _thermal.CreateUniformTemperatureProfile(product.Temperature);

        var state = new ProductCookingState(
            ToSimulationType(product.Type),
            product.Temperature,
            product.Readiness,
            product.Crust,
            product.Burn,
            product.BasketSlotIndex != null,
            _cooking.DetermineStage(product.Readiness, product.Burn),
            product.IsFlipped,
            product.BottomCrust,
            product.TopCrust,
            nodes);

        var next = _cooking.Advance(state, air, step, fill);
        if (next.TemperatureNodesC is not null)
            _temperatureProfiles.AddOrUpdate(product, next.TemperatureNodesC);

        product.Temperature = next.TemperatureC;
        product.Readiness = next.Doneness;
        product.Crust = next.Crust;
        product.Burn = next.Burn;
        product.BottomCrust = next.BottomCrust;
        product.TopCrust = next.TopCrust;
    }

    private static ProductType ToSimulationType(CoreType type) => type switch
    {
        CoreType.Chicken => ProductType.Chicken,
        CoreType.Potato => ProductType.Potato,
        CoreType.Broccoli => ProductType.Broccoli,
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };
}