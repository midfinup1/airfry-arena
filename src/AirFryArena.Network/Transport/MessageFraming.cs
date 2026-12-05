using System.Buffers.Binary;
using AirFryArena.Network.Protocol;

namespace AirFryArena.Network.Transport;

public static class MessageFraming
{
    public const int MaximumPayloadLength = 64 * 1024;
    private const int HeaderLength = sizeof(int);

    public static async ValueTask WriteAsync(
        Stream stream,
        ProtocolEnvelope envelope,
        CancellationToken cancellationToken = default)
    {
        var payload = MessageSerializer.Serialize(envelope);
        ValidateLength(payload.Length);
        var frame = new byte[HeaderLength + payload.Length];
        BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, HeaderLength), payload.Length);
        payload.CopyTo(frame.AsSpan(HeaderLength));
        await stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
    }

    public static async ValueTask<ProtocolEnvelope?> ReadAsync(
        Stream stream,
        CancellationToken cancellationToken = default)
    {
        var header = new byte[HeaderLength];
        var read = await stream.ReadAsync(header, cancellationToken).ConfigureAwait(false);
        if (read == 0)
            return null;

        try
        {
            if (read < HeaderLength)
                await stream.ReadExactlyAsync(header.AsMemory(read), cancellationToken).ConfigureAwait(false);

            var length = BinaryPrimitives.ReadInt32BigEndian(header);
            ValidateLength(length);
            var payload = new byte[length];
            await stream.ReadExactlyAsync(payload, cancellationToken).ConfigureAwait(false);
            return MessageSerializer.Deserialize(payload);
        }
        catch (EndOfStreamException exception)
        {
            throw new ProtocolException("Соединение прервано внутри сетевого сообщения.", exception);
        }
    }

    private static void ValidateLength(int length)
    {
        if (length <= 0 || length > MaximumPayloadLength)
            throw new ProtocolException($"Длина сообщения должна быть от 1 до {MaximumPayloadLength} байт.");
    }
}
