using AirFryArena.Client.Game;
using AirFryArena.Client.Services;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;
using Avalonia.Threading;
using ReactiveUI;

namespace AirFryArena.Client.ViewModels;

// Корневая ViewModel окна: хранит текущий экран, запущенную партию и переключает экраны.
public class MainViewModel : ViewModelBase
{
    public static readonly TimeSpan RoundDuration = TimeSpan.FromMinutes(3);

    private ViewModelBase _currentScreen = null!;
    private ActiveMatch? _match;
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

    public void ShowMenu(string? notice = null)
    {
        StopMatch();
        Navigate(new MainMenuViewModel(this, notice));
    }

    public void StartPractice()
    {
        var match = BeginMatch(new LocalGameSession(PlayerName, new PracticeRound(RoundDuration)));
        Navigate(new GameViewModel(this, match));
        match.Start();
        WatchCompletion(match);
    }

    public void LeaveMatch(string notice) => ShowMenu(notice);

    private ActiveMatch BeginMatch(IGameSession session)
    {
        StopMatch();
        _match = new ActiveMatch(session);
        return _match;
    }

    private void WatchCompletion(ActiveMatch match) =>
        match.Completion.ContinueWith(task => Dispatcher.UIThread.Post(() => OnMatchCompleted(match, task)),
            TaskScheduler.Default);

    private void OnMatchCompleted(ActiveMatch match, Task<MatchFinished> task)
    {
        // Пользователь уже ушёл с этой партии.
        if (!ReferenceEquals(match, _match))
            return;
        if (task.IsCompletedSuccessfully)
        {
            var session = match.Session;
            var results = new ResultsViewModel(this, session.LocalName, session.OpponentName,
                session.LocalId, session.OpponentId, session.IsNetwork, task.Result);
            StopMatch();
            Navigate(results);
        }
        else if (task.Exception?.InnerException is { } error)
        {
            ShowMenu("Партия прервана. " + NetworkSession.DescribeError(error));
        }
    }

    private void StopMatch()
    {
        var match = _match;
        _match = null;
        if (match != null)
            _ = match.DisposeAsync().AsTask();
    }

    private void Navigate(ViewModelBase screen)
    {
        var previous = _currentScreen;
        CurrentScreen = screen;
        previous?.Dispose();
    }

    protected override void OnDisposing()
    {
        StopMatch();
        _currentScreen?.Dispose();
    }
}
