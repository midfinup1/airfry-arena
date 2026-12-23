using AirFryArena.Network.Protocol;

namespace AirFryArena.Client.ViewModels;

public class ResultsViewModel : ViewModelBase
{
    private readonly MainViewModel _main;

    public ResultsViewModel(MainViewModel main, string playerName, string opponentName, Guid playerId,
        Guid opponentId, bool isNetwork, MatchFinished result)
    {
        PlayerName = playerName;
        OpponentName = opponentName;
        IsNetwork = isNetwork;
        Score = result.Scores.GetValueOrDefault(playerId);
        OpponentScore = result.Scores.GetValueOrDefault(opponentId);
        Won = isNetwork && !result.IsDraw && result.WinnerPlayerId == playerId;
        Title = !isNetwork ? "Тренировка завершена"
            : result.IsDraw ? "Ничья"
            : Won ? "Победа!"
            : "Поражение";
        _main = main;
    }

    public bool Won { get; }
    public string Title { get; }
    public string PlayerName { get; }
    public string OpponentName { get; }
    public bool IsNetwork { get; }
    public int Score { get; }
    public int OpponentScore { get; }

    public void Menu() => _main.ShowMenu();
    public void Again() => _main.StartPractice();
}
