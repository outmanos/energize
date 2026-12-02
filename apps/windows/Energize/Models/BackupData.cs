using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Energize.Models;

public class BackupData
{
    [JsonPropertyName("customFood")]
    public List<Food>? CustomFood { get; set; }

    [JsonPropertyName("trackedFood")]
    public List<FoodTracked>? TrackedFood { get; set; }

    [JsonPropertyName("completedDays")]
    public JsonNode? CompletedDays { get; set; }

    [JsonPropertyName("appSettings")]
    public JsonNode? AppSettings { get; set; }

    [JsonPropertyName("bodyTargets")]
    public JsonNode? BodyTargets { get; set; }

    [JsonPropertyName("completedIntroductionVersion")]
    public int? CompletedIntroductionVersion { get; set; }

    /// <summary>App-specific reusable meal templates. Energize ignores this extension field.</summary>
    [JsonPropertyName("energizeLiteMeals")]
    public List<MealTemplate>? EnergizeMeals { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? AdditionalData { get; set; }
}

public static class BackupJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true
    };

    public static readonly JsonSerializerOptions CompactOptions = new(Options)
    {
        WriteIndented = false
    };

    public static string Serialize<T>(T value, bool indented = true)
    {
        return JsonSerializer.Serialize(value, indented ? Options : CompactOptions);
    }

    public static T? Deserialize<T>(string json)
    {
        return JsonSerializer.Deserialize<T>(json, Options);
    }

    public static Dictionary<string, double> ParseServingSizes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new Dictionary<string, double>();

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, double>>(json) ?? new Dictionary<string, double>();
        }
        catch
        {
            return new Dictionary<string, double>();
        }
    }

    public static string? SerializeServingSizes(IReadOnlyDictionary<string, double>? sizes)
    {
        if (sizes is null || sizes.Count == 0)
            return null;

        return JsonSerializer.Serialize(sizes);
    }

    public static FoodTracked CreateTracked(Food food, double amount, long dateEaten, string? selectedServingSize)
    {
        var node = JsonSerializer.SerializeToNode(food, Options) as JsonObject ?? new JsonObject();
        node["id"] = Guid.NewGuid().ToString();
        node["amount"] = amount;
        node["dateAdded"] = dateEaten;
        node["dateEaten"] = dateEaten;

        if (!string.IsNullOrWhiteSpace(selectedServingSize))
            node["selectedServingSize"] = selectedServingSize;
        else
            node.Remove("selectedServingSize");

        return node.Deserialize<FoodTracked>(Options) ?? throw new InvalidOperationException("Could not create tracked food snapshot.");
    }

    public static long LocalDateTimeToUnixMs(DateTime localDateTime)
    {
        return new DateTimeOffset(localDateTime).ToUnixTimeMilliseconds();
    }

    public static DateTime UnixMsToLocal(long ms)
    {
        return DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().DateTime;
    }

    public static FoodTracked CloneTracked(FoodTracked tracked)
    {
        return Deserialize<FoodTracked>(Serialize(tracked)) ?? new FoodTracked();
    }
}

public sealed class DayNutritionSummary
{
    public double Calories { get; set; }
    public double Protein { get; set; }
    public double Carbs { get; set; }
    public double Fat { get; set; }

    public static DayNutritionSummary From(IEnumerable<FoodTracked> foods)
    {
        var result = new DayNutritionSummary();
        foreach (var food in foods)
        {
            result.Calories += food.TotalCalories;
            result.Protein += food.TotalProtein;
            result.Carbs += food.TotalCarbs;
            result.Fat += food.TotalFat;
        }
        return result;
    }
}
