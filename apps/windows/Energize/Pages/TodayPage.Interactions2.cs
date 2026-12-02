using Energize.Controls;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private void ChangeAmountV2(FoodTracked food, int direction)
    {
        if (direction > 0)
        {
            if (!string.IsNullOrWhiteSpace(food.SelectedServingSize))
                food.Amount += 1;
            else
                food.Amount += 10;
        }
        else if (!DecreaseAmountV2(food))
        {
            return;
        }

        AppServices.Database.UpsertTrackedFood(food);
        AppServices.NotifyDataChanged();
    }

    private bool DecreaseAmountV2(FoodTracked food)
    {
        if (!string.IsNullOrWhiteSpace(food.SelectedServingSize))
        {
            if (food.Amount > 1.0001)
            {
                food.Amount -= 1;
                return true;
            }

            var sizes = food.ParsedServingSizes;
            if (sizes.TryGetValue(food.SelectedServingSize, out var currentWeight))
            {
                var smaller = sizes.Where(pair => pair.Value < currentWeight - 0.01)
                    .OrderByDescending(pair => pair.Value).FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(smaller.Key))
                {
                    food.SelectedServingSize = smaller.Key;
                    food.Amount = 1;
                    return true;
                }

                RemoveTrackedBatchV2(new[] { food });
                return false;
            }
        }

        food.Amount -= 10;
        if (food.Amount > 0)
            return true;

        RemoveTrackedBatchV2(new[] { food });
        return false;
    }

    private void FineTuneGramsV2(FoodTracked food, double delta)
    {
        var grams = food.CalculatedAmount + delta;
        if (grams <= 0)
        {
            RemoveTrackedBatchV2(new[] { food });
            return;
        }

        food.SelectedServingSize = null;
        food.Amount = Math.Round(grams, 1);
        AppServices.Database.UpsertTrackedFood(food);
        AppServices.NotifyDataChanged();
        ShowStatus($"{food.Title}: {food.Amount:0.#} g", InfoBarSeverity.Informational);
    }

    private async Task EditTrackedAmountV2Async(FoodTracked food)
    {
        var dialog = new TrackedFoodEditDialog(food) { XamlRoot = XamlRoot };
        await dialog.ShowThemedAsync();
        if (!dialog.WasConfirmed)
            return;

        food.Amount = dialog.ResultAmount;
        food.SelectedServingSize = dialog.ResultServingSize;
        AppServices.Database.UpsertTrackedFood(food);
        AppServices.NotifyDataChanged();
    }

    private async Task SetFoodsTimeV2Async(IReadOnlyList<FoodTracked> foods)
    {
        if (foods.Count == 0)
            return;

        var picker = new TimePicker
        {
            ClockIdentifier = "24HourClock",
            Time = BackupJson.UnixMsToLocal(foods[0].DateEaten).TimeOfDay
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = foods.Count == 1 ? "Set time" : $"Set time for {foods.Count} items",
            Content = picker,
            PrimaryButtonText = "Apply",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary)
            return;

        var dateMs = BackupJson.LocalDateTimeToUnixMs(_selectedDate.Date + picker.Time);
        foreach (var item in foods)
        {
            item.DateEaten = dateMs;
            AppServices.Database.UpsertTrackedFood(item);
        }
        AppServices.NotifyDataChanged();
    }

    private void MoveTrackedOrderV2(FoodTracked food, int direction)
    {
        var group = FindGroupForFood(food.Id);
        if (group is null)
            return;

        var ordered = group.Items.OrderBy(item => item.MealSortOrder ?? double.MaxValue)
            .ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        var index = ordered.FindIndex(item => item.Id == food.Id);
        var newIndex = index + direction;
        if (index < 0 || newIndex < 0 || newIndex >= ordered.Count)
            return;

        (ordered[index], ordered[newIndex]) = (ordered[newIndex], ordered[index]);
        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].MealSortOrder = i * 10.0;
            AppServices.Database.UpsertTrackedFood(ordered[i]);
        }
        AppServices.NotifyDataChanged();
    }
}
