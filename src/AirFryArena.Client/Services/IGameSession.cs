using AirFryArena.Network.Protocol;

namespace AirFryArena.Client.Services;

// Общий вид локальной и сетевой партии для интерфейса.
public interface IGameSession : IAsyncDisposable
{
    string LocalName { get; }
    string OpponentName { get; }
    Guid LocalId { get; }
    Guid OpponentId { get; }
    bool IsNetwork { get; }

    // Готовность соперника, снимки состояния и отказы. Вызывается в фоновом потоке.
    event Action<ProtocolMessage>? Updated;

    ValueTask SetReadyAsync(bool ready, CancellationToken token = default);
    ValueTask SubmitAsync(PlayerAction action, CancellationToken token = default);
    Task<MatchFinished> RunAsync(CancellationToken token = default);
}
