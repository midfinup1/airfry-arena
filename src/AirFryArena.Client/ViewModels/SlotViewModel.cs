using ReactiveUI;

namespace AirFryArena.Client.ViewModels;

// Фиксированное место в корзине.
public class SlotViewModel(int index) : ViewModelBase
{
    private IngredientViewModel? _ingredient;
    private bool _isSelected;

    public int Index { get; } = index;
    public string Title => $"Место {Index + 1}";

    public IngredientViewModel? Ingredient
    {
        get => _ingredient;
        set
        {
            this.RaiseAndSetIfChanged(ref _ingredient, value);
            this.RaisePropertyChanged(nameof(IsEmpty));
        }
    }

    public bool IsEmpty => Ingredient == null;

    public bool IsSelected
    {
        get => _isSelected;
        set => this.RaiseAndSetIfChanged(ref _isSelected, value);
    }
}
