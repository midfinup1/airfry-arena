namespace AirFryArena.Simulation;

public sealed class ProductVisualMapper
{
    private sealed record ColorPalette(
        RgbColor Raw,
        RgbColor Cooked,
        RgbColor Crust,
        RgbColor Burnt);

    private static readonly IReadOnlyDictionary<ProductType, ColorPalette> Palettes =
        new Dictionary<ProductType, ColorPalette>
        {
            [ProductType.Chicken] = new ColorPalette(
                Raw: new RgbColor(235, 190, 180),
                Cooked: new RgbColor(242, 224, 195),
                Crust: new RgbColor(196, 128, 58),
                Burnt: new RgbColor(45, 34, 28)),

            [ProductType.Potato] = new ColorPalette(
                Raw: new RgbColor(240, 228, 175),
                Cooked: new RgbColor(235, 205, 110),
                Crust: new RgbColor(204, 132, 42),
                Burnt: new RgbColor(48, 35, 26)),

            [ProductType.Broccoli] = new ColorPalette(
                Raw: new RgbColor(92, 176, 76),
                Cooked: new RgbColor(64, 138, 56),
                Crust: new RgbColor(112, 118, 52),
                Burnt: new RgbColor(38, 36, 30))
        };

    public RgbColor CalculateColor(ProductCookingState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (!Palettes.TryGetValue(state.Type, out var palette))
        {
            throw new KeyNotFoundException($"Не найдена цветовая палитра для продукта: {state.Type}");
        }

        var baseColor = RgbColor.Lerp(palette.Raw, palette.Cooked, state.Doneness);
        var withCrust = RgbColor.Lerp(baseColor, palette.Crust, state.Crust);
        return RgbColor.Lerp(withCrust, palette.Burnt, state.Burn);
    }

    public ProductVisualState Map(int productId, ProductCookingState state)
    {
        ArgumentNullException.ThrowIfNull(state);

        return new ProductVisualState(
            ProductId: productId,
            Type: state.Type,
            Stage: state.Stage,
            TemperatureC: state.TemperatureC,
            Doneness: state.Doneness,
            Crust: state.Crust,
            Burn: state.Burn,
            IsInBasket: state.IsInBasket,
            Color: CalculateColor(state),
            IsFlipped: state.IsFlipped,
            BottomCrust: state.BottomCrust,
            TopCrust: state.TopCrust);
    }
}