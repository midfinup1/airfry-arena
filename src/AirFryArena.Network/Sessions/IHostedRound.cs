using AirFryArena.Network.Protocol;

namespace AirFryArena.Network.Sessions;

// Адаптер Core. Все вызовы идут последовательно и только у ведущего.
public interface IHostedRound
{
    void Start(Guid hostId, Guid guestId);
    void Advance(TimeSpan elapsed);
    string? Apply(Guid playerId, PlayerAction command); // null при успехе, иначе причина отказа
    RoundState Snapshot();
    MatchFinished? Result { get; }
}
