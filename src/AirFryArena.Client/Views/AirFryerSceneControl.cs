using Avalonia;
using Avalonia.Input;
using AirFryArena.Client.Game;
using AirFryArena.Network.Protocol;
using System.Numerics;
using AirFryArena.Client.ViewModels;
using Avalonia.Controls;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using AirFryArena.Rendering;
using OpenTK.Graphics.ES20;

namespace AirFryArena.Client.Views;

public sealed class AirFryerSceneControl : OpenGlControlBase
{
    private sealed class Bindings(GlInterface gl) : OpenTK.IBindingsContext
    {
        public IntPtr GetProcAddress(string name) => gl.GetProcAddress(name);
    }

    public static readonly StyledProperty<bool> ReadyProperty =
        AvaloniaProperty.Register<AirFryerSceneControl, bool>(nameof(Ready));

    public bool Ready
    {
        get => GetValue(ReadyProperty);
        private set => SetValue(ReadyProperty, value);
    }

    public static readonly StyledProperty<BoardDetails?> BoardProperty =
        AvaloniaProperty.Register<AirFryerSceneControl, BoardDetails?>(nameof(Board));

    public BoardDetails? Board
    {
        get => GetValue(BoardProperty);
        set => SetValue(BoardProperty, value);
    }

    private readonly Portion?[] _slots = new Portion?[6];

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != BoardProperty) return;
        if (Board?.BasketOpen != true) _hover = null;
        Array.Clear(_slots);
        if (Board is { } board)
        {
            foreach (var food in board.Basket)
            {
                if (food.Slot is not int index || index < 0 || index >= _slots.Length) continue;
                var kind = food.Kind switch
                {
                    IngredientKind.Chicken => FoodKind.Chicken,
                    IngredientKind.Potato => FoodKind.Potato,
                    _ => FoodKind.Broccoli
                };
                var rgb = IngredientViewModel.ColorFor(food.Kind, food.Doneness, food.Burn);
                _slots[index] = new Portion(food.Id, kind, new Vector3(rgb.R, rgb.G, rgb.B) / 255,
                    (float)food.Crust, food.Flipped);
            }
        }
        RequestNextFrameRendering();
    }

    public bool Preview { get; set; }

    private SceneRenderer? _scene;
    private int? _hover;

    public override void Render(Avalonia.Media.DrawingContext context)
    {
        // Содержимое GL рисуется композитором. Прозрачная область нужна для hit testing Avalonia.
        context.DrawRectangle(Avalonia.Media.Brushes.Transparent, null, new Rect(Bounds.Size));
        base.Render(context);
    }

    private int? Pick(Point point) => Board?.BasketOpen == true && Ready
        ? _scene?.Pick((float)(point.X / Bounds.Width), (float)(point.Y / Bounds.Height))
        : null;

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        int? slot = Pick(e.GetPosition(this));
        if (_hover == slot) return;
        _hover = slot;
        RequestNextFrameRendering();
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _hover = null;
        RequestNextFrameRendering();
    }

    protected override async void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pointer = e.GetCurrentPoint(this);
        if (!pointer.Properties.IsLeftButtonPressed || DataContext is not GameViewModel game) return;
        if (Pick(pointer.Position) is not int index) return;
        e.Handled = true;
        await game.ClickSlotAsync(index);
        RequestNextFrameRendering();
    }

    protected override void OnOpenGlInit(GlInterface gl)
    {
        try
        {
            GL.LoadBindings(new Bindings(gl));
            if (GlVersion.Type == GlProfileType.OpenGL) OpenTK.Graphics.OpenGL4.GL.LoadBindings(new Bindings(gl));
            _scene = new SceneRenderer();
            _scene.Initialize(GlVersion.Type == GlProfileType.OpenGLES, Preview);
        }
        catch (Exception error)
        {
            System.Diagnostics.Trace.TraceError("OpenGL: {0}", error);
            _scene?.Dispose();
            _scene = null;
            Ready = false;
        }
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var size = PixelSize.FromSize(Bounds.Size, scale);
        if (_scene == null || size.Width <= 0 || size.Height <= 0) return;
        var game = DataContext as GameViewModel;
        var selected = game?.SelectedIngredient?.Slot ?? game?.SelectedSlot;
        int temperature = (int)Math.Round(Board?.AirTemperature ?? (Preview ? 180 : 0));
        _scene.Render(fb, size.Width, size.Height, Board?.BasketOpen == true, temperature, _slots, selected, _hover);
        if (_scene.IsMoving) RequestNextFrameRendering();
        if (!Ready) Ready = true;
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        _scene?.Dispose();
        _scene = null;
        Ready = false;
        Ready = false;
    }

    protected override void OnOpenGlLost()
    {
        _scene = null;
        Ready = false;
        Ready = false;
    }
}
