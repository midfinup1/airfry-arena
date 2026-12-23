using AirFryArena.Client.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace AirFryArena.Client.Views;

public partial class GameView : UserControl
{
    public GameView()
    {
        InitializeComponent();
        ActionsLayer.LayoutUpdated += (_, _) => PositionActions();
    }

    internal AirFryerSceneControl CookingScene => Scene;

    private void ToggleMusic(object? sender, RoutedEventArgs e) =>
        (TopLevel.GetTopLevel(this) as MainWindow)?.TogglePlayer();

    private void PositionActions()
    {
        if (DataContext is not GameViewModel { QuickActions: true } game ||
            game.SelectedIngredient?.Slot is not int index) return;

        var size = ActionsLayer.Bounds.Size;
        var target = Scene.SlotPosition(index) ??
            new Point(size.Width * (index % 3 + .5) / 3, size.Height * (index / 3 + .5) / 2);
        // Для нижнего ряда показываем кнопки снизу, для верхнего — сверху.
        double x = target.X;
        double gap = Math.Min(62, size.Height * .13);
        double y = index < 3 ? target.Y - gap - Actions.Height : target.Y + gap;
        if (game.FromStrip)
        {
            x = size.Width * (index + .5) / 6;
            y = size.Height - Actions.Height - 4;
        }
        double rightInset = y + Actions.Height > size.Height - 54 ? 136 : 4;
        Canvas.SetLeft(Actions, Math.Clamp(x - Actions.Width / 2, 4, Math.Max(4, size.Width - Actions.Width - rightInset)));
        Canvas.SetTop(Actions, Math.Clamp(y, 4, Math.Max(4, size.Height - Actions.Height - 4)));
    }
}
