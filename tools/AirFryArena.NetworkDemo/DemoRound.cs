using AirFryArena.Network.Protocol;
using AirFryArena.Network.Sessions;

namespace AirFryArena.NetworkDemo;

// Временные правила для проверки сети до подключения Core.
internal sealed class DemoRound(int seconds) : IHostedRound
{
    private static readonly string[] Orders = ["Курица", "Картофель", "Брокколи"];
    private TimeSpan _remaining = TimeSpan.FromSeconds(seconds);
    private PlayerState _host = null!;
    private PlayerState _guest = null!;
    public MatchFinished? Result { get; private set; }

    public void Start(Guid hostId, Guid guestId)
    {
        _host = new PlayerState(hostId, 0, Orders[0]);
        _guest = new PlayerState(guestId, 0, Orders[0]);
    }

    public void Advance(TimeSpan elapsed)
    {
        _remaining -= elapsed;
        if (_remaining > TimeSpan.Zero)
            return;

        _remaining = TimeSpan.Zero;
        var draw = _host.Score == _guest.Score;
        var winner = _host.Score > _guest.Score ? _host : _guest;
        Result = new MatchFinished(draw ? null : winner.PlayerId, draw,
            new() { [_host.PlayerId] = _host.Score, [_guest.PlayerId] = _guest.Score });
    }

    public string? Apply(Guid playerId, PlayerAction command)
    {
        ref var player = ref (playerId == _host.PlayerId ? ref _host : ref _guest);
        if (command.Action != PlayerActionKind.AddIngredient || command.Ingredient is not { } ingredient)
            return "В демораунде можно только выбрать продукт.";
        if (Orders[(int)ingredient] != player.Order)
            return $"Нужен другой продукт. Заказ: {player.Order}.";

        var score = player.Score + 1;
        player = player with { Score = score, Order = Orders[score % Orders.Length] };
        return null;
    }

    public RoundState Snapshot() => new((int)Math.Ceiling(_remaining.TotalMilliseconds), _host, _guest);
}
