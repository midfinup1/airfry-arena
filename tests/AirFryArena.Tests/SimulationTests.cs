using AirFryArena.Simulation;
using CoreModels = AirFryArena.Core.Models;
using CoreServices = AirFryArena.Core.Services;
using CoreType = AirFryArena.Core.Enums.ProductType;

namespace AirFryArena.Tests;

public sealed class SimulationTests
{
    private static SimulationSettings CreateSettings() => SimulationSettings.CreateDefault();

    [Fact]
    public void FemHeating_ProducesExpectedSurfaceToCoreGradient()
    {
        var settings = CreateSettings();
        var thermal = new ThermalCalculator(settings);
        var nodes = thermal.CreateInitialTemperatureProfile(ProductType.Chicken);

        for (var i = 0; i < 150; i++)
        {
            nodes = thermal.AdvanceTemperatureProfile(
                ProductType.Chicken,
                nodes,
                airTemperatureC: 180.0,
                deltaSeconds: 0.1,
                isInBasket: true,
                isFlipped: false,
                basketFillRatio: 0.0);
        }

        var bottom = nodes[0];
        var core = nodes[nodes.Count / 2];
        var top = nodes[^1];

        Assert.True(bottom > top, $"Активная нижняя грань ({bottom:F1}) должна быть горячее верхней ({top:F1}).");
        Assert.True(bottom > core, $"Нижняя грань ({bottom:F1}) должна быть горячее центра ({core:F1}).");
        Assert.True(top > core, $"Верхняя грань ({top:F1}) должна быть горячее центра ({core:F1}).");
    }

    [Fact]
    public void FemCoolingOutsideBasket_SurfacesCoolFasterThanCore()
    {
        var settings = CreateSettings();
        var thermal = new ThermalCalculator(settings);
        var nodes = thermal.CreateUniformTemperatureProfile(150.0);

        for (var i = 0; i < 40; i++)
        {
            nodes = thermal.AdvanceTemperatureProfile(
                ProductType.Chicken,
                nodes,
                airTemperatureC: settings.AmbientTemperatureC,
                deltaSeconds: 0.1,
                isInBasket: false,
                isFlipped: false,
                basketFillRatio: 0.0);
        }

        var bottom = nodes[0];
        var core = nodes[nodes.Count / 2];
        var top = nodes[^1];

        Assert.True(core > bottom, "При остывании сердцевина должна оставаться теплее нижней поверхности.");
        Assert.True(core > top, "При остывании сердцевина должна оставаться теплее верхней поверхности.");
        Assert.Equal(bottom, top, precision: 6);
    }

    [Theory]
    [InlineData(0.05)]
    [InlineData(0.5)]
    [InlineData(2.0)]
    public void FemSolver_RespectsDiscreteMaximumPrinciple_ForAnyStepSize(double deltaSeconds)
    {
        var settings = CreateSettings();
        var thermal = new ThermalCalculator(settings);
        var initial = thermal.CreateUniformTemperatureProfile(10.0);
        const double airTemp = 200.0;

        var next = thermal.AdvanceTemperatureProfile(
            ProductType.Broccoli,
            initial,
            airTemperatureC: airTemp,
            deltaSeconds: deltaSeconds,
            isInBasket: true,
            isFlipped: false,
            basketFillRatio: 0.0);

        Assert.All(next, t => Assert.InRange(t, 10.0, airTemp));
    }

    [Theory]
    [InlineData(0.05)]
    [InlineData(0.25)]
    [InlineData(0.5)]
    public void DifferentTimeSteps_ProduceConsistentSimulationResults(double stepSeconds)
    {
        var settings = CreateSettings();
        const double totalSeconds = 50.0;

        var reference = RunChickenFor(settings, totalSeconds, 0.1);
        var candidate = RunChickenFor(settings, totalSeconds, stepSeconds);

        Assert.InRange(Math.Abs(candidate.TemperatureC - reference.TemperatureC), 0.0, 1.0);
        Assert.InRange(Math.Abs(candidate.CoreTemperatureC - reference.CoreTemperatureC), 0.0, 1.0);
        Assert.InRange(Math.Abs(candidate.Doneness - reference.Doneness), 0.0, 0.02);
        Assert.InRange(Math.Abs(candidate.Crust - reference.Crust), 0.0, 0.02);
    }

