using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Models;

public sealed class QuickAddListItem
{
    public Food? Food { get; init; }
    public MealTemplate? Meal { get; init; }
    public bool HasResults { get; init; }
    public Button? AddButton { get; set; }

    public Visibility FoodVisibility => Food is null && Meal is null ? Visibility.Collapsed : Visibility.Visible;
    public Visibility ActionsVisibility => Food is null && Meal is null ? Visibility.Visible : Visibility.Collapsed;
    public Visibility NoResultsVisibility => HasResults ? Visibility.Collapsed : Visibility.Visible;
    public string Title => Food?.Title ?? Meal?.Title ?? string.Empty;
    public string MacroSummary => Meal is not null
        ? $"{Meal.ItemSummary} · {Meal.MacroSummary}"
        : Food?.MacroSummary ?? string.Empty;
}
