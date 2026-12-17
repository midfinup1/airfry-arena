using ReactiveUI;

namespace AirFryArena.Client.ViewModels;

// Корневая ViewModel окна: хранит текущий экран и переключает экраны.
public class MainViewModel : ViewModelBase
{
    private ViewModelBase _currentScreen = null!;
    private string _playerName = "Игрок";

    public MainViewModel()
    {
        ShowMenu();
    }

    public ViewModelBase CurrentScreen
    {
        get => _currentScreen;
        private set => this.RaiseAndSetIfChanged(ref _currentScreen, value);
    }

    public string PlayerName
    {
        get => _playerName;
        set => this.RaiseAndSetIfChanged(ref _playerName, value);
    }

    public void ShowMenu(string? notice = null) => Navigate(new MainMenuViewModel(this, notice));

    public void ShowDemoGame() => Navigate(new GameViewModel(this));

    private void Navigate(ViewModelBase screen)
    {
        var previous = _currentScreen;
        CurrentScreen = screen;
        previous?.Dispose();
    }

    protected override void OnDisposing() => _currentScreen?.Dispose();
}
