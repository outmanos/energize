using Energize.Controls;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private void QuickFoodList_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
    {
        if (e.Items.FirstOrDefault() is not Food food)
            return;
        e.Data.SetText(QuickAddDragPrefix + food.Id);
        e.Data.RequestedOperation = DataPackageOperation.Copy;
        e.Data.Properties.Title = food.Title;
    }

    private void Card_DragStartingV2(UIElement sender, DragStartingEventArgs args)
    {
        if (sender is not TrackedFoodCard card)
            return;
        args.Data.SetText(TrackedDragPrefixV2 + card.Food.Id);
        args.Data.RequestedOperation = DataPackageOperation.Move | DataPackageOperation.Copy;
        args.Data.Properties.Title = card.Food.Title;
    }

    private void MealGroup_DragOverV2(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy | DataPackageOperation.Move;
        e.Handled = true;
        if (e.DragUIOverride is not null)
        {
            e.DragUIOverride.Caption = "Add to this meal";
            e.DragUIOverride.IsCaptionVisible = true;
        }
    }

    private async Task MealGroup_DropV2Async(DragEventArgs e, MealGroup group)
    {
        e.Handled = true;
        await HandleDropV2Async(e, group, null, false);
    }

    private void Card_DragOverV2(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy | DataPackageOperation.Move;
        e.Handled = true;
        if (e.DragUIOverride is not null)
        {
            e.DragUIOverride.Caption = "Place in meal";
            e.DragUIOverride.IsCaptionVisible = true;
        }
    }

    private async Task Card_DropV2Async(DragEventArgs e, TrackedFoodCard card, MealGroup group)
    {
        e.Handled = true;
        var insertBefore = e.GetPosition(card).Y < card.ActualHeight / 2;
        await HandleDropV2Async(e, group, card.Food, insertBefore);
    }

    private async Task HandleDropV2Async(DragEventArgs e, MealGroup? targetGroup, FoodTracked? targetFood, bool insertBefore)
    {
        if (!e.DataView.Contains(StandardDataFormats.Text))
            return;

        var text = await e.DataView.GetTextAsync();
        if (text.StartsWith(QuickAddDragPrefix, StringComparison.Ordinal))
        {
            var food = _allFoods.FirstOrDefault(f => f.Id == text[QuickAddDragPrefix.Length..]);
            if (food is not null)
                AddFoodV2(food, targetGroup, targetFood, insertBefore);
            return;
        }

        if (!text.StartsWith(TrackedDragPrefixV2, StringComparison.Ordinal))
            return;

        var tracked = _currentTracked.FirstOrDefault(f => f.Id == text[TrackedDragPrefixV2.Length..]);
        if (tracked is null)
            return;

        var copy = e.Modifiers.HasFlag(VirtualKeyModifiers.Control);
        if (targetGroup is null)
            MoveTrackedToStandaloneV2(tracked, copy);
        else
            MoveOrCopyTrackedToGroupV2(tracked, targetGroup, targetFood, insertBefore, copy);
    }

    private void MoveOrCopyTrackedToGroupV2(FoodTracked source, MealGroup targetGroup, FoodTracked? targetFood, bool insertBefore, bool copy)
    {
        var instanceId = EnsureGroupInstanceV2(targetGroup);
        var item = copy ? BackupJson.CloneTracked(source) : source;
        if (copy)
            item.Id = Guid.NewGuid().ToString();
        item.DateEaten = targetGroup.Timestamp;
        item.DateAdded = BackupJson.LocalDateTimeToUnixMs(DateTime.Now);
        item.MealGroupInstanceId = instanceId;
        item.MealGroupId = targetGroup.TemplateId;
        item.MealGroupTitle = targetGroup.Title;
        item.MealSortOrder = NextSortOrderV2(targetGroup.Items, targetFood, insertBefore);
        AppServices.Database.UpsertTrackedFood(item);
        _activeMealKey = "instance:" + instanceId;
        AppServices.NotifyDataChanged();
    }

    private void MoveTrackedToActiveMealV2(FoodTracked source)
    {
        var target = GetActiveMealGroup();
        if (target is null)
        {
            ShowStatus("Select a meal target first.", InfoBarSeverity.Informational);
            return;
        }
        MoveOrCopyTrackedToGroupV2(source, target, null, false, copy: false);
    }

    private void MoveTrackedToStandaloneV2(FoodTracked source, bool copy)
    {
        var item = copy ? BackupJson.CloneTracked(source) : source;
        if (copy)
            item.Id = Guid.NewGuid().ToString();
        item.DateEaten = BackupJson.LocalDateTimeToUnixMs(_selectedDate.Date + DateTime.Now.TimeOfDay);
        item.DateAdded = BackupJson.LocalDateTimeToUnixMs(DateTime.Now);
        item.MealGroupId = null;
        item.MealGroupTitle = null;
        item.MealGroupInstanceId = null;
        item.MealSortOrder = null;
        AppServices.Database.UpsertTrackedFood(item);
        AppServices.NotifyDataChanged();
    }
}
