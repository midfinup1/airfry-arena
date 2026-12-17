using System.Threading.Channels;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;

namespace AirFryArena.Client.Services;

// Тренировка на одном компьютере: раунд считается в фоне, команды обрабатываются по очереди,
// как у ведущего в сетевой партии. Соперник не действует.
public sealed class LocalGameSession(string playerName, IHostedRound round) : IGameSession
{
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(100);
    private readonly Channel<PlayerAction> _inputs = Channel.CreateBounded<PlayerAction>(32);
    private long _sequence = -1;
    private int _started;

    public string LocalName { get; } = playerName;
    public string OpponentName => "Тренировка";
    public Guid LocalId { get; } = Guid.NewGuid();
    public Guid OpponentId { get; } = Guid.NewGuid();
    public bool IsNetwork => false;
    public event Action<ProtocolMessage>? Updated;

    public ValueTask SetReadyAsync(bool ready, CancellationToken token = default) => ValueTask.CompletedTask;

    public ValueTask SubmitAsync(PlayerAction action, CancellationToken token = default) =>
        _inputs.Writer.WriteAsync(action, token);

    public Task<MatchFinished> RunAsync(CancellationToken token = default)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            throw new InvalidOperationException("Для следующей тренировки создайте новую сессию.");
        return Task.Run(() => ProcessAsync(token), token);
    }

    private async Task<MatchFinished> ProcessAsync(CancellationToken token)
    {
        round.Start(LocalId, OpponentId);
        Publish();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var last = TimeSpan.Zero;
        using var timer = new PeriodicTimer(Step);
        var tick = timer.WaitForNextTickAsync(token).AsTask();
        var input = _inputs.Reader.WaitToReadAsync(token).AsTask();
        while (true)
        {
            await Task.WhenAny(tick, input).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (tick.IsCompleted)
                tick = timer.WaitForNextTickAsync(token).AsTask();
            if (input.IsCompleted)
            {
                if (!await input.ConfigureAwait(false))
                    throw new OperationCanceledException("Тренировка остановлена.");
                input = _inputs.Reader.WaitToReadAsync(token).AsTask();
            }

            var now = clock.Elapsed;
            round.Advance(now - last);
            last = now;
            while (round.Result == null && _inputs.Reader.TryRead(out var action))
            {
                if (round.Apply(LocalId, action) is { } reason)
                    Updated?.Invoke(new ProtocolError(ProtocolErrorCode.ActionRejected, reason, action.CommandId));
            }
            Publish();
            if (round.Result is { } result)
                return result;
        }
    }

    private void Publish() => Updated?.Invoke(new StateSnapshot(++_sequence, round.Snapshot()));

    public ValueTask DisposeAsync()
    {
        _inputs.Writer.TryComplete();
        return ValueTask.CompletedTask;
    }
}