    [Fact]
    public void ZeroTimeStep_DoesNotMutateChamberOrProduct()
    {
        var settings = CreateSettings();
        var sim = new AirFryerSimulation(settings, 180.0);
        var id = sim.AddProduct(ProductType.Potato);

        var chamberBefore = sim.ChamberState;
        var productBefore = sim.GetProductState(id);

        sim.Step(0.0);

        Assert.Equal(chamberBefore, sim.ChamberState);
        Assert.Equal(productBefore, sim.GetProductState(id));
    }

    [Fact]
    public void Chamber_ClampsTargetTemperature_AndCoolsWhenBasketOpen()
    {
        var settings = CreateSettings();
        var sim = new AirFryerSimulation(settings, 500.0);
        Assert.Equal(settings.MaxAirTemperatureC, sim.ChamberState.TargetAirTemperatureC);

        sim.SetTargetTemperature(-50.0);
        Assert.Equal(settings.MinAirTemperatureC, sim.ChamberState.TargetAirTemperatureC);

        sim.SetTargetTemperature(180.0);
        for (var i = 0; i < 200; i++)
            sim.Step(0.1);

        var heatedAir = sim.ChamberState.CurrentAirTemperatureC;
        Assert.True(heatedAir > 160.0);

        sim.SetBasketOpen(true);
        for (var i = 0; i < 50; i++)
            sim.Step(0.1);

        Assert.True(sim.ChamberState.CurrentAirTemperatureC < heatedAir - 30.0);
        Assert.True(sim.ChamberState.CurrentAirTemperatureC > settings.AmbientTemperatureC);
    }

    [Fact]
    public void BasketLoad_SlowsHeatingAndCooking()
    {
        var settings = CreateSettings();
        var lightSim = new AirFryerSimulation(settings, 180.0);
        var lightId = lightSim.AddProduct(ProductType.Chicken);

        var fullSim = new AirFryerSimulation(settings, 180.0);
        var fullId = fullSim.AddProduct(ProductType.Chicken);
        for (var i = 1; i < settings.BasketCapacity; i++)
            fullSim.AddProduct(ProductType.Chicken);

        for (var i = 0; i < 500; i++)
        {
            lightSim.Step(0.1);
            fullSim.Step(0.1);
        }

        var light = lightSim.GetProductState(lightId);
        var full = fullSim.GetProductState(fullId);

        Assert.True(lightSim.CurrentHeatingEfficiency > fullSim.CurrentHeatingEfficiency);
        Assert.True(light.TemperatureC > full.TemperatureC);
        Assert.True(light.Doneness > full.Doneness);
    }

    [Fact]
    public void FlippingProduct_BalancesCrustAndReducesBurn()
    {
        var settings = CreateSettings();
        var unflippedSim = new AirFryerSimulation(settings, 180.0);
        var unflippedId = unflippedSim.AddProduct(ProductType.Potato);

        var flippedSim = new AirFryerSimulation(settings, 180.0);
        var flippedId = flippedSim.AddProduct(ProductType.Potato);

        for (var step = 1; step <= 750; step++)
        {
            if (step == 350)
                flippedSim.FlipProduct(flippedId);

            unflippedSim.Step(0.1);
            flippedSim.Step(0.1);
        }

        var unflipped = unflippedSim.GetProductState(unflippedId);
        var flipped = flippedSim.GetProductState(flippedId);

        var unflippedImbalance = Math.Abs(unflipped.BottomCrust - unflipped.TopCrust);
        var flippedImbalance = Math.Abs(flipped.BottomCrust - flipped.TopCrust);

        Assert.True(flippedImbalance < unflippedImbalance);
        Assert.True(flipped.Burn < unflipped.Burn);
    }

