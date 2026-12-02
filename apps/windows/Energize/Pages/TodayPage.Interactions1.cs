using Energize.Controls;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private bool IsTextInputFocusedV2()
    {
        var focused = FocusManager.GetFocusedElement(XamlRoot);
        return focused is TextBox or PasswordBox or ComboBox or NumberBox;
    }

    private void TrackedPane_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (IsInsideV2<TrackedFoodCard>(e.OriginalSource) || IsInsideV2<Button>(e.OriginalSource))
            return;
        ClearSelectionV2();
        e.Handled = true;
    }

    private static bool IsInsideV2<T>(object? source) where T : DependencyObject
    {
        var current = source as DependencyObject;
        while (current is not null)
        {
            if (current is T)
                return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private async void QuickAddFoodButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: QuickAddListItem item })
            await AddQuickAddResultAsync(item);
    }

    private void AddFoodV2(Food food, MealGroup? targetGroup = null, FoodTracked? targetFood = null, bool insertBefore = false)
    {
        var defaultServing = food.DefaultServingSize;
        var timestamp = targetGroup?.Timestamp ?? BackupJson.LocalDateTimeToUnixMs(_selectedDate.Date + DateTime.Now.TimeOfDay);
        var amount = defaultServing is null ? 100 : 1;
        var tracked = BackupJson.CreateTracked(food, amount, timestamp, defaultServing);
        AddTrackedDraftV2(tracked, targetGroup, targetFood, insertBefore);
    }

    private void AddTrackedDraftV2(FoodTracked tracked, MealGroup? targetGroup, FoodTracked? targetFood = null, bool insertBefore = false)
    {
        if (targetGroup is not null)
        {
            var instanceId = EnsureGroupInstanceV2(targetGroup);
            tracked.DateEaten = targetGroup.Timestamp;
            tracked.MealGroupInstanceId = instanceId;
            tracked.MealGroupId = targetGroup.TemplateId;
            tracked.MealGroupTitle = targetGroup.Title;
            tracked.MealSortOrder = NextSortOrderV2(targetGroup.Items, targetFood, insertBefore);
            _activeMealKey = "instance:" + instanceId;
        }

        AppServices.Database.UpsertTrackedFood(tracked);
        StatusInfoBar.IsOpen = false;
        AppServices.NotifyDataChanged();
        ShowStatus(targetGroup is null
            ? $"{tracked.Title} added as a new tracked item."
            : $"{tracked.Title} added to {targetGroup.Title ?? "the selected meal"}.", InfoBarSeverity.Success);
    }

    private string EnsureGroupInstanceV2(MealGroup group)
    {
        if (!string.IsNullOrWhiteSpace(group.InstanceId))
            return group.InstanceId;

        group.InstanceId = Guid.NewGuid().ToString();
        foreach (var item in group.Items)
        {
            item.MealGroupInstanceId = group.InstanceId;
            AppServices.Database.UpsertTrackedFood(item);
        }
        return group.InstanceId;
    }

    private static double NextSortOrderV2(IReadOnlyList<FoodTracked> items, FoodTracked? target, bool insertBefore)
    {
        var ordered = items.OrderBy(item => item.MealSortOrder ?? double.MaxValue)
            .ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (ordered.Count == 0 || target is null)
            return (ordered.LastOrDefault()?.MealSortOrder ?? (ordered.Count - 1) * 10.0) + 10.0;

        var index = ordered.IndexOf(target);
        if (index < 0)
            return (ordered.LastOrDefault()?.MealSortOrder ?? (ordered.Count - 1) * 10.0) + 10.0;

        var targetOrder = target.MealSortOrder ?? index * 10.0;
        if (insertBefore)
        {
            var previousOrder = index > 0
                ? ordered[index - 1].MealSortOrder ?? (index - 1) * 10.0
                : targetOrder - 20.0;
            return (previousOrder + targetOrder) / 2.0;
        }

        var nextOrder = index + 1 < ordered.Count
            ? ordered[index + 1].MealSortOrder ?? (index + 1) * 10.0
            : targetOrder + 20.0;
        return (targetOrder + nextOrder) / 2.0;
    }
}
