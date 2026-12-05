using System.Buffers.Binary;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Transport;

namespace AirFryArena.Network.Tests;

public sealed class ProtocolTests
{
    [Fact]
    public void HelloRoundTripPreservesNameAndEnvelope()
    {
        var original = ProtocolEnvelope.Create(new ClientHello("Эдуард"));
        var decoded = MessageSerializer.Deserialize(MessageSerializer.Serialize(original));

        Assert.Equal(original, decoded);
    }

    [Fact]
    public void UnsupportedVersionIsRejected()
    {
        var envelope = ProtocolEnvelope.Create(new Ping(Guid.NewGuid()));
        var json = System.Text.Encoding.UTF8.GetString(MessageSerializer.Serialize(envelope))
            .Replace("\"protocolVersion\":1", "\"protocolVersion\":99", StringComparison.Ordinal);

        Assert.Throws<ProtocolException>(() =>
            MessageSerializer.Deserialize(System.Text.Encoding.UTF8.GetBytes(json)));
    }

    [Fact]
    public async Task SplitReadsAndJoinedFramesAreHandled()
    {
        using var buffer = new MemoryStream();
        var first = ProtocolEnvelope.Create(new Ping(Guid.NewGuid()));
        var second = ProtocolEnvelope.Create(new Pong(Guid.NewGuid()));
        await MessageFraming.WriteAsync(buffer, first);
        await MessageFraming.WriteAsync(buffer, second);

        using var input = new FragmentedStream(buffer.ToArray());
        Assert.Equal(first, await MessageFraming.ReadAsync(input));
        Assert.Equal(second, await MessageFraming.ReadAsync(input));
        Assert.Null(await MessageFraming.ReadAsync(input));
    }

    [Fact]
    public async Task OversizedHeaderIsRejectedBeforePayloadRead()
    {
        var header = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(header, MessageFraming.MaximumPayloadLength + 1);
        using var input = new MemoryStream(header);

        await Assert.ThrowsAsync<ProtocolException>(async () => await MessageFraming.ReadAsync(input));
    }

    [Fact]
    public async Task InterruptedPayloadIsRejected()
    {
        using var buffer = new MemoryStream();
        await MessageFraming.WriteAsync(buffer, ProtocolEnvelope.Create(new Ping(Guid.NewGuid())));
        using var input = new MemoryStream(buffer.ToArray()[..^1]);

        await Assert.ThrowsAsync<ProtocolException>(async () => await MessageFraming.ReadAsync(input));
    }

    private sealed class FragmentedStream(byte[] data) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(
            Memory<byte> buffer,
            CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, 2)], cancellationToken);
    }
}
