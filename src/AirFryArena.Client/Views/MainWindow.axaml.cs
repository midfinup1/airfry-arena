using AirFryArena.Client.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace AirFryArena.Client.Views;

public partial class MainWindow : Window
{
    private Vector? _grab;
    private Point? _menuPosition;
    private Point? _gamePosition;
    private bool InGame => DataContext is MainViewModel { InGame: true };

    public MainWindow()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, OnShortcut, RoutingStrategies.Tunnel);
        PlayerLayer.LayoutUpdated += (_, _) => PlaceRadio();
        Grip.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(Grip).Properties.IsLeftButtonPressed) return;
            _grab = e.GetPosition(PlayerLayer) - Radio.Bounds.Position;
            e.Pointer.Capture(Grip);
            e.Handled = true;
        };
        Grip.PointerMoved += (_, e) =>
        {
            if (_grab is not { } offset) return;
            var position = Clamp(e.GetPosition(PlayerLayer) - offset);
            if (InGame) _gamePosition = position;
            else _menuPosition = position;
            PlaceRadio();
        };
        Grip.PointerReleased += (_, e) => e.Pointer.Capture(null);
        Grip.PointerCaptureLost += (_, _) => _grab = null;
    }

    private Point Clamp(Point point) => new(
        Math.Clamp(point.X, 6, Math.Max(6, PlayerLayer.Bounds.Width - Radio.Bounds.Width - 6)),
        Math.Clamp(point.Y, 6, Math.Max(6, PlayerLayer.Bounds.Height - Radio.Bounds.Height - 6)));

    private void PlaceRadio()
    {
        if (!Radio.IsVisible)
        {
            _menuPosition = null;
            return;
        }
        if (Radio.Bounds.Height == 0) return;
        Point position;
        if ((InGame ? _gamePosition : _menuPosition) is { } saved)
            position = saved;
        else if (InGame)
        {
            if (this.GetVisualDescendants().OfType<GameView>().FirstOrDefault() is not { } game) return;
            var scene = game.CookingScene;
            var corner = scene.TranslatePoint(new Point(0, scene.Bounds.Height), PlayerLayer);
            if (corner == null) return;
            position = new Point(corner.Value.X + 12, corner.Value.Y - Radio.Bounds.Height - 12);
        }
        else
        {
            var corner = MenuMusic.TranslatePoint(new Point(MenuMusic.Bounds.Width, MenuMusic.Bounds.Height), PlayerLayer);
            if (corner == null) return;
            position = new Point(corner.Value.X - Radio.Bounds.Width, corner.Value.Y + 8);
        }
        position = Clamp(position);
        Canvas.SetLeft(Radio, position.X);
        Canvas.SetTop(Radio, position.Y);
    }

    public void TogglePlayer() => (DataContext as MainViewModel)?.Music.Toggle();

    public void OpenBook()
    {
        if (DataContext is not MainViewModel main) return;
        if (main.CurrentScreen is MainMenuViewModel menu) menu.ShowRules();
        if (main.CurrentScreen is GameViewModel game) game.ShowBook();
    }

    private void OnShortcut(object? sender, KeyEventArgs e)
    {
        if (DataContext is not MainViewModel main || e.Key != Key.Escape) return;
        if (main.CurrentScreen is GameViewModel { ConfirmDiscard: true } discard) discard.CancelDiscard();
        else if (main.CurrentScreen is GameViewModel { ConfirmExit: true } dialog) dialog.Resume();
        else if (main.CurrentScreen is GameViewModel { BookOpen: true } book) book.HideBook();
        else if (main.CurrentScreen is MainMenuViewModel { RulesOpen: true } menu) menu.HideRules();
        else if (main.CurrentScreen is GameViewModel game && (game.HasSelection || game.SelectedSlot != null))
            game.ClearSelection();
        else if (main.Music.Open) main.Music.Close();
        else return;
        e.Handled = true;
    }
}
