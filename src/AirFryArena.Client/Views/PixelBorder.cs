using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AirFryArena.Client.Views;

// Ступенчатый контур строится в единицах интерфейса и масштабируется вместе с окном.
public sealed class PixelBorder : Decorator
{
    public static readonly StyledProperty<IBrush?> BackgroundProperty =
        Border.BackgroundProperty.AddOwner<PixelBorder>();
    public static readonly StyledProperty<IBrush?> BorderBrushProperty =
        Border.BorderBrushProperty.AddOwner<PixelBorder>();

    static PixelBorder() => AffectsRender<PixelBorder>(BackgroundProperty, BorderBrushProperty);

    public IBrush? Background
    {
        get => GetValue(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public IBrush? BorderBrush
    {
        get => GetValue(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    private static readonly IBrush Highlight = new SolidColorBrush(Color.Parse("#90FFFFFF"));
    private static readonly IBrush Shadow = new SolidColorBrush(Color.Parse("#422B1305"));

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width;
        double height = Bounds.Height;
        if (width < 12 || height < 12) return;
        double step = height >= 50 ? 3 : 2;
        void Layer(IBrush? brush, double inset)
        {
            double w = width - 2 * inset;
            double h = height - 2 * inset;
            context.DrawRectangle(brush, null, new Rect(inset, inset + step * 2, w, h - step * 4));
            foreach (double y in new[] { inset, height - inset - 2 * step })
            {
                double offset = y == inset ? step : 0;
                context.DrawRectangle(brush, null, new Rect(inset + step, y + offset, w - 2 * step, step));
                context.DrawRectangle(brush, null, new Rect(inset + 2 * step, y + step - offset, w - 4 * step, step));
            }
        }
        Layer(BorderBrush, 0);
        Layer(Background, step);
        context.DrawRectangle(Highlight, null, new Rect(3 * step, step, width - 6 * step, step));
        context.DrawRectangle(Shadow, null, new Rect(3 * step, height - 3 * step, width - 6 * step, 2 * step));
    }
}
