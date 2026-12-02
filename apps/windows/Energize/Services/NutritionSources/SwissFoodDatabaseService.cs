using System.Globalization;
using System.Text;
using Energize.Models;

namespace Energize.Services.NutritionSources;

public sealed class SwissFoodDatabaseService
{
    private static List<SwissRow>? _rows;
    private static readonly SemaphoreSlim LoadLock = new(1, 1);

    public async Task<IReadOnlyList<FoodSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        await EnsureLoadedAsync(cancellationToken);
        if (_rows is null)
            return Array.Empty<FoodSearchResult>();

        var normalizedQuery = Normalize(query);
        if (normalizedQuery.Length == 0)
            return Array.Empty<FoodSearchResult>();

        var matches = _rows
            .Where(row => row.SearchNames.Any(name => SearchText.MatchesQuery(name, query)))
            .OrderBy(row => Normalize(row.PrimaryName).StartsWith(normalizedQuery, StringComparison.Ordinal) ? 0 : 1)
            .ThenBy(row => row.PrimaryName, StringComparer.CurrentCultureIgnoreCase)
            .Take(40)
            .Select(ToSearchResult)
            .ToList();

        return matches;
    }

    private static FoodSearchResult ToSearchResult(SwissRow row)
    {
        var food = new Food
        {
            Id = Guid.NewGuid().ToString(),
            Title = row.PrimaryName,
            Origin = "SFCDB",
            Calories = row.GetDouble("Energy, kilocalories (kcal)"),
            Protein = row.GetDouble("Protein (g)"),
            Carbs = row.GetDouble("Carbohydrates, available (g)"),
            Fat = row.GetDouble("Fat, total (g)"),
            SaturatedFat = row.GetDouble("Fatty acids, saturated (g)"),
            MonounsaturatedFat = row.GetDouble("Fatty acids, monounsaturated (g)"),
            PolyunsaturatedFat = row.GetDouble("Fatty acids, polyunsaturated (g)"),
            Omega6 = row.GetDouble("Linoleic acid (g)"),
            Omega3 = row.GetDouble("Alpha-linolenic acid (g)"),
            Cholesterol = row.GetDouble("Cholesterol (mg)"),
            Sugar = row.GetDouble("Sugars (g)"),
            Starch = row.GetDouble("Starch (g)"),
            Fiber = row.GetDouble("Dietary fibres (g)"),
            Alcohol = row.GetDouble("Alcohol (g)"),
            Water = row.GetDouble("Water (g)"),
            VitaminA = row.GetDouble("Vitamin A activity, RAE (µg)") is double vitaminA ? vitaminA / 1000 : null,
            VitaminB1 = row.GetDouble("Vitamin B1 (thiamine) (mg)"),
            VitaminB2 = row.GetDouble("Vitamin B2 (riboflavin) (mg)"),
            VitaminB3 = row.GetDouble("Niacin (mg)"),
            VitaminB5 = row.GetDouble("Pantothenic acid (mg)"),
            VitaminB6 = row.GetDouble("Vitamin B6 (pyridoxine) (mg)"),
            VitaminB9 = row.GetDouble("Folate (µg)"),
            VitaminB12 = row.GetDouble("Vitamin B12 (cobalamin) (µg)"),
            VitaminC = row.GetDouble("Vitamin C (ascorbic acid) (mg)"),
            VitaminD = row.GetDouble("Vitamin D (calciferol) (µg)"),
            VitaminE = row.GetDouble("Vitamin E (α-tocopherol) (mg)"),
            Potassium = row.GetDouble("Potassium (K) (mg)"),
            Sodium = row.GetDouble("Sodium (Na) (mg)"),
            Chloride = row.GetDouble("Chloride (Cl) (mg)"),
            Calcium = row.GetDouble("Calcium (Ca) (mg)"),
            Magnesium = row.GetDouble("Magnesium (Mg) (mg)"),
            Phosphorus = row.GetDouble("Phosphorus (P) (mg)"),
            Iron = row.GetDouble("Iron (Fe) (mg)"),
            Iodine = row.GetDouble("Iodide (I) (µg)"),
            Zinc = row.GetDouble("Zinc (Zn) (mg)"),
            Selenium = row.GetDouble("Selenium (Se) (µg)")
        };

        return new FoodSearchResult
        {
            Food = food,
            SourceLabel = "Swiss DB",
            Subtitle = "Swiss Food Composition Database"
        };
    }

    private static async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_rows is not null)
            return;

        await LoadLock.WaitAsync(cancellationToken);
        try
        {
            if (_rows is not null)
                return;

            var path = Path.Combine(AppContext.BaseDirectory, "Seed", "sfcd.csv");
            if (!File.Exists(path))
                throw new FileNotFoundException("The bundled Swiss food database was not found.", path);

            var lines = await File.ReadAllLinesAsync(path, cancellationToken);
            if (lines.Length < 2)
                throw new InvalidOperationException("The bundled Swiss food database is empty.");

            var header = lines[0].Split('§');
            var headerIndex = header
                .Select((name, index) => (name, index))
                .ToDictionary(item => item.name, item => item.index, StringComparer.Ordinal);
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            var primaryNameColumn = language switch
            {
                "fr" => "Name_FR",
                "de" => "Name_DE",
                "it" => "Name_IT",
                _ => "Name_EN"
            };

            var rows = new List<SwissRow>(lines.Length - 1);
            foreach (var line in lines.Skip(1))
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var cells = line.Split('§');
                if (cells.Length != header.Length)
                    continue;

                rows.Add(new SwissRow(cells, header, headerIndex, primaryNameColumn));
            }

            _rows = rows;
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
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                builder.Append(char.ToLowerInvariant(c));
        }
        return builder.ToString();
    }

    private sealed class SwissRow
    {
        private readonly string[] _cells;
        private readonly Dictionary<string, int> _headerIndex;

        public SwissRow(string[] cells, string[] header, Dictionary<string, int> headerIndex, string primaryNameColumn)
        {
            _cells = cells;
            _headerIndex = headerIndex;
            PrimaryName = GetString(primaryNameColumn)
                ?? GetString("Name_EN")
                ?? GetString("Name_DE")
                ?? GetString("Name_IT")
                ?? GetString("Name_FR")
                ?? string.Empty;
            SearchNames = new[]
            {
                "Name_EN", "Synonyms_EN", "Name_DE", "Synonyms_DE",
                "Name_IT", "Synonyms_IT", "Name_FR", "Synonyms_FR"
            }
            .Select(GetString)
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => Normalize(value!))
            .ToList();
        }

        public string PrimaryName { get; }
        public IReadOnlyList<string> SearchNames { get; }

        public double? GetDouble(string column)
        {
            var value = GetString(column);
            if (string.IsNullOrWhiteSpace(value) || value == "-" || value.StartsWith('<') ||
                value.Equals("n.d.", StringComparison.OrdinalIgnoreCase) ||
                value.Equals("nd", StringComparison.OrdinalIgnoreCase))
                return null;

            return double.TryParse(value.Replace(',', '.'),
                NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
                ? parsed
                : null;
        }

        private string? GetString(string column)
        {
            return _headerIndex.TryGetValue(column, out var index) && index < _cells.Length
                ? _cells[index]
                : null;
        }
    }
}