    [Fact]
    public void RemovingAndReturningProduct_PreservesProgressWhileCoolingOutside()
    {
        var settings = CreateSettings();
        var sim = new AirFryerSimulation(settings, 180.0);
        var id = sim.AddProduct(ProductType.Broccoli);

        for (var i = 0; i < 200; i++)
            sim.Step(0.1);

        var beforeRemoval = sim.GetProductState(id);
        Assert.True(beforeRemoval.Doneness > 0.1);

        sim.RemoveProductFromBasket(id);
        for (var i = 0; i < 100; i++)
            sim.Step(0.1);

        var outside = sim.GetProductState(id);
        Assert.False(outside.IsInBasket);
        Assert.True(outside.TemperatureC < beforeRemoval.TemperatureC);
        Assert.Equal(beforeRemoval.Doneness, outside.Doneness);
        Assert.Equal(beforeRemoval.Crust, outside.Crust);
        Assert.Equal(beforeRemoval.Burn, outside.Burn);

        sim.ReturnProductToBasket(id);
        for (var i = 0; i < 150; i++)
            sim.Step(0.1);

        var afterReturn = sim.GetProductState(id);
        Assert.True(afterReturn.IsInBasket);
        Assert.True(afterReturn.Doneness > outside.Doneness);
    }

    [Fact]
    public void BroccoliAtMaxTemperature_ProgressesThroughAllStages()
    {
        var settings = CreateSettings();
        var sim = new AirFryerSimulation(settings, settings.MaxAirTemperatureC);
        for (var i = 0; i < 300; i++)
            sim.Step(0.1);

        var id = sim.AddProduct(ProductType.Broccoli);
        var seenStages = new HashSet<ProductStage> { sim.GetProductState(id).Stage };

        for (var i = 0; i < 450; i++)
        {
            sim.Step(0.1);
            seenStages.Add(sim.GetProductState(id).Stage);
        }

        Assert.Contains(ProductStage.Raw, seenStages);
        Assert.Contains(ProductStage.Cooking, seenStages);
        Assert.Contains(ProductStage.Ready, seenStages);
        Assert.Contains(ProductStage.Overcooked, seenStages);
        Assert.Contains(ProductStage.Burnt, seenStages);
    }

