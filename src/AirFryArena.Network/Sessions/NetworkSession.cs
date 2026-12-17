using System.Diagnostics;
using System.Net.Sockets;
using System.Threading.Channels;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Transport;

namespace AirFryArena.Network.Sessions;

public sealed class NetworkSession : IAsyncDisposable
{
    private readonly IMessageConnection _connection;
    private readonly IHostedRound? _round;
    private readonly Channel<ProtocolMessage> _inputs = Channel.CreateBounded<ProtocolMessage>(32);
    private readonly CancellationTokenSource _stop = new();
    private readonly HashSet<(Guid, Guid)> _commands = [];
    private readonly Stopwatch _clock = new();
    private TimeSpan _lastUpdate;
    private readonly Stopwatch _silence = new();
    private Guid? _pendingPing;
    private long _sequence = -1;
    private RoundState? _latest;
    private bool _localReady;
    private bool _remoteReady;
    private int _runStarted;

    public ServerHello Players { get; }
    public string GuestName { get; }
    public bool IsHost => _round != null;
    public Guid LocalId => IsHost ? Players.HostId : Players.PlayerId;
    public event Action<ProtocolMessage>? Updated;

    private NetworkSession(IMessageConnection connection, ServerHello players, string guestName, IHostedRound? round)
    {
        _connection = connection;
        Players = players;
        GuestName = guestName;
        _round = round;
    }

