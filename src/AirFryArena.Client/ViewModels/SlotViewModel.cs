namespace AirFryArena.Client.ViewModels;

// Фиксированное место в корзине.
public class SlotViewModel(int index) : ViewModelBase
{
    private IngredientViewModel? _ingredient;
    private bool _isSelected;

    public int Index { get; } = index;
    public int Number => Index + 1;
    public string Title => $"Место {Index + 1}";

    public IngredientViewModel? Ingredient
    {
        get => _ingredient;
        set
        {
            if (!Set(ref _ingredient, value)) return;
            Changed(nameof(IsEmpty));
        }
    }

    public bool IsEmpty => Ingredient == null;

    public bool IsSelected
    {
        get => _isSelected;
        set => Set(ref _isSelected, value);
    }
}
