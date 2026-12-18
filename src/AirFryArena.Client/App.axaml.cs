using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using AirFryArena.Client.ViewModels;
using AirFryArena.Client.Views;

namespace AirFryArena.Client;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var main = new MainViewModel();
            desktop.MainWindow = new MainWindow { DataContext = main };
            desktop.MainWindow.Closed += (_, _) => main.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
