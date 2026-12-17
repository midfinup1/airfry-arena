using ReactiveUI;
using ReactiveUI.Primitives;

namespace AirFryArena.Client.ViewModels;

public class MainMenuViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private string _playerName;

    public MainMenuViewModel(MainViewModel main, string? notice = null)
    {
        _main = main;
        _playerName = main.PlayerName;
        Notice = notice;

        var nameIsValid = this.WhenAnyValue(x => x.PlayerName)
            .Select(name => !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= 32);
        PracticeCommand = ReactiveCommand.Create(() =>
        {
            _main.PlayerName = PlayerName.Trim();
            _main.StartPractice();
        }, nameIsValid);
    }

    public string PlayerName
    {
        get => _playerName;
        set => this.RaiseAndSetIfChanged(ref _playerName, value);
    }

    public string? Notice { get; }
    public bool HasNotice => !string.IsNullOrEmpty(Notice);

    public ReactiveCommand<RxVoid, RxVoid> PracticeCommand { get; }
}
