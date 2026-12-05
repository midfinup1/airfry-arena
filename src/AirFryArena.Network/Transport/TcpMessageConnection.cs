using System.Net;
using System.Net.Sockets;
using AirFryArena.Network.Protocol;

namespace AirFryArena.Network.Transport;

public sealed class TcpMessageConnection : IMessageConnection
{
    private readonly TcpClient _client;
    private readonly NetworkStream _stream;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly object _lifetimeGate = new();
    private int _activeSends;
    private int _disposed;
    private int _receiving;

    internal TcpMessageConnection(TcpClient client)
    {
        _client = client;
        _client.NoDelay = true;
        _stream = client.GetStream();
        RemoteEndPoint = client.Client.RemoteEndPoint;
    }

    public EndPoint? RemoteEndPoint { get; }

    public static async ValueTask<TcpMessageConnection> ConnectAsync(
        string host, int port, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);
        var client = new TcpClient();
        try
        {
            await client.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
            return new TcpMessageConnection(client);
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public async ValueTask<Guid> SendAsync(
        ProtocolMessage message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (_lifetimeGate)
        {
            ThrowIfDisposed();
            _activeSends++;
        }
        var acquired = false;
        try
        {
            await _sendGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            acquired = true;
            ThrowIfDisposed();
            var envelope = ProtocolEnvelope.Create(message);
            await MessageFraming.WriteAsync(_stream, envelope, cancellationToken).ConfigureAwait(false);
            return envelope.MessageId;
        }
        catch (Exception exception) when (acquired
            && exception is IOException or OperationCanceledException)
        {
            // После обрыва записи границу кадра восстановить нельзя.
            await DisposeAsync().ConfigureAwait(false);
            throw;
        }
        finally
        {
            if (acquired)
                _sendGate.Release();
            lock (_lifetimeGate)
            {
                _activeSends--;
                if (_disposed != 0 && _activeSends == 0)
                    _sendGate.Dispose();
            }
        }
    }

    public async ValueTask<ProtocolEnvelope?> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        if (Interlocked.CompareExchange(ref _receiving, 1, 0) != 0)
            throw new InvalidOperationException("У соединения уже есть обработчик входящих сообщений.");
        try
        {
            var envelope = await MessageFraming.ReadAsync(_stream, cancellationToken).ConfigureAwait(false);
            if (envelope is null)
                await DisposeAsync().ConfigureAwait(false);
            return envelope;
        }
        catch
        {
            // После отмены посреди кадра чтение с его середины запрещено.
            await DisposeAsync().ConfigureAwait(false);
            throw;
        }
        finally
        {
            Volatile.Write(ref _receiving, 0);
        }
    }

    public ValueTask DisposeAsync()
    {
        lock (_lifetimeGate)
        {
            if (_disposed != 0)
                return ValueTask.CompletedTask;
            Volatile.Write(ref _disposed, 1);
            _client.Dispose();
            if (_activeSends == 0)
                _sendGate.Dispose();
        }
        return ValueTask.CompletedTask;
    }

    private void ThrowIfDisposed() =>
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
}
