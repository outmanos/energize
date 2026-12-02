using System.Text.Json.Nodes;

namespace Energize.Models;

public sealed record MicroTargetDefinition(string Key, string Label, string Unit, string Group);

public static class MicroTargetCatalog
{
    public static IReadOnlyList<MicroTargetDefinition> All { get; } = new[]
    {
        new MicroTargetDefinition("vitaminATarget", "Vitamin A", "mg", "Vitamins"),
        new MicroTargetDefinition("vitaminB1Target", "Vitamin B1", "mg", "Vitamins"),
        new MicroTargetDefinition("vitaminB2Target", "Vitamin B2", "mg", "Vitamins"),
        new MicroTargetDefinition("vitaminB3Target", "Vitamin B3", "mg", "Vitamins"),
        new MicroTargetDefinition("vitaminB5Target", "Vitamin B5", "mg", "Vitamins"),
        new MicroTargetDefinition("vitaminB6Target", "Vitamin B6", "mg", "Vitamins"),
        new MicroTargetDefinition("vitaminB7Target", "Vitamin B7", "µg", "Vitamins"),
        new MicroTargetDefinition("vitaminB9Target", "Vitamin B9", "µg", "Vitamins"),
        new MicroTargetDefinition("vitaminB12Target", "Vitamin B12", "µg", "Vitamins"),
        new MicroTargetDefinition("vitaminCTarget", "Vitamin C", "mg", "Vitamins"),
        new MicroTargetDefinition("vitaminDTarget", "Vitamin D", "µg", "Vitamins"),
        new MicroTargetDefinition("vitaminETarget", "Vitamin E", "mg", "Vitamins"),
        new MicroTargetDefinition("vitaminKTarget", "Vitamin K", "µg", "Vitamins"),
        new MicroTargetDefinition("calciumTarget", "Calcium", "mg", "Minerals"),
        new MicroTargetDefinition("chlorideTarget", "Chloride", "mg", "Minerals"),
        new MicroTargetDefinition("magnesiumTarget", "Magnesium", "mg", "Minerals"),
        new MicroTargetDefinition("phosphorusTarget", "Phosphorus", "mg", "Minerals"),
        new MicroTargetDefinition("potassiumTarget", "Potassium", "mg", "Minerals"),
        new MicroTargetDefinition("sodiumTarget", "Sodium", "mg", "Minerals"),
        new MicroTargetDefinition("chromiumTarget", "Chromium", "µg", "Minerals"),
        new MicroTargetDefinition("ironTarget", "Iron", "mg", "Minerals"),
        new MicroTargetDefinition("fluorineTarget", "Fluorine", "mg", "Minerals"),
        new MicroTargetDefinition("iodineTarget", "Iodine", "µg", "Minerals"),
        new MicroTargetDefinition("copperTarget", "Copper", "mg", "Minerals"),
        new MicroTargetDefinition("manganeseTarget", "Manganese", "mg", "Minerals"),
        new MicroTargetDefinition("molybdenumTarget", "Molybdenum", "µg", "Minerals"),
        new MicroTargetDefinition("seleniumTarget", "Selenium", "µg", "Minerals"),
        new MicroTargetDefinition("zincTarget", "Zinc", "mg", "Minerals"),
        new MicroTargetDefinition("monounsaturatedFatTarget", "Monounsaturated fat", "g", "Fats and other"),
        new MicroTargetDefinition("polyunsaturatedFatTarget", "Polyunsaturated fat", "g", "Fats and other"),
        new MicroTargetDefinition("omega3Target", "Omega-3", "g", "Fats and other"),
        new MicroTargetDefinition("omega6Target", "Omega-6", "g", "Fats and other"),
        new MicroTargetDefinition("saturatedFatTarget", "Saturated fat", "g", "Fats and other"),
        new MicroTargetDefinition("transFatTarget", "Trans fat", "g", "Fats and other"),
        new MicroTargetDefinition("cholesterolTarget", "Cholesterol", "mg", "Fats and other"),
        new MicroTargetDefinition("fiberTarget", "Fiber", "g", "Fats and other"),
        new MicroTargetDefinition("sugarTarget", "Sugar", "g", "Fats and other"),
        new MicroTargetDefinition("sugarAlcoholTarget", "Sugar alcohol", "g", "Fats and other"),
        new MicroTargetDefinition("starchTarget", "Starch", "g", "Fats and other"),
        new MicroTargetDefinition("waterTarget", "Water", "ml", "Fats and other"),
        new MicroTargetDefinition("caffeineTarget", "Caffeine", "mg", "Fats and other"),
        new MicroTargetDefinition("alcoholTarget", "Alcohol", "g", "Fats and other")
    };
}

