using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private void CopyFoodsV2(IReadOnlyList<FoodTracked> foods, string description)
    {
        ClipboardService.CopyTrackedFoods(foods);
        ShowStatus($"Copied {foods.Count} {description}.", InfoBarSeverity.Success);
    }

    private async Task PasteTrackedFoodsV2Async()
    {
        var copiedFoods = await ClipboardService.TryReadTrackedFoodsAsync();
        if (copiedFoods is null || copiedFoods.Count == 0)
        {
            ShowStatus("Copy tracked foods first.", InfoBarSeverity.Informational);
            return;
        }

        var targetGroup = GetActiveMealGroup();
        if (targetGroup is null)
        {
            CopyFoodsToDateV2(copiedFoods, _selectedDate, showStatus: false);
            ShowStatus($"Pasted {copiedFoods.Count} foods into this day.", InfoBarSeverity.Success);
            return;
        }

        var instanceId = EnsureGroupInstanceV2(targetGroup);
        foreach (var food in copiedFoods)
        {
            var clone = BackupJson.CloneTracked(food);
            clone.Id = Guid.NewGuid().ToString();
            clone.DateAdded = BackupJson.LocalDateTimeToUnixMs(DateTime.Now);
            clone.DateEaten = targetGroup.Timestamp;
            clone.MealGroupInstanceId = instanceId;
            clone.MealGroupId = targetGroup.TemplateId;
            clone.MealGroupTitle = targetGroup.Title;
            clone.MealSortOrder = NextSortOrderV2(targetGroup.Items, null, false);
            AppServices.Database.UpsertTrackedFood(clone);
        }

        _activeMealKey = "instance:" + instanceId;
        AppServices.NotifyDataChanged();
        ShowStatus($"Pasted {copiedFoods.Count} foods into {targetGroup.Title ?? "the selected meal"}.", InfoBarSeverity.Success);
    }

    private void CopyFoodsToDateV2(IReadOnlyList<FoodTracked> foods, DateTime targetDate, bool showStatus = true)
    {
        var nowMs = BackupJson.LocalDateTimeToUnixMs(DateTime.Now);
        var copiedInstanceId = foods.Any(food => !string.IsNullOrWhiteSpace(food.MealGroupInstanceId))
            ? Guid.NewGuid().ToString() : null;
        foreach (var food in foods)
        {
            var clone = BackupJson.CloneTracked(food);
            clone.Id = Guid.NewGuid().ToString();
            clone.DateAdded = nowMs;
            var originalTime = BackupJson.UnixMsToLocal(food.DateEaten).TimeOfDay;
            clone.DateEaten = BackupJson.LocalDateTimeToUnixMs(targetDate.Date + originalTime);
            if (copiedInstanceId is not null)
                clone.MealGroupInstanceId = copiedInstanceId;
            AppServices.Database.UpsertTrackedFood(clone);
        }
        AppServices.NotifyDataChanged();
        if (showStatus)
            ShowStatus($"Copied {foods.Count} foods to {targetDate:dddd, d MMMM}.", InfoBarSeverity.Success);
    }

    private async Task CopyFoodsToDateDialogV2Async(IReadOnlyList<FoodTracked> foods)
    {
        var targetDate = await PickDateV2Async("Copy to date", "Copy");
        if (targetDate is not null)
            CopyFoodsToDateV2(foods, targetDate.Value);
    }

    private async Task MoveFoodsToDateDialogV2Async(IReadOnlyList<FoodTracked> foods)
    {
        var targetDate = await PickDateV2Async("Move to date", "Move");
        if (targetDate is null)
            return;
        var nowMs = BackupJson.LocalDateTimeToUnixMs(DateTime.Now);
        foreach (var food in foods)
        {
            var originalTime = BackupJson.UnixMsToLocal(food.DateEaten).TimeOfDay;
            food.DateEaten = BackupJson.LocalDateTimeToUnixMs(targetDate.Value.Date + originalTime);
            food.DateAdded = nowMs;
            AppServices.Database.UpsertTrackedFood(food);
        }
        AppServices.NotifyDataChanged();
    }

    private async Task<DateTime?> PickDateV2Async(string title, string action)
    {
        var picker = new CalendarDatePicker
        {
            Date = new DateTimeOffset(_selectedDate),
            PlaceholderText = "Choose a date"
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = picker,
            PrimaryButtonText = action,
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        return await dialog.ShowThemedAsync() == ContentDialogResult.Primary && picker.Date is DateTimeOffset date
            ? date.DateTime : null;
    }
}
