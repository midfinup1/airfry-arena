using AirFryArena.Client.Game;
using AirFryArena.Network.Protocol;
using AirFryArena.Simulation;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace AirFryArena.Client.ViewModels;

// Продукт в корзине или на тарелке. Экземпляр живёт, пока продукт есть в состоянии игры.
public class IngredientViewModel(Guid id, IngredientKind kind) : ViewModelBase
{
    private IngredientDetails? _details;
    private bool _isSelected;

    public Guid Id { get; } = id;
    public IngredientKind Kind { get; } = kind;
    public string Name => IngredientNames.Of(Kind);
    private static readonly Dictionary<IngredientKind, Bitmap> Icons = Enum.GetValues<IngredientKind>()
        .ToDictionary(k => k, k =>
        {
            using var stream = AssetLoader.Open(new Uri($"avares://AirFryArena/Assets/{k}.png"));
            return new Bitmap(stream);
        });
    public static Bitmap IconFor(IngredientKind kind) => Icons[kind];
    public Bitmap Icon => IconFor(Kind);
    public bool Ready => Doneness >= Core.Models.Product.ReadyThreshold;
    public string CrustText => $"{Crust:P0}";
    public string BurnText => $"{Burn:P0}";
    public bool Danger => Burn >= Settings.OvercookedBurnThreshold;

    public int? Slot => _details?.Slot;
    public bool InBasket => Slot != null;
    public double Doneness => _details?.Doneness ?? 0;
    public double Crust => _details?.Crust ?? 0;
    public double Burn => _details?.Burn ?? 0;
    public bool Flipped => _details?.Flipped ?? false;

    private static readonly SimulationSettings Settings = SimulationSettings.CreateDefault();
    private static readonly ProductCookingCalculator Cooking = new(Settings);

    public string DonenessText => $"{Math.Floor(Doneness * 100):0}%";

    public string StateText => Cooking.DetermineStage(Doneness, Burn) switch
    {
        ProductStage.Ready => "Готово",
        ProductStage.Overcooked => "Пережарено",
        ProductStage.Burnt => "Сгорело",
        ProductStage.Cooking => "Готовится",
        _ => "Сырое"
    };

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }

    public void Update(IngredientDetails details)
    {
        if (details == _details)
            return;
        _details = details;
        Changed(string.Empty);
    }

    // Цвет меняется от сырого к готовому и к подгоревшему.
    public static Color ColorFor(IngredientKind kind, double doneness, double burn)
    {
        var (raw, cooked) = kind switch
        {
            IngredientKind.Chicken => (Color.FromRgb(0xF2, 0xC6, 0xB0), Color.FromRgb(0xD9, 0x96, 0x4B)),
            IngredientKind.Potato => (Color.FromRgb(0xF3, 0xE3, 0xA0), Color.FromRgb(0xE0, 0xA8, 0x3A)),
            _ => (Color.FromRgb(0x7C, 0xC8, 0x5A), Color.FromRgb(0x4A, 0x86, 0x30)),
        };
        var burnt = Color.FromRgb(0x3A, 0x2A, 0x1E);
        var color = Mix(raw, cooked, Math.Clamp(doneness, 0, 1));
        return Mix(color, burnt, Math.Clamp(burn, 0, 1));
    }

    private static Color Mix(Color from, Color to, double amount) => Color.FromRgb(
        (byte)(from.R + (to.R - from.R) * amount),
        (byte)(from.G + (to.G - from.G) * amount),
        (byte)(from.B + (to.B - from.B) * amount));
}