public sealed class NutritionProfile
{
    public int? Age { get; set; }
    public string Sex { get; set; } = "not_specified";
    public int? Weight { get; set; }
    public int? Height { get; set; }
    public double ActivityLevel { get; set; } = 1.4;
    public string WeightTarget { get; set; } = "maintaining";
    public double ProteinRatio { get; set; } = 20;
    public double CarbsRatio { get; set; } = 50;
    public double FatRatio { get; set; } = 30;
    public double CaloriesTarget { get; set; }
    public double ProteinTarget { get; set; }
    public double CarbsTarget { get; set; }
    public double FatTarget { get; set; }
    public Dictionary<string, double> MicroTargets { get; } = new(StringComparer.Ordinal);

    public static NutritionProfile Load(JsonNode? node)
    {
        var profile = new NutritionProfile();
        if (node is not JsonObject source)
            return profile;

        profile.Age = GetInt(source, "age");
        profile.Sex = GetString(source, "sex", profile.Sex);
        profile.Weight = GetInt(source, "weight");
        profile.Height = GetInt(source, "height");
        profile.ActivityLevel = GetDouble(source, "activityLevel", profile.ActivityLevel);
        profile.WeightTarget = GetString(source, "weightTarget", profile.WeightTarget);
        profile.ProteinRatio = GetDouble(source, "proteinRatio", profile.ProteinRatio);
        profile.CarbsRatio = GetDouble(source, "carbsRatio", profile.CarbsRatio);
        profile.FatRatio = GetDouble(source, "fatRatio", profile.FatRatio);
        profile.CaloriesTarget = GetDouble(source, "caloriesTarget", 0);
        profile.ProteinTarget = GetDouble(source, "proteinTarget", 0);
        profile.CarbsTarget = GetDouble(source, "carbsTarget", 0);
        profile.FatTarget = GetDouble(source, "fatTarget", 0);

        foreach (var definition in MicroTargetCatalog.All)
            profile.MicroTargets[definition.Key] = GetDouble(source, definition.Key, 0);

        return profile;
    }

    public JsonObject ToJson(JsonNode? existing)
    {
        var result = existing is JsonObject source
            ? (JsonObject)source.DeepClone()
            : new JsonObject();

        SetNullableInt(result, "age", Age);
        result["sex"] = Sex;
        SetNullableInt(result, "weight", Weight);
        SetNullableInt(result, "height", Height);
        result["activityLevel"] = ActivityLevel;
        result["weightTarget"] = WeightTarget;
        result["proteinRatio"] = ProteinRatio;
        result["carbsRatio"] = CarbsRatio;
        result["fatRatio"] = FatRatio;
        result["caloriesTarget"] = CaloriesTarget;
        result["proteinTarget"] = ProteinTarget;
        result["carbsTarget"] = CarbsTarget;
        result["fatTarget"] = FatTarget;

        foreach (var definition in MicroTargetCatalog.All)
            result[definition.Key] = MicroTargets.GetValueOrDefault(definition.Key);

        return result;
    }

    private static void SetNullableInt(JsonObject target, string key, int? value)
    {
        if (value is null)
            target.Remove(key);
        else
            target[key] = value.Value;
    }

    private static int? GetInt(JsonObject source, string key)
    {
        if (!source.TryGetPropertyValue(key, out var node) || node is null)
            return null;

        if (node is JsonValue value)
        {
            if (value.TryGetValue<int>(out var integer))
                return integer;
            if (value.TryGetValue<double>(out var number))
                return (int)Math.Round(number);
        }

        return null;
    }

    private static double GetDouble(JsonObject source, string key, double fallback)
    {
        if (!source.TryGetPropertyValue(key, out var node) || node is null)
            return fallback;

        if (node is JsonValue value)
        {
            if (value.TryGetValue<double>(out var number))
                return number;
            if (value.TryGetValue<int>(out var integer))
                return integer;
            if (value.TryGetValue<string>(out var text) &&
                double.TryParse(text, System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                return parsed;
        }

        return fallback;
    }

    private static string GetString(JsonObject source, string key, string fallback)
    {
        if (!source.TryGetPropertyValue(key, out var node) || node is null)
            return fallback;

        return node is JsonValue value && value.TryGetValue<string>(out var text)
            ? text
            : fallback;
    }
}
