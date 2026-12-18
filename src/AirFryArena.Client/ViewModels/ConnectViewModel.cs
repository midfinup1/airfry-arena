using System.Globalization;
using System.Net.Sockets;
using AirFryArena.Client.Game;
using AirFryArena.Client.Services;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;

namespace AirFryArena.Client.ViewModels;

// Создание сессии (ведущий) или подключение к ней по адресу.
public class ConnectViewModel : ViewModelBase
{
    public const int DefaultPort = 45454;

    private readonly MainViewModel _main;
    private CancellationTokenSource? _waiting;
    private string _address = "";
    private string _port = DefaultPort.ToString(CultureInfo.InvariantCulture);
    private string? _status;
    private string? _error;
    private bool _isBusy;

    public ConnectViewModel(MainViewModel main, bool isHost)
    {
        _main = main;
        IsHost = isHost;
        PlayerName = main.PlayerName;
        Title = isHost ? "Создать игру" : "Подключиться к игре";
        if (isHost)
        {
            var addresses = NetworkGameSession.LocalAddresses();
            HostAddress = addresses.FirstOrDefault();
            OtherAddresses = string.Join(", ", addresses.Skip(1));
        }
    }

    public bool IsHost { get; }
    public bool IsGuest => !IsHost;
    public string Title { get; }
    public string PlayerName { get; }
    public string? HostAddress { get; }
    public string OtherAddresses { get; } = "";
    public bool HasOtherAddresses => OtherAddresses.Length > 0;
    public string HostHint => HostAddress == null
        ? "Сетевой адрес не найден. Подключитесь к сети и откройте этот экран заново. Для двух окон на одном компьютере используйте 127.0.0.1."
        : "Передайте сопернику адрес и порт. Оба компьютера должны быть в одной сети.";
    public string ConnectButtonText => IsHost ? "Создать и ждать игрока" : "Подключиться";

    public string Address
    {
        get => _address;
        set { if (Set(ref _address, value)) Changed(nameof(CanConnect)); }
    }

    public string Port
    {
        get => _port;
        set { if (Set(ref _port, value)) Changed(nameof(CanConnect)); }
    }

    public string? Status
    {
        get => _status;
        private set => Set(ref _status, value);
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

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            Set(ref _isBusy, value);
            Changed(nameof(CancelButtonText));
            Changed(nameof(CanConnect));
        }
    }

    public string CancelButtonText => IsBusy ? "Отменить ожидание" : "Назад";

    public bool CanConnect => !IsBusy && (IsHost || !string.IsNullOrWhiteSpace(Address))
        && TryParsePort(Port, out _);

    public async Task ConnectAsync()
    {
        if (!CanConnect || !TryParsePort(Port, out var port))
            return;
        var waiting = _waiting = new CancellationTokenSource();
        IsBusy = true;
        Error = null;
        Status = IsHost ? "Открываем порт…" : $"Подключаемся к {Address.Trim()}:{port}…";
        NetworkGameSession? session = null;
        try
        {
            session = IsHost
                ? await NetworkGameSession.HostAsync(port, PlayerName,
                    new CoreRound(MainViewModel.RoundDuration),
                    endpoint => Status = $"Ждём соперника на порту {endpoint.Port}…",
                    waiting.Token)
                : await NetworkGameSession.JoinAsync(Address.Trim(), port, PlayerName, waiting.Token);
        }
        catch (OperationCanceledException) when (waiting.IsCancellationRequested)
        {
            Status = IsHost ? "Ожидание отменено." : "Подключение отменено.";
        }
        catch (Exception error) when (error is SocketException or IOException or ArgumentException
            or ProtocolException or OperationCanceledException)
        {
            Status = null;
            Error = error is OperationCanceledException
                ? "Нет ответа за 10 секунд. Проверьте адрес и порт. Сеть может блокировать связь между устройствами."
                : NetworkSession.DescribeError(error);
        }
        finally
        {
            _waiting = null;
            waiting.Dispose();
            if (!IsDisposed)
                IsBusy = false;
        }

        if (session == null)
            return;
        if (IsDisposed)
        {
            await session.DisposeAsync();
            return;
        }
        _main.OpenLobby(session);
    }

    public void Cancel()
    {
        if (_waiting != null)
            _waiting.Cancel();
        else
            _main.ShowMenu();
    }

    private bool TryParsePort(string text, out int port) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out port)
        && port >= (IsHost ? 0 : 1) && port <= 65535;

    protected override void OnDisposing() => _waiting?.Cancel();
}
