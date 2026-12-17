namespace AirFryArena.Simulation;

public sealed class AirFryerSimulation
{
    private readonly SimulationSettings _settings;
    private readonly ChamberCalculator _chamberCalculator;
    private readonly ThermalCalculator _thermalCalculator;
    private readonly ProductCookingCalculator _cookingCalculator;
    private readonly ProductVisualMapper _visualMapper;
    private readonly Dictionary<int, ProductCookingState> _products = new();
    private int _nextProductId = 1;

    public AirFryerSimulation(
        SimulationSettings settings,
        double? initialTargetAirTemperatureC = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        _settings = settings;
        _chamberCalculator = new ChamberCalculator(settings);
        _thermalCalculator = new ThermalCalculator(settings);
        _cookingCalculator = new ProductCookingCalculator(settings);
        _visualMapper = new ProductVisualMapper();
        ChamberState = AirFryerChamberState.CreateInitial(settings, initialTargetAirTemperatureC);
    }

    public AirFryerChamberState ChamberState { get; private set; }

    public int ActiveBasketCount => _products.Values.Count(p => p.IsInBasket);

    public double CurrentBasketFillRatio =>
        _thermalCalculator.CalculateBasketFillRatio(ActiveBasketCount);

    public double CurrentHeatingEfficiency =>
        _thermalCalculator.CalculateHeatingEfficiency(CurrentBasketFillRatio);

    public int AddProduct(ProductType type, bool putInBasket = true)
    {
        if (putInBasket && ActiveBasketCount >= _settings.BasketCapacity)
        {
            throw new InvalidOperationException(
                $"Корзина заполнена (максимум {_settings.BasketCapacity} продуктов).");
        }

        var id = _nextProductId++;
        _products[id] = ProductCookingState.CreateInitial(type, _settings, putInBasket);
        return id;
    }

    public void SetTargetTemperature(double targetAirTemperatureC)
    {
        ChamberState = _chamberCalculator.SetTargetTemperature(ChamberState, targetAirTemperatureC);
    }

    public void SetBasketOpen(bool isBasketOpen)
    {
        ChamberState = _chamberCalculator.SetBasketOpen(ChamberState, isBasketOpen);
    }

    public void RemoveProductFromBasket(int productId)
    {
        var current = GetProductState(productId);
        _products[productId] = _cookingCalculator.RemoveFromBasket(current);
    }

    public void ReturnProductToBasket(int productId)
    {
        var current = GetProductState(productId);
        if (!current.IsInBasket && ActiveBasketCount >= _settings.BasketCapacity)
        {
            throw new InvalidOperationException(
                $"Корзина заполнена (максимум {_settings.BasketCapacity} продуктов).");
        }

        _products[productId] = _cookingCalculator.ReturnToBasket(current);
    }
public void FlipProduct(int productId)
    {
        var current = GetProductState(productId);
        if (!current.IsInBasket)
        {
            throw new InvalidOperationException("Переворачивать можно только продукт в корзине.");
        }

        _products[productId] = _cookingCalculator.Flip(current);
    }

    public bool RemoveProduct(int productId) => _products.Remove(productId);
    public ProductCookingState GetProductState(int productId)
    {
        if (!_products.TryGetValue(productId, out var state))
        {
            throw new KeyNotFoundException($"Продукт с идентификатором {productId} не найден.");
        }

        return state;
    }

    public void Step(double deltaSeconds)
    {
        var previousAirTemperatureC = ChamberState.CurrentAirTemperatureC;
        ChamberState = _chamberCalculator.Advance(ChamberState, deltaSeconds);

        var averageAirTemperatureC = 0.5 * (previousAirTemperatureC + ChamberState.CurrentAirTemperatureC);
        var basketFillRatio = CurrentBasketFillRatio;

        foreach (var id in _products.Keys.ToList())
        {
            _products[id] = _cookingCalculator.Advance(
                _products[id],
                averageAirTemperatureC,
                deltaSeconds,
                basketFillRatio);
        }
    }

    public IReadOnlyList<ProductVisualState> GetVisualStates()
    {
        return _products
            .OrderBy(pair => pair.Key)
            .Select(pair => _visualMapper.Map(pair.Key, pair.Value))
            .ToList();
    }
}