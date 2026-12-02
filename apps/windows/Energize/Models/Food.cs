using System.Text.Json;
using System.Text.Json.Serialization;

namespace Energize.Models;

public class Food
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [JsonPropertyName("title")]
    public string Title { get; set; } = string.Empty;

    [JsonPropertyName("origin")]
    public string Origin { get; set; } = "CUSTOM";

    [JsonPropertyName("ean")]
    public string? Ean { get; set; }

    [JsonPropertyName("imageUrl")]
    public string? ImageUrl { get; set; }

    [JsonPropertyName("imageThumbnailUrl")]
    public string? ImageThumbnailUrl { get; set; }

    /// <summary>JSON-encoded map of serving name to grams/ml, exactly as Energize stores it.</summary>
    [JsonPropertyName("servingSizes")]
    public string? ServingSizes { get; set; }

    [JsonPropertyName("calories")] public double? Calories { get; set; }
    [JsonPropertyName("protein")] public double? Protein { get; set; }
    [JsonPropertyName("carbs")] public double? Carbs { get; set; }
    [JsonPropertyName("fat")] public double? Fat { get; set; }

    [JsonPropertyName("vitaminA")] public double? VitaminA { get; set; }
    [JsonPropertyName("vitaminB1")] public double? VitaminB1 { get; set; }
    [JsonPropertyName("vitaminB2")] public double? VitaminB2 { get; set; }
    [JsonPropertyName("vitaminB3")] public double? VitaminB3 { get; set; }
    [JsonPropertyName("vitaminB5")] public double? VitaminB5 { get; set; }
    [JsonPropertyName("vitaminB6")] public double? VitaminB6 { get; set; }
    [JsonPropertyName("vitaminB7")] public double? VitaminB7 { get; set; }
    [JsonPropertyName("vitaminB9")] public double? VitaminB9 { get; set; }
    [JsonPropertyName("vitaminB12")] public double? VitaminB12 { get; set; }
    [JsonPropertyName("vitaminC")] public double? VitaminC { get; set; }
    [JsonPropertyName("vitaminD")] public double? VitaminD { get; set; }
    [JsonPropertyName("vitaminE")] public double? VitaminE { get; set; }
    [JsonPropertyName("vitaminK")] public double? VitaminK { get; set; }

    [JsonPropertyName("calcium")] public double? Calcium { get; set; }
    [JsonPropertyName("chloride")] public double? Chloride { get; set; }
    [JsonPropertyName("magnesium")] public double? Magnesium { get; set; }
    [JsonPropertyName("phosphorus")] public double? Phosphorus { get; set; }
    [JsonPropertyName("potassium")] public double? Potassium { get; set; }
    [JsonPropertyName("sodium")] public double? Sodium { get; set; }

    [JsonPropertyName("chromium")] public double? Chromium { get; set; }
    [JsonPropertyName("iron")] public double? Iron { get; set; }
    [JsonPropertyName("fluorine")] public double? Fluorine { get; set; }
    [JsonPropertyName("iodine")] public double? Iodine { get; set; }
    [JsonPropertyName("copper")] public double? Copper { get; set; }
    [JsonPropertyName("manganese")] public double? Manganese { get; set; }
    [JsonPropertyName("molybdenum")] public double? Molybdenum { get; set; }
    [JsonPropertyName("selenium")] public double? Selenium { get; set; }
    [JsonPropertyName("zinc")] public double? Zinc { get; set; }

    [JsonPropertyName("monounsaturatedFat")] public double? MonounsaturatedFat { get; set; }
    [JsonPropertyName("polyunsaturatedFat")] public double? PolyunsaturatedFat { get; set; }
    [JsonPropertyName("omega3")] public double? Omega3 { get; set; }
    [JsonPropertyName("omega6")] public double? Omega6 { get; set; }
    [JsonPropertyName("saturatedFat")] public double? SaturatedFat { get; set; }
    [JsonPropertyName("transFat")] public double? TransFat { get; set; }
    [JsonPropertyName("cholesterol")] public double? Cholesterol { get; set; }

    [JsonPropertyName("fiber")] public double? Fiber { get; set; }
    [JsonPropertyName("sugar")] public double? Sugar { get; set; }
    [JsonPropertyName("sugarAlcohol")] public double? SugarAlcohol { get; set; }
    [JsonPropertyName("starch")] public double? Starch { get; set; }

    [JsonPropertyName("water")] public double? Water { get; set; }
    [JsonPropertyName("caffeine")] public double? Caffeine { get; set; }
    [JsonPropertyName("alcohol")] public double? Alcohol { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; set; }

    [JsonIgnore]
    public Dictionary<string, double> ParsedServingSizes => BackupJson.ParseServingSizes(ServingSizes);

    [JsonIgnore]
    public string MacroSummary
    {
        get
        {
            var parts = new List<string>();
            if (Calories.HasValue) parts.Add($"{Calories.Value:0.#} kcal");
            if (Protein.HasValue) parts.Add($"{Protein.Value:0.#} g P");
            if (Carbs.HasValue) parts.Add($"{Carbs.Value:0.#} g C");
            if (Fat.HasValue) parts.Add($"{Fat.Value:0.#} g F");
            return string.Join(" · ", parts);
        }
    }

    [JsonIgnore]
    public string ServingSummary
    {
        get
        {
            var sizes = ParsedServingSizes;
            return sizes.Count == 0
                ? "per 100 g/ml"
                : string.Join(" · ", sizes.Select(kv => $"{kv.Key} = {kv.Value:0.#} g"));
        }
    }

    public string? DefaultServingSize => ParsedServingSizes.Keys.FirstOrDefault();
    public override string ToString() => Title;

    public Food DeepClone()
    {
        return BackupJson.Deserialize<Food>(BackupJson.Serialize(this)) ?? new Food();
    }
}
