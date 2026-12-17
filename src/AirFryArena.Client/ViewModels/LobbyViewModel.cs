using AirFryArena.Client.Services;
using AirFryArena.Network.Protocol;
using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace AirFryArena.Client.ViewModels;

// Ожидание готовности обоих игроков перед общим стартом.
public class LobbyViewModel : ViewModelBase
{
    private readonly MainViewModel _main;
    private readonly ActiveMatch _match;
    private bool _isReady;
    private bool _opponentReady;
    private string? _error;

    public LobbyViewModel(MainViewModel main, ActiveMatch match)
    {
        _main = main;
        _match = match;
        PlayerName = match.Session.LocalName;
        OpponentName = match.Session.OpponentName;
        _opponentReady = match.OpponentReady;

        ToggleReadyCommand = ReactiveCommand.CreateFromTask(ToggleReadyAsync);
        LeaveCommand = ReactiveCommand.Create(() => _main.ShowMenu("Вы покинули сессию."));

        Track(Signal.FromEvent<ProtocolMessage>(
                handler => _match.MessageReceived += handler,
                handler => _match.MessageReceived -= handler)
            .Subscribe(OnMessage));
    }

    public string PlayerName { get; }
    public string OpponentName { get; }

    public bool IsReady
    {
        get => _isReady;
        private set
        {
            this.RaiseAndSetIfChanged(ref _isReady, value);
            this.RaisePropertyChanged(nameof(ReadyButtonText));
            this.RaisePropertyChanged(nameof(LocalReadyText));
            this.RaisePropertyChanged(nameof(Status));
        }
    }

    public bool OpponentReady
    {
        get => _opponentReady;
        private set
        {
            this.RaiseAndSetIfChanged(ref _opponentReady, value);
            this.RaisePropertyChanged(nameof(OpponentReadyText));
            this.RaisePropertyChanged(nameof(Status));
        }
    }

    public string? Error
    {
        get => _error;
        private set
        {
            this.RaiseAndSetIfChanged(ref _error, value);
            this.RaisePropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(Error);

    public string ReadyButtonText => IsReady ? "Снять готовность" : "Я готов";
    public string LocalReadyText => IsReady ? "готов" : "не готов";
    public string OpponentReadyText => OpponentReady ? "готов" : "не готов";

    public string Status => (IsReady, OpponentReady) switch
    {
        (true, true) => "Оба игрока готовы. Начинаем…",
        (true, false) => "Ждём готовности соперника.",
        (false, true) => "Соперник готов. Подтвердите готовность.",
        _ => "Подтвердите готовность, когда будете готовы начать."
    };

    public ReactiveCommand<RxVoid, RxVoid> ToggleReadyCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> LeaveCommand { get; }

    private async Task ToggleReadyAsync()
    {
        var ready = !IsReady;
        try
        {
            await _match.Session.SetReadyAsync(ready);
            IsReady = ready;
        }
        catch (Exception error) when (error is System.Threading.Channels.ChannelClosedException
            or ObjectDisposedException or OperationCanceledException)
        {
            Error = "Соединение уже закрыто.";
        }
    }

    private void OnMessage(ProtocolMessage message)
    {
        switch (message)
        {
            case PlayerReady ready:
                OpponentReady = ready.IsReady;
                break;
            case StateSnapshot:
                _main.ShowGame(_match);
                break;
            case ProtocolError error:
                Error = error.Message;
                break;
        }
    }
}
