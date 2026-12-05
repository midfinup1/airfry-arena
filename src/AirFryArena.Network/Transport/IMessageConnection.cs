using System.Net;
using AirFryArena.Network.Protocol;

namespace AirFryArena.Network.Transport;

public interface IMessageConnection : IAsyncDisposable
{
    EndPoint? RemoteEndPoint { get; }
    ValueTask<Guid> SendAsync(ProtocolMessage message, CancellationToken cancellationToken = default);
    // null означает штатный конец потока. Одновременно читает один обработчик.
    ValueTask<ProtocolEnvelope?> ReceiveAsync(CancellationToken cancellationToken = default);
}
