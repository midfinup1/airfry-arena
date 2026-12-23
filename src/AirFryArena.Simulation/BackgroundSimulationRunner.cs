using System.Diagnostics;

namespace AirFryArena.Simulation;

/// <summary>
/// Запускает расчёт AirFryerSimulation в фоновом потоке, публикует неизменяемые снимки состояния
/// и гарантирует корректную остановку при завершении раунда или закрытии сессии.
/// </summary>
public sealed class BackgroundSimulationRunner : IAsyncDisposable
{
    private const double MaxSingleTickSeconds = 0.5;

    private readonly AirFryerSimulation _simulation;
    private readonly SimulationSettings _settings;
    private readonly TimeSpan _tickInterval;
    private readonly double _roundDurationSeconds;
    private readonly object _sync = new();
    private readonly object _lifecycleLock = new();

    private CancellationTokenSource? _cts;
    private Task? _runTask;
    private SimulationSnapshot _latestSnapshot;
    private long _sequence;
    private double _elapsedSeconds;
    private bool _isFinished;
    private bool _disposed;

    public BackgroundSimulationRunner(
        AirFryerSimulation simulation,
        SimulationSettings settings,
        TimeSpan? tickInterval = null,
        double? roundDurationSeconds = null)
    {
        ArgumentNullException.ThrowIfNull(simulation);
        ArgumentNullException.ThrowIfNull(settings);

        var interval = tickInterval ?? TimeSpan.FromSeconds(settings.DefaultTimeStepSeconds);
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(tickInterval),
                "Интервал обновления фонового расчёта должен быть положительным.");
        }

        var duration = roundDurationSeconds ?? settings.RoundDurationSeconds;
        if (!double.IsFinite(duration) || duration <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(roundDurationSeconds),
                "Длительность раунда должна быть конечным положительным числом.");
        }

        _simulation = simulation;
        _settings = settings;
        _tickInterval = interval;
        _roundDurationSeconds = duration;
        _latestSnapshot = CreateSnapshotUnsafe();
    }

    public event Action<SimulationSnapshot>? SnapshotUpdated;
    public event Action<SimulationSnapshot>? RoundCompleted;

    public bool IsRunning
    {
        get
        {
            lock (_lifecycleLock)
            {
                return _runTask is { IsCompleted: false };
            }
        }
    }

    public bool IsFinished
    {
        get
        {
            lock (_sync)
            {
                return _isFinished;
            }
        }
    }

    public SimulationSnapshot LatestSnapshot
    {
        get
        {
            lock (_sync)
            {
                return _latestSnapshot;
            }
        }
    }

    public void Start(CancellationToken externalToken = default)
    {
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            if (_runTask is { IsCompleted: false })
            {
                throw new InvalidOperationException("Фоновый расчёт уже запущен.");
            }

            lock (_sync)
            {
                if (_isFinished)
                {
                    throw new InvalidOperationException(
                        "Партия уже завершена. Для новой партии создайте новый экземпляр расчёта.");
                }
            }

            _cts?.Dispose();
            _cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
            var token = _cts.Token;
            _runTask = Task.Run(() => RunLoopAsync(token), CancellationToken.None);
        }
    }

    public void Execute(Action<AirFryerSimulation> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        SimulationSnapshot snapshot;
        lock (_sync)
        {
            action(_simulation);
            snapshot = CreateSnapshotUnsafe();
            _latestSnapshot = snapshot;
        }

        SnapshotUpdated?.Invoke(snapshot);
    }

    public TResult Execute<TResult>(Func<AirFryerSimulation, TResult> action)
    {
        ArgumentNullException.ThrowIfNull(action);

        TResult result;
        SimulationSnapshot snapshot;
        lock (_sync)
        {
            result = action(_simulation);
            snapshot = CreateSnapshotUnsafe();
            _latestSnapshot = snapshot;
        }

        SnapshotUpdated?.Invoke(snapshot);
        return result;
    }

    public async Task StopAsync()
    {
        Task? taskToAwait;
        CancellationTokenSource? ctsToCancel;

        lock (_lifecycleLock)
        {
            ctsToCancel = _cts;
            taskToAwait = _runTask;
        }

        if (ctsToCancel is not null)
        {
            await ctsToCancel.CancelAsync().ConfigureAwait(false);
        }

        if (taskToAwait is not null)
        {
            try
            {
                await taskToAwait.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        lock (_lifecycleLock)
        {
            if (ReferenceEquals(_cts, ctsToCancel))
            {
                _cts?.Dispose();
                _cts = null;
            }

            if (ReferenceEquals(_runTask, taskToAwait))
            {
                _runTask = null;
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        lock (_lifecycleLock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        await StopAsync().ConfigureAwait(false);
    }

    private async Task RunLoopAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(_tickInterval);
        var clock = Stopwatch.StartNew();
        var lastElapsed = TimeSpan.Zero;

        try
        {
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                var now = clock.Elapsed;
                var deltaSeconds = Math.Min((now - lastElapsed).TotalSeconds, MaxSingleTickSeconds);
                lastElapsed = now;

                if (deltaSeconds <= 0.0)
                {
                    continue;
                }

                SimulationSnapshot? snapshot = null;
                var completedNow = false;

                lock (_sync)
                {
                    if (_isFinished)
                    {
                        break;
                    }

                    var remaining = _roundDurationSeconds - _elapsedSeconds;
                    var stepTotal = Math.Min(deltaSeconds, remaining);
                    AdvanceSimulationUnsafe(stepTotal);

                    _elapsedSeconds += stepTotal;
                    if (_elapsedSeconds >= _roundDurationSeconds - 1e-9)
                    {
                        _elapsedSeconds = _roundDurationSeconds;
                        _isFinished = true;
                        completedNow = true;
                    }

                    snapshot = CreateSnapshotUnsafe();
                    _latestSnapshot = snapshot;
                }

                SnapshotUpdated?.Invoke(snapshot);

                if (completedNow)
                {
                    RoundCompleted?.Invoke(snapshot);
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void AdvanceSimulationUnsafe(double totalSeconds)
    {
        var maxSubStep = _settings.DefaultTimeStepSeconds > 0.0
            ? _settings.DefaultTimeStepSeconds
            : 0.1;

        var remaining = totalSeconds;
        while (remaining > 1e-12)
        {
            var step = Math.Min(remaining, maxSubStep);
            _simulation.Step(step);
            remaining -= step;
        }
    }

    private SimulationSnapshot CreateSnapshotUnsafe() => new(
        SequenceNumber: ++_sequence,
        ElapsedSeconds: _elapsedSeconds,
        RemainingSeconds: Math.Max(0.0, _roundDurationSeconds - _elapsedSeconds),
        IsFinished: _isFinished,
        Chamber: _simulation.ChamberState,
        ActiveBasketCount: _simulation.ActiveBasketCount,
        HeatingEfficiency: _simulation.CurrentHeatingEfficiency,
        Products: _simulation.GetVisualStates());
}