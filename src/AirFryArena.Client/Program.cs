using Avalonia;
using ReactiveUI.Avalonia;

namespace AirFryArena.Client;

sealed class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var index = Array.IndexOf(args, "--round-seconds");
        if (index >= 0 && index + 1 < args.Length
            && int.TryParse(args[index + 1], System.Globalization.CultureInfo.InvariantCulture, out var seconds)
            && seconds is >= 10 and <= 600)
            AirFryArena.Client.ViewModels.MainViewModel.RoundDuration = TimeSpan.FromSeconds(seconds);

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new AvaloniaNativePlatformOptions { RenderingMode = [AvaloniaNativeRenderingMode.OpenGl, AvaloniaNativeRenderingMode.Software] })
            .LogToTrace()
            .UseReactiveUI(_ => { });
}