    public static string DescribeError(Exception error) => error switch
    {
        SocketException { SocketErrorCode: SocketError.AddressAlreadyInUse } => "Порт занят. Выберите другой порт.",
        SocketException { SocketErrorCode: SocketError.AddressNotAvailable } => "Адрес недоступен на этом компьютере.",
        SocketException { SocketErrorCode: SocketError.ConnectionRefused } => "Нет подключения. Проверьте адрес и порт ведущего.",
        SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData } => "Адрес ведущего не найден.",
        SocketException => "Не удалось связаться с соперником. Проверьте сеть.",
        IOException { InnerException: SocketException } => "Соединение с соперником потеряно.",
        OperationCanceledException => "Ожидание отменено.",
        _ => error.Message
    };

    public static async Task<NetworkSession> HostAsync(TcpMessageListener listener, string name,
        IHostedRound round, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(round);
        var connection = await listener.AcceptAsync(token).ConfigureAwait(false);
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            if ((await connection.ReceiveAsync(timeout.Token).ConfigureAwait(false))?.Message is not ClientHello guest)
                throw new ProtocolException("Игрок не представился при подключении.");
            var players = new ServerHello(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), name);
            await connection.SendAsync(players, timeout.Token).ConfigureAwait(false);
            return new NetworkSession(connection, players, guest.PlayerName, round);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public static async Task<NetworkSession> JoinAsync(string address, int port, string name,
        CancellationToken token = default)
    {
        if (Uri.CheckHostName(address) == UriHostNameType.Unknown)
            throw new ArgumentException("Укажите IP-адрес или имя компьютера ведущего.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var connection = await TcpMessageConnection.ConnectAsync(address, port, timeout.Token).ConfigureAwait(false);
        try
        {
            await connection.SendAsync(new ClientHello(name), timeout.Token).ConfigureAwait(false);
            if ((await connection.ReceiveAsync(timeout.Token).ConfigureAwait(false))?.Message is not ServerHello players)
                throw new ProtocolException("Ведущий не подтвердил подключение.");
            return new NetworkSession(connection, players, name, null);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public ValueTask SetReadyAsync(bool ready, CancellationToken token = default) =>
        _inputs.Writer.WriteAsync(new PlayerReady(ready), token);

    public ValueTask SubmitAsync(PlayerAction action, CancellationToken token = default)
    {
        MessageSerializer.Validate(ProtocolEnvelope.Create(action));
        return _inputs.Writer.WriteAsync(action, token);
    }

    public async Task<MatchFinished> RunAsync(CancellationToken token = default)
    {
        if (Interlocked.Exchange(ref _runStarted, 1) != 0)
            throw new InvalidOperationException("Для следующего раунда создайте новую сессию.");

        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(token, _stop.Token);
        try
        {
            return await Task.Run(() => ProcessAsync(lifetime.Token), lifetime.Token).ConfigureAwait(false);
        }
        catch (Exception) when (lifetime.IsCancellationRequested)
        {
            throw new OperationCanceledException(lifetime.Token);
        }
        finally
        {
            await DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task<MatchFinished> ProcessAsync(CancellationToken lifetime)
    {
        using var pending = CancellationTokenSource.CreateLinkedTokenSource(lifetime);
        var token = pending.Token;
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        var tick = timer.WaitForNextTickAsync(token).AsTask();
        var input = _inputs.Reader.ReadAsync(token).AsTask();
        var incoming = ReadAsync(token);
        _silence.Start();
        try
        {
            while (true)
            {
                await Task.WhenAny(incoming, input, tick);
                token.ThrowIfCancellationRequested();
                if (tick.IsCompleted)
                {
                    await tick;
                    if (_silence.Elapsed >= TimeSpan.FromSeconds(10) && !incoming.IsCompleted)
                        throw new IOException("Соперник не отвечает более 10 секунд.");
                    if (_pendingPing == null && _silence.Elapsed >= TimeSpan.FromSeconds(3))
                    {
                        _pendingPing = Guid.NewGuid();
                        await SendAsync(new Ping(_pendingPing.Value), token);
                    }
                    if (IsHost && _clock.IsRunning)
                    {
                        Advance();
                        if (await PublishAsync(token) is { } result)
                            return result;
                    }
                    tick = timer.WaitForNextTickAsync(token).AsTask();
                }
                if (incoming.IsCompleted)
                {
                    var envelope = await incoming;
                    _silence.Restart();
                    if (await HandleAsync(envelope.Message, envelope.MessageId, token) is { } result)
                        return result;
                    incoming = ReadAsync(token);
                }
                if (input.IsCompleted)
                {
                    var message = await input;
                    if (await HandleAsync(message, null, token) is { } result)
                        return result;
                    input = _inputs.Reader.ReadAsync(token).AsTask();
                }
            }
        }
        finally
        {
            pending.Cancel();
            await Task.WhenAll(incoming, input, tick).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private async Task SendAsync(ProtocolMessage message, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            await _connection.SendAsync(message, timeout.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new IOException("Не удалось отправить сообщение за 10 секунд.");
        }
    }

    private async Task<ProtocolEnvelope> ReadAsync(CancellationToken token) =>
        await _connection.ReceiveAsync(token) ?? throw new IOException("Соперник отключился.");

    private async Task<MatchFinished?> HandleAsync(ProtocolMessage message, Guid? remoteId, CancellationToken token)
    {
        if (message is PlayerReady ready && _sequence < 0)
        {
            if (remoteId == null)
            {
                _localReady = ready.IsReady;
                await SendAsync(ready, token);
            }
            else
            {
                _remoteReady = ready.IsReady;
                Updated?.Invoke(ready);
            }
            if (_round != null && _localReady && _remoteReady)
            {
                _round.Start(Players.HostId, Players.PlayerId);
                _clock.Start();
                return await PublishAsync(token);
            }
        }
        else if (message is PlayerAction action && _sequence >= 0)
        {
            if (_round == null)
            {
                if (remoteId != null)
                    throw new ProtocolException("Клиент не принимает команды ведущего.");
                await SendAsync(action, token);
                return null;
            }

            Advance();
            if (_round.Result != null)
                return await PublishAsync(token);
            var player = remoteId == null ? Players.HostId : Players.PlayerId;
            var reason = _commands.Add((player, action.CommandId))
                ? _round.Apply(player, action) : "Команда уже получена.";
            if (reason != null)
                await RejectAsync(remoteId, reason, token);
            else
                return await PublishAsync(token);
        }
        else if (message is PlayerReady or PlayerAction)
            await RejectAsync(remoteId, _sequence < 0 ? "Дождитесь начала раунда." : "Раунд уже начался.", token);
        else if (remoteId != null && message is Ping ping)
            await SendAsync(new Pong(ping.PingId), token);
        else if (remoteId != null && message is Pong pong && pong.PingId == _pendingPing)
            _pendingPing = null;
        else if (remoteId != null && !IsHost)
        {
            switch (message)
            {
                case StateSnapshot snapshot when _remoteReady && snapshot.Sequence == _sequence + 1:
                    CheckPlayers(snapshot.State);
                    _sequence = snapshot.Sequence;
                    Updated?.Invoke(snapshot);
                    break;
                case MatchFinished finished when _sequence >= 0:
                    CheckResult(finished);
                    return finished;
                case ProtocolError error:
                    Updated?.Invoke(error);
                    break;
                default:
                    throw new ProtocolException("Неожиданное сообщение ведущего.");
            }
        }
        else
            throw new ProtocolException("Неожиданное сообщение клиента.");
        return null;
    }

    private void Advance()
    {
        var now = _clock.Elapsed;
        _round!.Advance(now - _lastUpdate);
        _lastUpdate = now;
    }

    private async Task<MatchFinished?> PublishAsync(CancellationToken token)
    {
        var state = _round!.Snapshot();
        CheckPlayers(state);
        var snapshot = new StateSnapshot(++_sequence, state);
        await SendAsync(snapshot, token);
        Updated?.Invoke(snapshot);
        var result = _round.Result;
        if (result != null)
        {
            CheckResult(result);
            await SendAsync(result, token);
        }
        return result;
    }

    private void CheckPlayers(RoundState state)
    {
        if (state.Host.PlayerId != Players.HostId || state.Guest.PlayerId != Players.PlayerId)
            throw new ProtocolException("В состоянии раунда указаны другие игроки.");
        _latest = state;
    }

    private void CheckResult(MatchFinished result)
    {
        if (_latest == null || !result.Scores.TryGetValue(Players.HostId, out var host)
            || !result.Scores.TryGetValue(Players.PlayerId, out var guest)
            || host != _latest.Host.Score || guest != _latest.Guest.Score
            || result.IsDraw != (host == guest)
            || !result.IsDraw && result.WinnerPlayerId != (host > guest ? Players.HostId : Players.PlayerId))
            throw new ProtocolException("Итог не совпадает с последним счётом.");
    }

    private async Task RejectAsync(Guid? remoteId, string reason, CancellationToken token)
    {
        var error = new ProtocolError(ProtocolErrorCode.ActionRejected, reason, remoteId);
        if (remoteId != null)
            await SendAsync(error, token);
        else
            Updated?.Invoke(error);
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _inputs.Writer.TryComplete();
        await _connection.DisposeAsync().ConfigureAwait(false);
    }
}
