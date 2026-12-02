using System.Globalization;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private const string QuickAddDragPrefix = "energize-food:";
    private const string TrackedDragPrefixV2 = "energize-tracked:";
    private List<MealTemplate> _mealTemplates = new();
    private List<MealGroup> _mealGroups = new();
    private readonly Dictionary<string, Border> _mealGroupBorders = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StackPanel> _mealGroupPanels = new(StringComparer.Ordinal);
    private readonly HashSet<string> _collapsedMealKeys = new(StringComparer.Ordinal);
    private string? _activeMealKey;
    private List<FoodTracked> _lastDeletedBatch = new();
    private Style? _defaultTodayButtonStyle;
    private Brush? _defaultTodayButtonBackground;
    private Brush? _defaultTodayButtonForeground;
    private Brush? _defaultTodayButtonBorderBrush;

    private sealed class MealGroup
    {
        public long Timestamp { get; set; }
        public string? InstanceId { get; set; }
        public string? TemplateId { get; set; }
        public string? Title { get; set; }
        public string? ServingName { get; set; }
        public double? ServingQuantity { get; set; }
        public List<FoodTracked> Items { get; } = new();

        public string Key => !string.IsNullOrWhiteSpace(InstanceId)
            ? "instance:" + InstanceId
            : "time:" + Timestamp.ToString(CultureInfo.InvariantCulture);

        public bool IsSaved => !string.IsNullOrWhiteSpace(TemplateId) || !string.IsNullOrWhiteSpace(Title);
        public bool IsChanged { get; set; }
        public string Time => BackupJson.UnixMsToLocal(Timestamp).ToString("HH:mm");

        public string DisplayName
        {
            get
            {
                var name = string.IsNullOrWhiteSpace(Title) ? "Meal" : Title;
                var serving = string.IsNullOrWhiteSpace(ServingName)
                    ? ServingQuantity is > 1 ? $"{ServingQuantity:0.##} × whole meal" : null
                    : ServingQuantity is > 1
                        ? $"{ServingQuantity:0.##} × {ServingName}"
                        : ServingName;
                if (serving is not null)
                {
                    var weight = Items.Sum(item => item.CalculatedAmount);
                    serving += $" ({weight:0.#} g)";
                }
                return serving is null ? $"{name} · {Time}" : $"{name} · {serving} · {Time}";
            }
        }

        public double TotalCalories => Items.Sum(item => item.TotalCalories);
    }

    private void InitializeTrackingEnhancements()
    {
        _defaultTodayButtonStyle = TodayButton.Style;
        _defaultTodayButtonBackground = TodayButton.Background;
        _defaultTodayButtonForeground = TodayButton.Foreground;
        _defaultTodayButtonBorderBrush = TodayButton.BorderBrush;
        InitializeManualDragHandlers();
    }


    private static List<FoodTracked> OrderTrackedForDisplay(IEnumerable<FoodTracked> foods)
    {
        var list = foods.ToList();
        var instanceStarts = list
            .Where(food => !string.IsNullOrWhiteSpace(food.MealGroupInstanceId))
            .GroupBy(food => food.MealGroupInstanceId!, StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group.Min(food => food.DateEaten),
                StringComparer.Ordinal);

        return list
            .OrderBy(food =>
                !string.IsNullOrWhiteSpace(food.MealGroupInstanceId) &&
                instanceStarts.TryGetValue(food.MealGroupInstanceId!, out var start)
                    ? start
                    : food.DateEaten)
            .ThenBy(food => food.MealGroupInstanceId ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(food => food.MealSortOrder ?? double.MaxValue)
            .ThenBy(food => food.DateEaten)
            .ThenBy(food => food.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private void RefreshTrackedV2()
    {
        TrackedListPanel.Children.Clear();
        _trackedCards.Clear();
        _mealGroupBorders.Clear();
        _mealGroupPanels.Clear();

        _mealGroups = AppServices.MealGroupingEnabled
            ? BuildMealGroupsV2(_currentTracked)
            : _currentTracked.Select(food => new MealGroup
            {
                Timestamp = food.DateEaten,
                InstanceId = food.MealGroupInstanceId,
                TemplateId = food.MealGroupId,
                Title = food.MealGroupTitle,
                Items = { food }
            }).ToList();

        foreach (var group in _mealGroups)
        {
            if (group.Items.Count == 1 && !group.IsSaved)
                TrackedListPanel.Children.Add(CreateTrackedCardV2(group.Items[0], group));
            else
                TrackedListPanel.Children.Add(CreateMealGroupV2(group));
        }

        if (_activeMealKey is not null && _mealGroups.All(group => group.Key != _activeMealKey))
            _activeMealKey = null;

        UpdateSelectionVisualsV2();
        EmptyStatePanel.Visibility = _currentTracked.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private List<MealGroup> BuildMealGroupsV2(IReadOnlyList<FoodTracked> ordered)
    {
        var groups = new List<MealGroup>();
        foreach (var food in ordered)
        {
            var current = groups.LastOrDefault();
            var sameInstance = current is not null &&
                               !string.IsNullOrWhiteSpace(food.MealGroupInstanceId) &&
                               string.Equals(current.InstanceId, food.MealGroupInstanceId, StringComparison.Ordinal);
            var implicitSameTime = current is not null &&
                                   string.IsNullOrWhiteSpace(food.MealGroupInstanceId) &&
                                   string.IsNullOrWhiteSpace(current.InstanceId) &&
                                   Math.Abs((food.DateEaten - current.Timestamp) / 60000.0) <= 2;

            if (sameInstance || implicitSameTime)
            {
                current!.Items.Add(food);
                continue;
            }

            groups.Add(new MealGroup
            {
                Timestamp = food.DateEaten,
                InstanceId = food.MealGroupInstanceId,
                TemplateId = food.MealGroupId,
                Title = food.MealGroupTitle,
                Items = { food }
            });
        }

        foreach (var group in groups)
        {
            group.Title ??= group.Items.Select(item => item.MealGroupTitle).FirstOrDefault(title => !string.IsNullOrWhiteSpace(title));
            group.TemplateId ??= group.Items.Select(item => item.MealGroupId).FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));
            if (string.IsNullOrWhiteSpace(group.Title) || string.IsNullOrWhiteSpace(group.TemplateId))
            {
                var matchingTemplate = FindMatchingMealTemplateV2(group.Items);
                if (matchingTemplate is not null)
                {
                    group.Title ??= matchingTemplate.Title;
                    group.TemplateId ??= matchingTemplate.Id;
                }
            }

            if (!string.IsNullOrWhiteSpace(group.TemplateId))
            {
                var sourceTemplate = _mealTemplates.FirstOrDefault(template => template.Id == group.TemplateId);
                if (sourceTemplate is not null)
                {
                    group.Title ??= sourceTemplate.Title;
                    group.IsChanged = !MealMatchesTemplateV2(sourceTemplate, group.Items);
                }
            }

            group.ServingName = group.Items.Select(item => item.MealGroupServingName)
                .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
            group.ServingQuantity = group.Items.Select(item => item.MealGroupServingQuantity)
                .FirstOrDefault(value => value.HasValue);
        }

        return groups;
    }

    private MealTemplate? FindMatchingMealTemplateV2(IEnumerable<FoodTracked> items)
    {
        var list = items.ToList();
        var templateId = list.Select(item => item.MealGroupId)
            .FirstOrDefault(id => !string.IsNullOrWhiteSpace(id));
        if (!string.IsNullOrWhiteSpace(templateId))
        {
            var direct = _mealTemplates.FirstOrDefault(template => template.Id == templateId);
            if (direct is not null && MealMatchesTemplateV2(direct, list))
                return direct;
        }

        return _mealTemplates.FirstOrDefault(template => MealMatchesTemplateV2(template, list));
    }

    private static bool MealMatchesTemplateV2(MealTemplate template, IEnumerable<FoodTracked> items)
    {
        var list = items.ToList();
        var servingName = list.Select(item => item.MealGroupServingName)
            .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
        var quantity = list.Select(item => item.MealGroupServingQuantity)
            .FirstOrDefault(value => value.HasValue) ?? 1;
        var expected = template.CreateServingItems(servingName, quantity);
        return string.Equals(
            MealSignatureV2(expected),
            MealSignatureV2(list),
            StringComparison.Ordinal);
    }

    private static string MealSignatureV2(IEnumerable<FoodTracked> items)
    {
        var keys = items.Select(item =>
                $"{item.Title.Trim().ToLowerInvariant()}|{item.Amount:0.###}|{item.SelectedServingSize?.ToLowerInvariant() ?? string.Empty}")
            .OrderBy(key => key, StringComparer.Ordinal);
        return string.Join("||", keys);
    }
}
