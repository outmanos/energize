using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private List<FoodTracked> GetOrderedFoodsV2() => OrderTrackedForDisplay(_currentTracked);

    private void SelectRelativeV2(int direction)
    {
        var ordered = GetOrderedFoodsV2();
        if (ordered.Count == 0)
            return;

        var anchor = _selectionAnchorId ?? _selectedTrackedIds.FirstOrDefault();
        var currentIndex = anchor is null ? -1 : ordered.FindIndex(food => food.Id == anchor);
        var nextIndex = currentIndex < 0
            ? (direction > 0 ? 0 : ordered.Count - 1)
            : Math.Clamp(currentIndex + direction, 0, ordered.Count - 1);
        var next = ordered[nextIndex];
        SelectOnly(next);
        _selectionAnchorId = next.Id;
        var group = FindGroupForFood(next.Id);
        if (group is not null && (group.Items.Count > 1 || group.IsSaved))
            _activeMealKey = group.Key;
        UpdateSelectionVisualsV2();
        if (_trackedCards.TryGetValue(next.Id, out var card))
            card.StartBringIntoView();
    }

    private void JumpMealV2(int direction)
    {
        var groups = _mealGroups.Where(group => group.Items.Count > 1 || group.IsSaved).ToList();
        if (groups.Count == 0)
            return;

        var currentGroupIndex = groups.FindIndex(group => group.Key == _activeMealKey);
        if (currentGroupIndex < 0)
            currentGroupIndex = groups.FindIndex(group => group.Items.Any(item => _selectedTrackedIds.Contains(item.Id)));

        var nextIndex = currentGroupIndex < 0
            ? (direction > 0 ? 0 : groups.Count - 1)
            : Math.Clamp(currentGroupIndex + direction, 0, groups.Count - 1);
        var target = groups[nextIndex];
        SelectOnly(target.Items[0]);
        _selectionAnchorId = target.Items[0].Id;
        _activeMealKey = target.Key;
        UpdateSelectionVisualsV2();
        if (_trackedCards.TryGetValue(target.Items[0].Id, out var card))
            card.StartBringIntoView();
    }


    private void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        var selected = GetSelectedFoods();
        if (selected.Count == 0)
        {
            ShowStatus("Select one or more tracked foods to delete.", InfoBarSeverity.Informational);
            return;
        }
        RemoveTrackedBatchV2(selected);
    }
    private void DeleteSelectedV2()
    {
        var selected = GetSelectedFoods();
        if (selected.Count > 0)
            RemoveTrackedBatchV2(selected);
    }

    private void RemoveTrackedBatchV2(IReadOnlyList<FoodTracked> foods)
    {
        if (foods.Count == 0)
            return;

        _lastDeletedBatch = foods.Select(BackupJson.CloneTracked).ToList();
        foreach (var food in foods)
        {
            AppServices.Database.DeleteTrackedFood(food.Id);
            _selectedTrackedIds.Remove(food.Id);
        }

        _activeMealKey = null;
        AppServices.NotifyDataChanged();
        UndoButton.Visibility = Visibility.Visible;
        StatusInfoBar.Title = foods.Count == 1 ? "Food removed" : $"{foods.Count} foods removed";
        StatusInfoBar.Message = foods.Count == 1 ? $"{foods[0].Title} was removed from this day." : "Use Undo to restore them.";
        StatusInfoBar.Severity = InfoBarSeverity.Informational;
        StatusInfoBar.IsOpen = true;
        RestartStatusDismissTimer();
    }

    private void UndoV2()
    {
        if (_lastDeletedBatch.Count == 0)
            return;
        foreach (var food in _lastDeletedBatch)
            AppServices.Database.UpsertTrackedFood(food);
        _lastDeletedBatch.Clear();
        StatusInfoBar.IsOpen = false;
        AppServices.NotifyDataChanged();
    }
}
