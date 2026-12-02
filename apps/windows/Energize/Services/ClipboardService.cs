using System.Text.Json;
using System.Text.Json.Nodes;
using Energize.Models;
using Windows.ApplicationModel.DataTransfer;

namespace Energize.Services;

public static class ClipboardService
{
    private const string MarkerKey = "energizeClipboard";
    private const string FoodKind = "food";
    private const string TrackedFoodsKind = "trackedFoods";

    public static void CopyFood(Food food)
    {
        var envelope = new JsonObject
        {
            [MarkerKey] = FoodKind,
            ["payload"] = JsonSerializer.SerializeToNode(food, BackupJson.Options)
        };
        SetText(envelope.ToJsonString());
    }

    public static void CopyTrackedFoods(IEnumerable<FoodTracked> foods)
    {
        var envelope = new JsonObject
        {
            [MarkerKey] = TrackedFoodsKind,
            ["payload"] = JsonSerializer.SerializeToNode(foods.ToList(), BackupJson.Options)
        };
        SetText(envelope.ToJsonString());
    }

    public static async Task<Food?> TryReadFoodAsync()
    {
        var payload = await TryReadPayloadAsync(FoodKind);
        return payload?.Deserialize<Food>(BackupJson.Options);
    }

    public static async Task<List<FoodTracked>?> TryReadTrackedFoodsAsync()
    {
        var payload = await TryReadPayloadAsync(TrackedFoodsKind);
        return payload?.Deserialize<List<FoodTracked>>(BackupJson.Options);
    }

    private static async Task<JsonNode?> TryReadPayloadAsync(string expectedKind)
    {
        try
        {
            var view = Clipboard.GetContent();
            if (!view.Contains(StandardDataFormats.Text))
                return null;

            var text = await view.GetTextAsync();
            var envelope = JsonNode.Parse(text) as JsonObject;
            var kind = envelope?[MarkerKey]?.GetValue<string>();
            return string.Equals(kind, expectedKind, StringComparison.Ordinal)
                ? envelope?["payload"]
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static void SetText(string text)
    {
        var data = new DataPackage();
        data.SetText(text);
        Clipboard.SetContent(data);
        Clipboard.Flush();
    }
}
