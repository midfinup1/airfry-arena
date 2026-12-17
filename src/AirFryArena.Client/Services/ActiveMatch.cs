using AirFryArena.Network.Protocol;
using Avalonia.Threading;

namespace AirFryArena.Client.Services;

// Запущенная партия: переносит сообщения сессии в поток интерфейса и хранит последний снимок.
public sealed class ActiveMatch : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private Task<MatchFinished>? _completion;
    private int _disposed;

    public ActiveMatch(IGameSession session)
    {
        Session = session;
        Session.Updated += OnUpdated;
    }

    public IGameSession Session { get; }
    public StateSnapshot? LatestSnapshot { get; private set; }
    public bool OpponentReady { get; private set; }
    public bool IsStarted => LatestSnapshot != null;
    public Task<MatchFinished> Completion => _completion ?? throw new InvalidOperationException("Партия не запущена.");

    // Вызывается в потоке интерфейса.
    public event Action<ProtocolMessage>? MessageReceived;

    public Task<MatchFinished> Start() => _completion ??= Session.RunAsync(_stop.Token);

    private void OnUpdated(ProtocolMessage message) => Dispatcher.UIThread.Post(() =>
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;
        switch (message)
        {
            case StateSnapshot snapshot when snapshot.Sequence > (LatestSnapshot?.Sequence ?? -1):
                LatestSnapshot = snapshot;
                break;
            case StateSnapshot:
                return;
            case PlayerReady ready:
                OpponentReady = ready.IsReady;
                break;
        }
        MessageReceived?.Invoke(message);
    });

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        Session.Updated -= OnUpdated;
        await _stop.CancelAsync().ConfigureAwait(false);
        if (_completion != null)
            await ((Task)_completion).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await Session.DisposeAsync().ConfigureAwait(false);
        _stop.Dispose();
    }
}
