using AirFryArena.Client.Services;
using AirFryArena.Network.Protocol;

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

        _match.MessageReceived += OnMessage;
    }

    public string PlayerName { get; }
    public string OpponentName { get; }

    public bool IsReady
    {
        get => _isReady;
        private set
        {
            Set(ref _isReady, value);
            Changed(nameof(ReadyButtonText));
            Changed(nameof(LocalReadyText));
            Changed(nameof(Status));
        }
    }

    public bool OpponentReady
    {
        get => _opponentReady;
        private set
        {
            Set(ref _opponentReady, value);
            Changed(nameof(OpponentReadyText));
            Changed(nameof(Status));
        }
    }

    public string? Error
    {
        get => _error;
        private set
        {
            Set(ref _error, value);
            Changed(nameof(HasError));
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
        _ => "Раунд начнётся, когда оба игрока будут готовы."
    };

    public void Leave() => _main.ShowMenu("Вы покинули сессию.");

    protected override void OnDisposing() => _match.MessageReceived -= OnMessage;

    public async Task ToggleReadyAsync()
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
