using System.Text.Json.Serialization;

namespace Energize.Models;

public class FoodTracked : Food
{
    [JsonPropertyName("amount")]
    public double Amount { get; set; }

    [JsonPropertyName("dateAdded")]
    public long DateAdded { get; set; }

    [JsonPropertyName("dateEaten")]
    public long DateEaten { get; set; }

    [JsonPropertyName("selectedServingSize")]
    public string? SelectedServingSize { get; set; }

    /// <summary>Energize desktop extension: identifies the saved-meal template used by this tracked group.</summary>
    [JsonPropertyName("energizeLiteMealId")]
    public string? MealGroupId { get; set; }

    /// <summary>Energize desktop extension: human-readable saved meal name for the group header.</summary>
    [JsonPropertyName("energizeLiteMealTitle")]
    public string? MealGroupTitle { get; set; }

    /// <summary>Energize desktop extension: stable identity for one logged meal group.</summary>
    [JsonPropertyName("energizeLiteMealInstanceId")]
    public string? MealGroupInstanceId { get; set; }

    /// <summary>Energize desktop extension: display order within a tracked meal group.</summary>
    [JsonPropertyName("energizeLiteSortOrder")]
    public double? MealSortOrder { get; set; }

    /// <summary>Energize desktop extension: named meal serving selected when this group was logged.</summary>
    [JsonPropertyName("energizeLiteMealServingName")]
    public string? MealGroupServingName { get; set; }

    /// <summary>Energize desktop extension: number of meal servings logged for this group.</summary>
    [JsonPropertyName("energizeLiteMealServingQuantity")]
    public double? MealGroupServingQuantity { get; set; }

    [JsonIgnore]
    public double CalculatedAmount
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SelectedServingSize))
            {
                var sizes = ParsedServingSizes;
                if (sizes.TryGetValue(SelectedServingSize, out var servingWeight))
                    return Amount * servingWeight;
            }

            return Amount;
        }
    }

    [JsonIgnore] public double TotalCalories => (Calories ?? 0) * CalculatedAmount / 100.0;
    [JsonIgnore] public double TotalProtein => (Protein ?? 0) * CalculatedAmount / 100.0;
    [JsonIgnore] public double TotalCarbs => (Carbs ?? 0) * CalculatedAmount / 100.0;
    [JsonIgnore] public double TotalFat => (Fat ?? 0) * CalculatedAmount / 100.0;

    [JsonIgnore]
    public string AmountDisplay
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SelectedServingSize))
            {
                var plural = Math.Abs(Amount - 1) < 0.0001 ? SelectedServingSize : SelectedServingSize + "s";
                return $"{Amount:0.##} {plural}";
            }

            return $"{Amount:0.#} g";
        }
    }

    [JsonIgnore]
    public string DetailLine =>
        $"{CalculatedAmount:0.#} g · {TotalCalories:0} kcal · {TotalProtein:0.#} g protein";

    [JsonIgnore]
    public string MacroLine =>
        $"P {TotalProtein:0.#} g · C {TotalCarbs:0.#} g · F {TotalFat:0.#} g";

    [JsonIgnore]
    public string CaloriesDisplay => $"{TotalCalories:0} kcal";

    [JsonIgnore]
    public string TimeDisplay =>
        DateTimeOffset.FromUnixTimeMilliseconds(DateEaten).ToLocalTime().ToString("HH:mm");
}
