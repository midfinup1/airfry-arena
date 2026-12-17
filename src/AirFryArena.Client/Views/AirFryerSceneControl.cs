using Avalonia;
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

    private SceneRenderer? _scene;

    protected override void OnOpenGlInit(GlInterface gl)
    {
        GL.LoadBindings(new Bindings(gl));
        _scene = new SceneRenderer();
        _scene.Initialize(GlVersion.Type == GlProfileType.OpenGLES);
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb)
    {
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var size = PixelSize.FromSize(Bounds.Size, scale);
        if (_scene == null || size.Width <= 0 || size.Height <= 0) return;
        _scene.Render(fb, size.Width, size.Height, Board?.BasketOpen == true, _slots);
        if (_scene.IsMoving) RequestNextFrameRendering();
        Ready = true;
    }

    protected override void OnOpenGlDeinit(GlInterface gl)
    {
        _scene?.Dispose();
        _scene = null;
        Ready = false;
    }

    protected override void OnOpenGlLost()
    {
        _scene = null;
        Ready = false;
    }
}
