using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Energize.Models;

namespace Energize.Services.NutritionSources;

public sealed class OpenFoodFactsService
{
    private const string SearchUrl = "https://search.openfoodfacts.org/search";
    private static readonly HttpClient Client = CreateClient();
    public async Task<IReadOnlyList<FoodSearchResult>> SearchAsync(string query, CancellationToken cancellationToken)
    {
        var tokens = SearchText.Tokenize(query);
        var candidates = new Dictionary<string, OffSearchHit>(StringComparer.Ordinal);
        var tokenHitKeys = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);

        static string KeyFor(OffSearchHit hit) =>
            !string.IsNullOrWhiteSpace(hit.Code)
                ? hit.Code!
                : $"{hit.ProductName}|{string.Join(",", hit.Brands ?? new List<string>())}";

        void AddHits(IEnumerable<OffSearchHit> hits, string? token = null)
        {
            foreach (var hit in hits)
            {
                var key = KeyFor(hit);
                candidates.TryAdd(key, hit);
                if (token is not null)
                {
                    if (!tokenHitKeys.TryGetValue(token, out var keys))
                    {
                        keys = new HashSet<string>(StringComparer.Ordinal);
                        tokenHitKeys[token] = keys;
                    }
                    keys.Add(key);
                }
            }
        }

        AddHits(await SearchProductsAsync(query, 20, cancellationToken));

        if (tokens.Count > 1)
        {
            var fallbackResults = await Task.WhenAll(tokens
                .Take(6)
                .Distinct(StringComparer.Ordinal)
                .Select(async token => (Token: token, Hits: await SearchProductsAsync(token, 200, cancellationToken))));
            foreach (var result in fallbackResults)
                AddHits(result.Hits, result.Token);

            var filtered = candidates.Values
                .Where(hit =>
                {
                    var key = KeyFor(hit);
                    var text = SearchText.Normalize(SearchableText(hit));
                    return tokens.All(token =>
                        text.Contains(token, StringComparison.Ordinal) ||
                        tokenHitKeys.TryGetValue(token, out var keys) && keys.Contains(key));
                })
                .ToList();
            if (filtered.Count > 0)
            {
                candidates.Clear();
                AddHits(filtered);
            }
        }

