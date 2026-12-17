using Avalonia;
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

    public static readonly StyledProperty<bool> BasketOpenProperty =
        AvaloniaProperty.Register<AirFryerSceneControl, bool>(nameof(BasketOpen));

    public bool BasketOpen
    {
        get => GetValue(BasketOpenProperty);
        set => SetValue(BasketOpenProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == BasketOpenProperty) RequestNextFrameRendering();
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
        _scene.Render(fb, size.Width, size.Height, BasketOpen);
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
