using Energize.Controls;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private async Task ChangeMealServingV2Async(MealGroup group, MealTemplate template)
    {
        var servingName = group.Items.Select(item => item.MealGroupServingName)
            .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
        var quantity = group.Items.Select(item => item.MealGroupServingQuantity)
            .FirstOrDefault(value => value.HasValue) ?? 1;
        var dialog = new MealServingDialog(template, servingName, quantity, "Update")
        {
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary)
            return;

        var scaledItems = template.CreateServingItems(dialog.ResultServingName, dialog.ResultQuantity)
            .OrderBy(item => item.MealSortOrder ?? double.MaxValue)
            .ToList();
        if (scaledItems.Count == 0)
            return;

        var existing = group.Items.ToList();
        var instanceId = group.InstanceId ?? Guid.NewGuid().ToString();
        if (existing.Count == scaledItems.Count)
        {
            for (var index = 0; index < scaledItems.Count; index++)
            {
                var tracked = scaledItems[index];
                tracked.Id = existing[index].Id;
                tracked.DateAdded = existing[index].DateAdded;
                tracked.DateEaten = existing[index].DateEaten;
                tracked.MealGroupInstanceId = instanceId;
                tracked.MealGroupId = template.Id;
                tracked.MealGroupTitle = template.Title;
                tracked.MealGroupServingName = dialog.ResultServingName;
                tracked.MealGroupServingQuantity = dialog.ResultQuantity;
                tracked.MealSortOrder = index * 10.0;
                AppServices.Database.UpsertTrackedFood(tracked);
            }
        }
        else
        {
            foreach (var item in existing)
                AppServices.Database.DeleteTrackedFood(item.Id);
            foreach (var (tracked, index) in scaledItems.Select((item, index) => (item, index)))
            {
                tracked.Id = Guid.NewGuid().ToString();
                tracked.DateAdded = group.Timestamp;
                tracked.DateEaten = group.Timestamp;
                tracked.MealGroupInstanceId = instanceId;
                tracked.MealGroupId = template.Id;
                tracked.MealGroupTitle = template.Title;
                tracked.MealGroupServingName = dialog.ResultServingName;
                tracked.MealGroupServingQuantity = dialog.ResultQuantity;
                tracked.MealSortOrder = index * 10.0;
                AppServices.Database.UpsertTrackedFood(tracked);
            }
        }

        AppServices.NotifyDataChanged();
        var servingText = string.IsNullOrWhiteSpace(dialog.ResultServingName)
            ? "whole meal"
            : $"{dialog.ResultQuantity:0.##} × {dialog.ResultServingName}";
        ShowStatus($"{template.Title} serving changed to {servingText}.", InfoBarSeverity.Success);
    }
}