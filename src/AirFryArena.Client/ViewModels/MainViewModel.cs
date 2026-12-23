using AirFryArena.Client.Game;
using AirFryArena.Client.Services;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;
using Avalonia.Threading;

namespace AirFryArena.Client.ViewModels;

// Корневая ViewModel окна: хранит текущий экран, запущенную партию и переключает экраны.
public class MainViewModel : ViewModelBase
{
    // Длительность раунда у ведущего. Меняется параметром запуска --round-seconds.
    public static TimeSpan RoundDuration { get; set; } = TimeSpan.FromMinutes(3);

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
        private set
        {
            Set(ref _currentScreen, value);
            Changed(nameof(InGame));
        }
    }

    public MusicViewModel Music { get; } = new();
    public bool InGame => CurrentScreen is GameViewModel;

    public string PlayerName
    {
        get => _playerName;
        set => Set(ref _playerName, value);
    }

    public void ShowMenu(string? notice = null)
    {
        StopMatch();
        Navigate(new MainMenuViewModel(this, notice));
    }

    public void StartPractice()
    {
        var match = BeginMatch(new LocalGameSession(PlayerName, new CoreRound(RoundDuration)));
        Navigate(new GameViewModel(this, match));
        match.Start();
        WatchCompletion(match);
    }

    public void ShowConnect(bool isHost)
    {
        StopMatch();
        Navigate(new ConnectViewModel(this, isHost));
    }

    // Сетевая сессия установлена: ждём готовности обоих игроков.
    public void OpenLobby(IGameSession session)
    {
        var match = BeginMatch(session);
        Navigate(new LobbyViewModel(this, match));
        match.Start();
        WatchCompletion(match);
    }

    public void ShowGame(ActiveMatch match)
    {
        if (ReferenceEquals(match, _match) && CurrentScreen is not GameViewModel)
            Navigate(new GameViewModel(this, match));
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
        else if (task.IsCanceled)
        {
            ShowMenu("Партия остановлена.");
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
        Music.Close();
        Music.Suspended = false;
        var previous = _currentScreen;
        CurrentScreen = screen;
        previous?.Dispose();
    }

    protected override void OnDisposing()
    {
        StopMatch();
        Music.Dispose();
        _currentScreen?.Dispose();
    }
}
