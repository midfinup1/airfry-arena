using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;
using AirFryArena.Network.Transport;

namespace AirFryArena.Client.Services;

// Сетевая партия через NetworkSession участника 5.
public sealed class NetworkGameSession : IGameSession
{
    private readonly NetworkSession _session;

    private NetworkGameSession(NetworkSession session)
    {
        _session = session;
        _session.Updated += message => Updated?.Invoke(message);
    }

    public bool IsHost => _session.IsHost;
    public string LocalName => IsHost ? _session.Players.HostName : _session.GuestName;
    public string OpponentName => IsHost ? _session.GuestName : _session.Players.HostName;
    public Guid LocalId => _session.LocalId;
    public Guid OpponentId => IsHost ? _session.Players.PlayerId : _session.Players.HostId;
    public bool IsNetwork => true;
    public event Action<ProtocolMessage>? Updated;

    // Ведущий: открывает порт, сообщает адрес и ждёт второго игрока.
    public static async Task<NetworkGameSession> HostAsync(int port, string name, IHostedRound round,
        Action<IPEndPoint> listening, CancellationToken token)
    {
        await using var listener = TcpMessageListener.Start(IPAddress.Any, port);
        listening(listener.LocalEndPoint);
        return new NetworkGameSession(await NetworkSession.HostAsync(listener, name, round, token));
    }

    public static async Task<NetworkGameSession> JoinAsync(string address, int port, string name,
        CancellationToken token) =>
        new(await NetworkSession.JoinAsync(address, port, name, token));

    // IPv4-адреса этого компьютера в локальной сети, чтобы второй игрок знал, куда подключаться.
    public static IReadOnlyList<string> LocalAddresses()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up
                    && adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .OrderByDescending(adapter => adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)
                .ThenByDescending(adapter => adapter.GetIPProperties().GatewayAddresses.Count > 0)
                .SelectMany(adapter => adapter.GetIPProperties().UnicastAddresses)
                .Select(info => info.Address)
                .Where(address => address.AddressFamily == AddressFamily.InterNetwork)
                .OrderBy(address => address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                .Select(address => address.ToString())
                .Distinct()
                .ToList();
        }
        catch (NetworkInformationException)
        {
            return [];
        }
    }

    public ValueTask SetReadyAsync(bool ready, CancellationToken token = default) =>
        _session.SetReadyAsync(ready, token);

    public ValueTask SubmitAsync(PlayerAction action, CancellationToken token = default) =>
        _session.SubmitAsync(action, token);

    public Task<MatchFinished> RunAsync(CancellationToken token = default) => _session.RunAsync(token);

    public ValueTask DisposeAsync() => _session.DisposeAsync();
}
