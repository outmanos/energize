using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private void PerformManualDrop()
    {
        if (_dragTrackedFood is not null && IsSameFoodMergeDrop())
        {
            MergeSameFoodServing(_dragTrackedFood, _dragTargetFood!, _dragCopy);
            return;
        }

        if (_dragQuickFood is not null && IsSameFoodMergeDrop())
        {
            MergeQuickFoodServing(_dragQuickFood, _dragTargetFood!);
            return;
        }

        if (_dragQuickFood is not null)
        {
            if (_dragTargetGroup is not null)
                AddFoodV2(_dragQuickFood, _dragTargetGroup, _dragTargetFood, _dragInsertBefore);
            else if (_dragOutside)
                AddFoodV2(_dragQuickFood);
            return;
        }

        if (_dragTrackedFood is null)
            return;

        if (_dragTargetGroup is not null)
        {
            var sourceGroup = FindGroupForFood(_dragTrackedFood.Id);
            if (sourceGroup?.Key == _dragTargetGroup.Key)
            {
                if (_dragCopy)
                    MoveOrCopyTrackedToGroupV2(_dragTrackedFood, _dragTargetGroup, _dragTargetFood, _dragInsertBefore, copy: true);
                else
                    ReorderTrackedInMeal(_dragTrackedFood, _dragTargetGroup, _dragInsertionIndex ?? _dragTargetGroup.Items.Count);
            }
            else if (_dragTargetGroup.Items.Count == 1 && !_dragTargetGroup.IsSaved)
            {
                TurnTrackedIntoMeal(_dragTrackedFood, _dragTargetGroup, _dragCopy);
            }
            else
            {
                MoveOrCopyTrackedToGroupV2(_dragTrackedFood, _dragTargetGroup, _dragTargetFood, _dragInsertBefore, _dragCopy);
            }
            return;
        }

        if (_dragOutside)
            MoveTrackedToStandaloneV2(_dragTrackedFood, _dragCopy);
    }



    private void MergeQuickFoodServing(Food source, FoodTracked target)
    {
        var amount = string.IsNullOrWhiteSpace(source.DefaultServingSize) ? 100 : 1;
        target.Amount += amount;
        AppServices.Database.UpsertTrackedFood(target);
        AppServices.NotifyDataChanged();
        ShowStatus($"{target.Title} increased to {target.AmountDisplay}.", InfoBarSeverity.Success);
    }
    private void MergeSameFoodServing(FoodTracked source, FoodTracked target, bool copy)
    {
        target.Amount += source.Amount;
        AppServices.Database.UpsertTrackedFood(target);
        if (!copy && source.Id != target.Id)
            AppServices.Database.DeleteTrackedFood(source.Id);
        AppServices.NotifyDataChanged();
        ShowStatus(copy
            ? $"Added {source.AmountDisplay} to {target.Title}."
            : $"{target.Title} increased to {target.AmountDisplay}.",
            InfoBarSeverity.Success);
    }
    private void ReorderTrackedInMeal(FoodTracked source, MealGroup group, int insertionIndex)
    {
        var ordered = group.Items.OrderBy(item => item.MealSortOrder ?? double.MaxValue)
            .ThenBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        var sourceIndex = ordered.FindIndex(item => item.Id == source.Id);
        if (sourceIndex < 0)
            return;

        ordered.RemoveAt(sourceIndex);
        var targetIndex = insertionIndex;
        if (sourceIndex < insertionIndex)
            targetIndex--;
        targetIndex = Math.Clamp(targetIndex, 0, ordered.Count);
        ordered.Insert(targetIndex, source);

        for (var i = 0; i < ordered.Count; i++)
        {
            ordered[i].MealSortOrder = i * 10.0;
            AppServices.Database.UpsertTrackedFood(ordered[i]);
        }
        AppServices.NotifyDataChanged();
    }

    private void TurnTrackedIntoMeal(FoodTracked source, MealGroup targetGroup, bool copy)
    {
        var instanceId = EnsureGroupInstanceV2(targetGroup);
        var targetItem = targetGroup.Items[0];
        targetItem.MealSortOrder = 0;
        AppServices.Database.UpsertTrackedFood(targetItem);

        var item = copy ? BackupJson.CloneTracked(source) : source;
        if (copy)
            item.Id = Guid.NewGuid().ToString();
        item.DateEaten = targetGroup.Timestamp;
        item.DateAdded = BackupJson.LocalDateTimeToUnixMs(DateTime.Now);
        item.MealGroupInstanceId = instanceId;
        item.MealGroupId = targetGroup.TemplateId;
        item.MealGroupTitle = targetGroup.Title;
        item.MealSortOrder = 10;
        AppServices.Database.UpsertTrackedFood(item);
        AppServices.NotifyDataChanged();
        ShowStatus(copy ? $"Copied {item.Title} into a new meal." : $"Moved {item.Title} into a new meal.", InfoBarSeverity.Success);
    }
}
