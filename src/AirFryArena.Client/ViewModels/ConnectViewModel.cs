using System.Globalization;
using System.Net.Sockets;
using AirFryArena.Client.Game;
using AirFryArena.Client.Services;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;
using ReactiveUI;
using ReactiveUI.Primitives;

namespace AirFryArena.Client.ViewModels;

// Создание сессии (ведущий) или подключение к ней по адресу.
public class ConnectViewModel : ViewModelBase
{
    public const int DefaultPort = 45454;

    private readonly MainViewModel _main;
    private CancellationTokenSource? _waiting;
    private string _address = "127.0.0.1";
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
        var addresses = NetworkGameSession.LocalAddresses();
        LocalAddresses = addresses.Count > 0
            ? "Адреса этого компьютера: " + string.Join(", ", addresses)
            : "Адрес в локальной сети не найден. На одном компьютере используйте 127.0.0.1.";

        var inputValid = this.WhenAnyValue(x => x.Address, x => x.Port, x => x.IsBusy,
            (address, port, busy) => !busy && (IsHost || !string.IsNullOrWhiteSpace(address))
                && TryParsePort(port, out _));
        ConnectCommand = ReactiveCommand.CreateFromTask(ConnectAsync, inputValid);
        CancelCommand = ReactiveCommand.Create(Cancel);
    }

    public bool IsHost { get; }
    public bool IsGuest => !IsHost;
    public string Title { get; }
    public string PlayerName { get; }
    public string LocalAddresses { get; }
    public string ConnectButtonText => IsHost ? "Создать и ждать игрока" : "Подключиться";

    public string Address
    {
        get => _address;
        set => this.RaiseAndSetIfChanged(ref _address, value);
    }

    public string Port
    {
        get => _port;
        set => this.RaiseAndSetIfChanged(ref _port, value);
    }

    public string? Status
    {
        get => _status;
        private set => this.RaiseAndSetIfChanged(ref _status, value);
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

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            this.RaiseAndSetIfChanged(ref _isBusy, value);
            this.RaisePropertyChanged(nameof(CancelButtonText));
        }
    }

    public string CancelButtonText => IsBusy ? "Отменить ожидание" : "Назад";

    public ReactiveCommand<RxVoid, RxVoid> ConnectCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> CancelCommand { get; }

    private async Task ConnectAsync()
    {
        if (!TryParsePort(Port, out var port))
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
                    new PracticeRound(MainViewModel.RoundDuration),
                    endpoint => Status = $"Ожидаем второго игрока на порту {endpoint.Port}…",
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
                ? "Ведущий не ответил за 10 секунд. Проверьте адрес и порт."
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

    private void Cancel()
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