    [Fact]
    public void InvalidArgumentsAndCapacityLimits_ThrowExpectedExceptions()
    {
        var settings = CreateSettings();
        var sim = new AirFryerSimulation(settings, 180.0);

        Assert.Throws<ArgumentOutOfRangeException>(() => sim.Step(-0.1));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.Step(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.Step(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => sim.SetTargetTemperature(double.NaN));
        Assert.Throws<KeyNotFoundException>(() => sim.GetProductState(999));

        var firstId = sim.AddProduct(ProductType.Chicken);
        for (var i = 1; i < settings.BasketCapacity; i++)
            sim.AddProduct(ProductType.Potato);

        Assert.Throws<InvalidOperationException>(() => sim.AddProduct(ProductType.Broccoli));

        sim.RemoveProductFromBasket(firstId);
        Assert.Throws<InvalidOperationException>(() => sim.FlipProduct(firstId));
    }

    [Fact]
    public void CookingSimulator_IntegratesWithCoreModelsAndUpdatesProducts()
    {
        var settings = CreateSettings();
        var simulator = new CookingSimulator(settings);
        var session = CoreServices.GameFactory.CreateSession(
            new CoreModels.PlayerState { Id = Guid.NewGuid(), IsReady = true },
            new CoreModels.PlayerState { Id = Guid.NewGuid(), IsReady = true });

        var player = session.Players[0];
        var product = new CoreModels.Product
        {
            OwnerId = player.Id,
            Type = CoreType.Broccoli,
            BasketSlotIndex = 0
        };
        player.Basket.Slots[0] = product;
        player.Basket.IsOpen = false;
        player.Basket.TargetTemperature = 180.0;

        simulator.InitializeProduct(product);
        Assert.Equal(settings.GetProductProfile(ProductType.Broccoli).InitialTemperatureC, product.Temperature);

        simulator.UpdatePlayerCooking(player, 35.0);

        Assert.True(player.Basket.AirTemperature > 160.0);
        Assert.True(product.Temperature > 100.0);
        Assert.True(product.Readiness > 0.5);
        Assert.InRange(product.Readiness, 0.0, 1.0);
        Assert.InRange(product.Crust, 0.0, 1.0);
        Assert.InRange(product.Burn, 0.0, 1.0);
    }

    [Fact]
    public async Task BackgroundRunner_PublishesSnapshots_PreventsDoubleStart_AndStopsCleanly()
    {
        var settings = CreateSettings();
        var sim = new AirFryerSimulation(settings, 180.0);
        sim.AddProduct(ProductType.Broccoli);

        await using var runner = new BackgroundSimulationRunner(
            sim,
            settings,
            tickInterval: TimeSpan.FromMilliseconds(20),
            roundDurationSeconds: 10.0);

        var snapshotsReceived = 0;
        runner.SnapshotUpdated += _ => Interlocked.Increment(ref snapshotsReceived);

        runner.Start();
        Assert.Throws<InvalidOperationException>(() => runner.Start());

        await Task.Delay(120);
        Assert.True(Volatile.Read(ref snapshotsReceived) > 0);
        Assert.True(runner.LatestSnapshot.ElapsedSeconds > 0.0);

        await runner.StopAsync();
        Assert.False(runner.IsRunning);

        var sequenceAfterStop = runner.LatestSnapshot.SequenceNumber;
        await Task.Delay(80);
        Assert.Equal(sequenceAfterStop, runner.LatestSnapshot.SequenceNumber);
    }

    [Fact]
    public async Task BackgroundRunner_AutoStopsWhenRoundCompletes_AndBlocksRestart()
    {
        var settings = CreateSettings();
        var sim = new AirFryerSimulation(settings, 180.0);
        sim.AddProduct(ProductType.Potato);

        var completedTcs = new TaskCompletionSource<SimulationSnapshot>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        await using var runner = new BackgroundSimulationRunner(
            sim,
            settings,
            tickInterval: TimeSpan.FromMilliseconds(20),
            roundDurationSeconds: 0.15);

        runner.RoundCompleted += snapshot => completedTcs.TrySetResult(snapshot);
        runner.Start();

        var finalSnapshot = await completedTcs.Task.WaitAsync(TimeSpan.FromSeconds(3));

        Assert.True(finalSnapshot.IsFinished);
        Assert.Equal(0.0, finalSnapshot.RemainingSeconds, precision: 6);
        Assert.True(runner.IsFinished);

        // Даём циклу завершить выход и проверяем, что повторный старт запрещён
        await runner.StopAsync();
        Assert.False(runner.IsRunning);
        Assert.Throws<InvalidOperationException>(() => runner.Start());
    }

    private static ProductCookingState RunChickenFor(
        SimulationSettings settings,
        double totalSeconds,
        double dt)
    {
        var sim = new AirFryerSimulation(settings, settings.DefaultTargetAirTemperatureC);
        var id = sim.AddProduct(ProductType.Chicken);
        var steps = (int)Math.Round(totalSeconds / dt);
        for (var i = 0; i < steps; i++)
        {
            sim.Step(dt);
        }

        return sim.GetProductState(id);
    }
    [Fact]
    public void ChamberFem_ProducesExpectedSpatialGradient_WhenHeatingAndOpeningBasket()
    {
        var settings = CreateSettings();
        var sim = new AirFryerSimulation(settings, 180.0);

        for (var i = 0; i < 50; i++)
            sim.Step(0.1);

        var heating = sim.ChamberState;
        Assert.True(
            heating.HeaterZoneTemperatureC > heating.DoorZoneTemperatureC,
            $"При разогреве зона ТЭНа ({heating.HeaterZoneTemperatureC:F1}) должна быть горячее дверцы ({heating.DoorZoneTemperatureC:F1}).");
        Assert.All(heating.AirTemperatureNodesC!, t => Assert.InRange(t, settings.AmbientTemperatureC, 180.0));

        for (var i = 0; i < 200; i++)
            sim.Step(0.1);

        sim.SetBasketOpen(true);
        for (var i = 0; i < 40; i++)
            sim.Step(0.1);

        var cooling = sim.ChamberState;
        Assert.True(
            cooling.HeaterZoneTemperatureC > cooling.DoorZoneTemperatureC,
            $"При открытой корзине дверца ({cooling.DoorZoneTemperatureC:F1}) должна остывать быстрее зоны ТЭНа ({cooling.HeaterZoneTemperatureC:F1}).");
        Assert.All(cooling.AirTemperatureNodesC!, t => Assert.InRange(t, settings.AmbientTemperatureC, 180.0));
    }
}