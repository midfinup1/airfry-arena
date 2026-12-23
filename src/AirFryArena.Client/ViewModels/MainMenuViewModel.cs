namespace AirFryArena.Client.ViewModels;

public class MainMenuViewModel(MainViewModel main, string? notice = null) : ViewModelBase
{
    private string _playerName = main.PlayerName;

    private bool _rulesOpen;
    public bool RulesOpen
    {
        get => _rulesOpen;
        set { if (Set(ref _rulesOpen, value)) main.Music.Suspended = value; }
    }
    public void ShowRules()
    {
        RulesOpen = true;
    }
    public void HideRules() => RulesOpen = false;

    public string PlayerName
    {
        get => _playerName;
        set
        {
            if (Set(ref _playerName, value))
                Changed(nameof(ValidName));
        }
    }

    public bool ValidName => !string.IsNullOrWhiteSpace(PlayerName) && PlayerName.Trim().Length <= 32
        && !PlayerName.Any(char.IsControl);
    public string? Notice => notice;
    public bool HasNotice => !string.IsNullOrEmpty(Notice);

    public void Practice()
    {
        if (!ValidName) return;
        main.PlayerName = PlayerName.Trim();
        main.StartPractice();
    }

    public void Host() => Connect(true);
    public void Join() => Connect(false);

    private void Connect(bool host)
    {
        if (!ValidName) return;
        main.PlayerName = PlayerName.Trim();
        main.ShowConnect(host);
    }
}
