using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace AirFryArena.Client.Views;

public partial class ResultsView : UserControl
{
    public ResultsView()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            if (Confetti.IsVisible) Celebrate();
        };
    }

    private void Celebrate()
    {
        IBrush[] colors = [Brushes.Gold, Brushes.LightGreen, Brushes.Coral, Brushes.SkyBlue];
        var pieces = Enumerable.Range(0, 52).Select(index =>
        {
            var piece = new Border { Background = colors[index % colors.Length], Width = 8, Height = 12 };
            Confetti.Children.Add(piece);
            return (Piece: piece, X: Random.Shared.NextDouble(), Delay: Random.Shared.NextDouble() * .7);
        }).ToArray();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        DispatcherTimer.Run(() =>
        {
            double elapsed = clock.Elapsed.TotalSeconds;
            if (elapsed > 2.5 || !IsLoaded)
            {
                Confetti.Children.Clear();
                return false;
            }
            foreach (var piece in pieces)
            {
                double age = elapsed - piece.Delay;
                Canvas.SetLeft(piece.Piece, piece.X * Bounds.Width + 22 * Math.Sin(age * 5 + piece.X * 20));
                Canvas.SetTop(piece.Piece, age * (Bounds.Height + 20) / 1.7 - 14);
            }
            return true;
        }, TimeSpan.FromMilliseconds(25));
    }
}