        return candidates.Values
            .Where(hit => !string.IsNullOrWhiteSpace(ProductTitle(hit)))
            .Select(hit =>
            {
                var title = ProductTitle(hit)!;
                var food = new Food
                {
                    Id = Guid.NewGuid().ToString(),
                    Title = title,
                    Origin = "OFF",
                    Ean = string.IsNullOrWhiteSpace(hit.Code) ? null : hit.Code,
                    ImageUrl = hit.ImageUrl,
                    ImageThumbnailUrl = hit.ImageThumbnailUrl
                };
                ApplyNutriments(food, hit.Nutriments);
                var brands = (hit.Brands ?? new List<string>())
                    .Select(CleanBrand)
                    .Where(brand => !string.IsNullOrWhiteSpace(brand))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(3)
                    .ToList();
                return new FoodSearchResult
                {
                    Food = food,
                    SourceLabel = "Open Food Facts",
                    Subtitle = brands.Count > 0 ? string.Join(", ", brands) : null
                };
            })
            .ToList();
    }

    private static async Task<List<OffSearchHit>> SearchProductsAsync(
        string query,
        int pageSize,
        CancellationToken cancellationToken)
    {
        const string fields = "code,product_name,product_name_en,product_name_fr,brands,nutriments,quantity,serving_size,serving_quantity,image_front_small_url,image_front_thumb_url";
        var uri = $"{SearchUrl}?q={Uri.EscapeDataString(query)}&page_size={pageSize}&fields={Uri.EscapeDataString(fields)}";
        using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"Open Food Facts returned HTTP {(int)response.StatusCode}.");

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<OffSearchResponse>(stream, BackupJson.Options, cancellationToken)
            ?? throw new InvalidOperationException("Open Food Facts returned an empty response.");
        return payload.Hits;
    }

    private static string? ProductTitle(OffSearchHit hit) =>
        !string.IsNullOrWhiteSpace(hit.ProductName) ? hit.ProductName :
        !string.IsNullOrWhiteSpace(hit.ProductNameEn) ? hit.ProductNameEn :
        !string.IsNullOrWhiteSpace(hit.ProductNameFr) ? hit.ProductNameFr : null;

    private static string SearchableText(OffSearchHit hit) =>
        string.Join(" ", new[]
        {
            ProductTitle(hit),
            hit.Quantity,
            string.Join(" ", hit.Brands ?? new List<string>())
        }.Where(value => !string.IsNullOrWhiteSpace(value)));

    private static string CleanBrand(string brand)
    {
        var value = brand.Trim();
        return value.Length > 3 && value[2] == ':' &&
               char.IsLetter(value[0]) && char.IsLetter(value[1])
            ? value[3..].Trim()
            : value;
    }
    public async Task<Food?> LookupBarcodeAsync(string barcode, CancellationToken cancellationToken)
    {
        var fields = "code,product_name,brands,nutriments,quantity,serving_size,serving_quantity,image_front_small_url,image_front_thumb_url";
        var uri = $"https://world.openfoodfacts.org/api/v2/product/{Uri.EscapeDataString(barcode)}.json?fields={Uri.EscapeDataString(fields)}";
        using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<OffProductResponse>(stream, BackupJson.Options, cancellationToken);
        if (payload?.Product is not null)
            return ToFood(payload.Product);

        // The v2 endpoint can report a missing product for a valid search hit; the legacy endpoint is a useful fallback.
        var legacyUri = $"https://world.openfoodfacts.org/api/v0/product/{Uri.EscapeDataString(barcode)}.json";
        using var legacyResponse = await Client.GetAsync(legacyUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!legacyResponse.IsSuccessStatusCode)
            return null;
        await using var legacyStream = await legacyResponse.Content.ReadAsStreamAsync(cancellationToken);
        var legacyPayload = await JsonSerializer.DeserializeAsync<OffProductResponse>(legacyStream, BackupJson.Options, cancellationToken);
        return legacyPayload?.Product is null ? null : ToFood(legacyPayload.Product);
    }


    public async Task<Food?> LookupByNameAsync(string query, CancellationToken cancellationToken)
    {
        var fields = "code,product_name,product_name_en,product_name_fr,brands,nutriments,image_front_small_url,image_front_thumb_url";
        var uri = $"https://world.openfoodfacts.org/cgi/search.pl?search_terms={Uri.EscapeDataString(query)}&search_simple=1&action=process&json=1&page_size=10&fields={Uri.EscapeDataString(fields)}";
        using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var payload = await JsonSerializer.DeserializeAsync<OffLegacySearchResponse>(stream, BackupJson.Options, cancellationToken);
        if (payload?.Products is null)
            return null;

        Food? first = null;
        foreach (var product in payload.Products)
        {
            var food = ToFood(product);
            if (food is null)
                continue;
            first ??= food;
            if (food.Calories is not null || food.Protein is not null || food.Carbs is not null || food.Fat is not null)
                return food;
        }
        return first;
    }

    private static Food? ToFood(OffProduct product)
    {
        var title = (product.ProductName ?? product.ProductNameEn ?? product.ProductNameFr)?.Trim();
        if (string.IsNullOrWhiteSpace(title))
            return null;

        var food = new Food
        {
            Id = Guid.NewGuid().ToString(),
            Title = title,
            Origin = "OFF",
            Ean = string.IsNullOrWhiteSpace(product.Code) ? null : product.Code,
            ImageUrl = product.ImageUrl,
            ImageThumbnailUrl = product.ImageThumbnailUrl
        };
        ApplyNutriments(food, product.Nutriments);
        return food;
    }

    private static void ApplyNutriments(Food food, OffNutriments? nutriments)
    {
        if (nutriments is null)
            return;

        var calories = nutriments.EnergyKcal100g;
        if (calories is null && nutriments.EnergyKj100g is double energyKj)
            calories = energyKj / 4.184;
        if (calories is null && nutriments.Energy100g is double energy100g)
            calories = energy100g / 4.184;
        if (calories is null && nutriments.EnergyKcal is double energyKcal)
            calories = energyKcal;
        if (calories is null && nutriments.EnergyKj is double energyKjServing)
            calories = energyKjServing / 4.184;

        double? sodium = nutriments.Sodium100g is double sodiumGrams
            ? sodiumGrams * 1000.0
            : nutriments.Salt100g is double saltGrams ? saltGrams / 2.5 * 1000.0 : null;

        food.Calories = calories;
        food.Protein = nutriments.Proteins100g;
        food.Carbs = nutriments.Carbohydrates100g;
        food.Fat = nutriments.Fat100g;
        food.SaturatedFat = nutriments.SaturatedFat100g;
        food.Fiber = nutriments.Fiber100g;
        food.Sugar = nutriments.Sugars100g;
        food.Sodium = sodium;
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(6) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Energize/1.0 (https://codeberg.org/epinez/Energize)");
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        return client;
    }

    private sealed class OffSearchResponse
    {
        [JsonPropertyName("hits")]
        public List<OffSearchHit> Hits { get; set; } = new();
    }

    private sealed class OffSearchHit
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("product_name")]
        public string? ProductName { get; set; }

        [JsonPropertyName("product_name_en")]
        public string? ProductNameEn { get; set; }

        [JsonPropertyName("product_name_fr")]
        public string? ProductNameFr { get; set; }

        [JsonPropertyName("brands")]
        public List<string>? Brands { get; set; }

        [JsonPropertyName("quantity")]
        public string? Quantity { get; set; }

        [JsonPropertyName("nutriments")]
        public OffNutriments? Nutriments { get; set; }

        [JsonPropertyName("image_front_small_url")]
        public string? ImageUrl { get; set; }

        [JsonPropertyName("image_front_thumb_url")]
        public string? ImageThumbnailUrl { get; set; }
    }

    private sealed class OffLegacySearchResponse
    {
        [JsonPropertyName("products")]
        public List<OffProduct>? Products { get; set; }
    }

    private sealed class OffProductResponse
    {
        [JsonPropertyName("product")]
        public OffProduct? Product { get; set; }
    }

    private sealed class OffProduct
    {
        [JsonPropertyName("code")]
        public string? Code { get; set; }

        [JsonPropertyName("product_name")]
        public string? ProductName { get; set; }

        [JsonPropertyName("product_name_en")]
        public string? ProductNameEn { get; set; }

        [JsonPropertyName("product_name_fr")]
        public string? ProductNameFr { get; set; }

        [JsonPropertyName("nutriments")]
        public OffNutriments? Nutriments { get; set; }

        [JsonPropertyName("image_front_small_url")]
        public string? ImageUrl { get; set; }

        [JsonPropertyName("image_front_thumb_url")]
        public string? ImageThumbnailUrl { get; set; }
    }

    private sealed class OffNutriments
    {
        [JsonPropertyName("energy-kcal_100g")] public double? EnergyKcal100g { get; set; }
        [JsonPropertyName("energy-kj_100g")] public double? EnergyKj100g { get; set; }
        [JsonPropertyName("energy_100g")] public double? Energy100g { get; set; }
        [JsonPropertyName("energy-kcal")] public double? EnergyKcal { get; set; }
        [JsonPropertyName("energy-kj")] public double? EnergyKj { get; set; }
        [JsonPropertyName("proteins_100g")] public double? Proteins100g { get; set; }
        [JsonPropertyName("carbohydrates_100g")] public double? Carbohydrates100g { get; set; }
        [JsonPropertyName("fat_100g")] public double? Fat100g { get; set; }
        [JsonPropertyName("saturated-fat_100g")] public double? SaturatedFat100g { get; set; }
        [JsonPropertyName("fiber_100g")] public double? Fiber100g { get; set; }
        [JsonPropertyName("sugars_100g")] public double? Sugars100g { get; set; }
        [JsonPropertyName("sodium_100g")] public double? Sodium100g { get; set; }
        [JsonPropertyName("salt_100g")] public double? Salt100g { get; set; }
    }
}
