using System.Text.Json.Serialization;

namespace Energize.Models;

public sealed class MealTemplate
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("items")]
    public List<FoodTracked> Items { get; set; } = new();

    /// <summary>Energize desktop extension: named whole-meal serving weights in grams.</summary>
    [JsonPropertyName("servingSizes")]
    public string? ServingSizes { get; set; }

    [JsonIgnore]
    public double TotalCalories => Items.Sum(item => item.TotalCalories);

    [JsonIgnore]
    public double TotalProtein => Items.Sum(item => item.TotalProtein);

    [JsonIgnore]
    public double TotalCarbs => Items.Sum(item => item.TotalCarbs);

    [JsonIgnore]
    public double TotalFat => Items.Sum(item => item.TotalFat);

    [JsonIgnore]
    public string MacroSummary =>
        $"{TotalCalories:0} kcal · {TotalProtein:0.#} g P · {TotalCarbs:0.#} g C · {TotalFat:0.#} g F";

    [JsonIgnore]
    public string ItemSummary => Items.Count == 1 ? "1 item" : $"{Items.Count} items";

    [JsonIgnore]
    public string IngredientSummary => string.Join(", ", Items.Select(item => item.Title));

    [JsonIgnore]
    public double TotalWeight => Items.Sum(item => item.CalculatedAmount);

    [JsonIgnore]
    public IReadOnlyDictionary<string, double> ParsedServingSizes =>
        Energize.Models.BackupJson.ParseServingSizes(ServingSizes);

    [JsonIgnore]
    public string? DefaultServingSize => ParsedServingSizes.Keys.FirstOrDefault();

    public List<FoodTracked> CreateServingItems(string? servingName, double quantity = 1)
    {
        var servings = ParsedServingSizes;
        var factor = 1.0;
        if (!string.IsNullOrWhiteSpace(servingName) && servings.TryGetValue(servingName, out var servingWeight))
        {
            var totalWeight = TotalWeight;
            if (totalWeight > 0 && servingWeight > 0)
                factor = servingWeight / totalWeight;
        }

        factor *= Math.Max(0, quantity);
        return Items.Select(item =>
        {
            var tracked = Energize.Models.BackupJson.CloneTracked(item);
            tracked.Amount = Math.Round(item.Amount * factor, 2);
            return tracked;
        }).ToList();
    }

    [JsonIgnore]
    public string ServingSummary
    {
        get
        {
            var servings = ParsedServingSizes;
            return servings.Count == 0
                ? $"{TotalWeight:0.#} g total"
                : string.Join(" · ", servings.Select(pair => $"{pair.Key} = {pair.Value:0.#} g"));
        }
    }
}
