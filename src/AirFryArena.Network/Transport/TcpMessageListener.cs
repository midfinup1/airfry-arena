using System.Net;
using System.Net.Sockets;

namespace AirFryArena.Network.Transport;

public sealed class TcpMessageListener : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private int _disposed;

    private TcpMessageListener(TcpListener listener)
    {
        _listener = listener;
        LocalEndPoint = (IPEndPoint)listener.LocalEndpoint;
    }

    public IPEndPoint LocalEndPoint { get; }

    public static TcpMessageListener Start(IPAddress address, int port)
    {
        ArgumentNullException.ThrowIfNull(address);
        ArgumentOutOfRangeException.ThrowIfNegative(port);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);
        var listener = new TcpListener(address, port);
        try
        {
            listener.Start();
            return new TcpMessageListener(listener);
        }
        catch
        {
            listener.Stop();
            throw;
        }
    }

    public async ValueTask<TcpMessageConnection> AcceptAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        var client = await _listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return new TcpMessageConnection(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
            _listener.Stop();
        return ValueTask.CompletedTask;
    }
}
