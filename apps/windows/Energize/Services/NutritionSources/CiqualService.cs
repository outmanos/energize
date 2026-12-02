using System.Text;
using System.Text.Json.Serialization;
using Energize.Models;

namespace Energize.Services.NutritionSources;

public sealed class FoodSearchResult
{
    public required Food Food { get; init; }
    public required string SourceLabel { get; init; }
    public string? Subtitle { get; init; }

    public string Title => Food.Title;
    public string MacroSummary => Food.MacroSummary;
    public string Source => Food.Origin;
}

public sealed class CiqualData
{
    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("source")]
    public string Source { get; set; } = string.Empty;

    [JsonPropertyName("license")]
    public string License { get; set; } = string.Empty;

    [JsonPropertyName("foods")]
    public List<CiqualFood> Foods { get; set; } = new();
}

public sealed class CiqualFood
{
    [JsonPropertyName("code")] public string Code { get; set; } = string.Empty;
    [JsonPropertyName("nameFr")] public string NameFr { get; set; } = string.Empty;
    [JsonPropertyName("nameEn")] public string NameEn { get; set; } = string.Empty;
    [JsonPropertyName("calories")] public double? Calories { get; set; }
    [JsonPropertyName("protein")] public double? Protein { get; set; }
    [JsonPropertyName("carbs")] public double? Carbs { get; set; }
    [JsonPropertyName("fat")] public double? Fat { get; set; }
    [JsonPropertyName("saturatedFat")] public double? SaturatedFat { get; set; }
    [JsonPropertyName("monounsaturatedFat")] public double? MonounsaturatedFat { get; set; }
    [JsonPropertyName("polyunsaturatedFat")] public double? PolyunsaturatedFat { get; set; }
    [JsonPropertyName("fiber")] public double? Fiber { get; set; }
    [JsonPropertyName("sugar")] public double? Sugar { get; set; }
    [JsonPropertyName("starch")] public double? Starch { get; set; }
    [JsonPropertyName("water")] public double? Water { get; set; }
    [JsonPropertyName("sodium")] public double? Sodium { get; set; }
    [JsonPropertyName("cholesterol")] public double? Cholesterol { get; set; }
    [JsonPropertyName("vitaminA")] public double? VitaminA { get; set; }
    [JsonPropertyName("vitaminB1")] public double? VitaminB1 { get; set; }
    [JsonPropertyName("vitaminB2")] public double? VitaminB2 { get; set; }
    [JsonPropertyName("vitaminB3")] public double? VitaminB3 { get; set; }
    [JsonPropertyName("vitaminB5")] public double? VitaminB5 { get; set; }
    [JsonPropertyName("vitaminB6")] public double? VitaminB6 { get; set; }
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
    [JsonPropertyName("iron")] public double? Iron { get; set; }
    [JsonPropertyName("iodine")] public double? Iodine { get; set; }
    [JsonPropertyName("selenium")] public double? Selenium { get; set; }
    [JsonPropertyName("zinc")] public double? Zinc { get; set; }
    [JsonPropertyName("copper")] public double? Copper { get; set; }
    [JsonPropertyName("manganese")] public double? Manganese { get; set; }
    [JsonPropertyName("alcohol")] public double? Alcohol { get; set; }
    [JsonPropertyName("caffeine")] public double? Caffeine { get; set; }
}

public sealed class CiqualService
{
    private static CiqualData? _data;
    private static readonly SemaphoreSlim LoadLock = new(1, 1);

    public async Task<IReadOnlyList<FoodSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken);
        var normalizedQuery = Normalize(query);
        if (normalizedQuery.Length == 0 || _data is null)
            return Array.Empty<FoodSearchResult>();

        var matches = _data.Foods
            .Where(f => SearchText.MatchesQuery(f.NameFr, query) ||
                        SearchText.MatchesQuery(f.NameEn, query))
            .OrderBy(f => Normalize(f.NameFr).StartsWith(normalizedQuery, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(f => f.NameFr, StringComparer.CurrentCultureIgnoreCase)
            .Take(40)
            .Select(ToSearchResult)
            .ToList();

        return matches;
    }

    private static FoodSearchResult ToSearchResult(CiqualFood source)
    {
        var title = string.IsNullOrWhiteSpace(source.NameFr) ? source.NameEn : source.NameFr;
        var subtitle = string.IsNullOrWhiteSpace(source.NameEn) || source.NameEn == source.NameFr
            ? "ANSES Ciqual"
            : source.NameEn;

        var food = new Food
        {
            Id = Guid.NewGuid().ToString(),
            Title = title,
            Origin = "CIQUAL",
            Calories = source.Calories,
            Protein = source.Protein,
            Carbs = source.Carbs,
            Fat = source.Fat,
            SaturatedFat = source.SaturatedFat,
            MonounsaturatedFat = source.MonounsaturatedFat,
            PolyunsaturatedFat = source.PolyunsaturatedFat,
            Fiber = source.Fiber,
            Sugar = source.Sugar,
            Starch = source.Starch,
            Water = source.Water,
            Sodium = source.Sodium,
            Cholesterol = source.Cholesterol,
            VitaminA = source.VitaminA / 1000.0,
            VitaminB1 = source.VitaminB1,
            VitaminB2 = source.VitaminB2,
            VitaminB3 = source.VitaminB3,
            VitaminB5 = source.VitaminB5,
            VitaminB6 = source.VitaminB6,
            VitaminB9 = source.VitaminB9,
            VitaminB12 = source.VitaminB12,
            VitaminC = source.VitaminC,
            VitaminD = source.VitaminD,
            VitaminE = source.VitaminE,
            VitaminK = source.VitaminK,
            Calcium = source.Calcium,
            Chloride = source.Chloride,
            Magnesium = source.Magnesium,
            Phosphorus = source.Phosphorus,
            Potassium = source.Potassium,
            Iron = source.Iron,
            Iodine = source.Iodine,
            Selenium = source.Selenium,
            Zinc = source.Zinc,
            Copper = source.Copper,
            Manganese = source.Manganese,
            Alcohol = source.Alcohol,
            Caffeine = source.Caffeine
        };

        return new FoodSearchResult
        {
            Food = food,
            SourceLabel = "Ciqual",
            Subtitle = subtitle
        };
    }

    private static async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_data is not null)
            return;

        await LoadLock.WaitAsync(cancellationToken);
        try
        {
            if (_data is not null)
                return;

            var path = Path.Combine(AppContext.BaseDirectory, "Seed", "ciqual-foods.json");
            if (!File.Exists(path))
                throw new FileNotFoundException("The bundled Ciqual data was not found.", path);

            var json = await File.ReadAllTextAsync(path, cancellationToken);
            _data = BackupJson.Deserialize<CiqualData>(json)
                ?? throw new InvalidOperationException("Could not read the bundled Ciqual data.");
        }
        finally
        {
            LoadLock.Release();
        }
    }

    private static string Normalize(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) !=
                System.Globalization.UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(c));
        }
        return builder.ToString();
    }
}
