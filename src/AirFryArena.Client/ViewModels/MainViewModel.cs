using ReactiveUI;

namespace AirFryArena.Client.ViewModels;

public class MainViewModel : ViewModelBase
{
    private string _greeting = "Кулинарная битва";

    public string Greeting
    {
        get => _greeting;
        set => this.RaiseAndSetIfChanged(ref _greeting, value);
    }
}
