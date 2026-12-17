using ReactiveUI;
using ReactiveUI.Primitives;
using ReactiveUI.Primitives.Signals;

namespace AirFryArena.Client.ViewModels;

// Игровой экран. На первом этапе показывает демонстрационные значения.
public class GameViewModel : ViewModelBase
{
    private readonly ObservableAsPropertyHelper<string> _remainingText;
    private readonly ObservableAsPropertyHelper<string> _temperatureText;
    private TimeSpan _remaining = TimeSpan.FromMinutes(3);
    private double _targetTemperature = 180;
    private int _score;
    private string _order = "Курица и картофель";

    public GameViewModel(MainViewModel main)
    {
        PlayerName = main.PlayerName;

        _remainingText = this.WhenAnyValue(x => x.Remaining)
            .Select(time => time.ToString(@"m\:ss"))
            .ToProperty(this, x => x.RemainingText);
        _temperatureText = this.WhenAnyValue(x => x.TargetTemperature)
            .Select(value => $"{value:0} °C")
            .ToProperty(this, x => x.TemperatureText);
        Track(_remainingText);
        Track(_temperatureText);

        // Демонстрационный таймер: каждую секунду уменьшает время.
        Track(Signal.Every(TimeSpan.FromSeconds(1))
            .ObserveOn(RxSchedulers.MainThreadScheduler)
            .Subscribe(_ =>
            {
                if (Remaining > TimeSpan.Zero)
                    Remaining -= TimeSpan.FromSeconds(1);
            }));

        AddPointCommand = ReactiveCommand.Create(() => { Score += 10; });
        ExitCommand = ReactiveCommand.Create(() => main.ShowMenu());
    }

    public string PlayerName { get; }

    public TimeSpan Remaining
    {
        get => _remaining;
        set => this.RaiseAndSetIfChanged(ref _remaining, value);
    }

    public string RemainingText => _remainingText.Value;

    public double TargetTemperature
    {
        get => _targetTemperature;
        set => this.RaiseAndSetIfChanged(ref _targetTemperature, value);
    }

    public string TemperatureText => _temperatureText.Value;

    public int Score
    {
        get => _score;
        set => this.RaiseAndSetIfChanged(ref _score, value);
    }

    public string Order
    {
        get => _order;
        set => this.RaiseAndSetIfChanged(ref _order, value);
    }

    public ReactiveCommand<RxVoid, RxVoid> AddPointCommand { get; }
    public ReactiveCommand<RxVoid, RxVoid> ExitCommand { get; }
}
