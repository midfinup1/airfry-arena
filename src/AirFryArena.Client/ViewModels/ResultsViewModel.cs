using AirFryArena.Network.Protocol;
using ReactiveUI;
using ReactiveUI.Primitives;

namespace AirFryArena.Client.ViewModels;

public class ResultsViewModel : ViewModelBase
{
    public ResultsViewModel(MainViewModel main, string playerName, string opponentName, Guid playerId,
        Guid opponentId, bool isNetwork, MatchFinished result)
    {
        PlayerName = playerName;
        OpponentName = opponentName;
        IsNetwork = isNetwork;
        Score = result.Scores.GetValueOrDefault(playerId);
        OpponentScore = result.Scores.GetValueOrDefault(opponentId);
        Title = !isNetwork ? "Тренировка завершена"
            : result.IsDraw ? "Ничья"
            : result.WinnerPlayerId == playerId ? "Победа!"
            : "Поражение";
        MenuCommand = ReactiveCommand.Create(() => main.ShowMenu());
    }

    public string Title { get; }
    public string PlayerName { get; }
    public string OpponentName { get; }
    public bool IsNetwork { get; }
    public int Score { get; }
    public int OpponentScore { get; }

    public ReactiveCommand<RxVoid, RxVoid> MenuCommand { get; }
}
