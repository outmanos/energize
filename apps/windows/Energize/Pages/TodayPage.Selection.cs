using Energize.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private void Card_SelectionRequestedV2(object? sender, TrackedFoodSelectionEventArgs e)
    {
        if (sender is not TrackedFoodCard card)
            return;

        if (e.ContextMenu)
        {
            if (!_selectedTrackedIds.Contains(card.Food.Id))
                SelectOnly(card.Food);
            _selectionAnchorId = card.Food.Id;
            UpdateSelectionVisualsV2();
            return;
        }

        if (e.Shift)
            SelectRange(card.Food);
        else if (e.Control)
            ToggleSelection(card.Food);
        else
            SelectOnly(card.Food);

        _selectionAnchorId = card.Food.Id;
        var group = FindGroupForFood(card.Food.Id);
        if (group is not null && (group.Items.Count > 1 || group.IsSaved))
            _activeMealKey = group.Key;
        UpdateSelectionVisualsV2();
    }

    private void ActivateMealGroupV2(MealGroup group)
    {
        _activeMealKey = _activeMealKey == group.Key ? null : group.Key;
        _selectedTrackedIds.Clear();
        _selectionAnchorId = null;
        UpdateSelectionVisualsV2();
    }

    private MealGroup? GetActiveMealGroup() =>
        _activeMealKey is null ? null : _mealGroups.FirstOrDefault(group => group.Key == _activeMealKey);

    private MealGroup? FindGroupForFood(string foodId) =>
        _mealGroups.FirstOrDefault(group => group.Items.Any(item => item.Id == foodId));

    private void UpdateSelectionVisualsV2()
    {
        foreach (var (id, card) in _trackedCards)
            card.SetSelected(_selectedTrackedIds.Contains(id));

        SelectAllIcon.Glyph = _currentTracked.Count > 0 && _selectedTrackedIds.Count == _currentTracked.Count
            ? "\uE73E" : "\uE8B3";

        TrackedCountText.Text = _selectedTrackedIds.Count > 0
            ? $"{_currentTracked.Count} items · {_selectedTrackedIds.Count} selected"
            : (_currentTracked.Count == 1 ? "1 item" : $"{_currentTracked.Count} items");

        foreach (var (key, border) in _mealGroupBorders)
        {
            var active = key == _activeMealKey;
            border.Background = active
                ? new SolidColorBrush(Color.FromArgb(36, 0, 120, 212))
                : new SolidColorBrush(Color.FromArgb(18, 128, 128, 128));
            border.BorderBrush = active
                ? new SolidColorBrush(Color.FromArgb(255, 0, 120, 212))
                : new SolidColorBrush(Color.FromArgb(62, 128, 128, 128));
            border.BorderThickness = new Thickness(active ? 2 : 1);
        }

        var activeGroup = GetActiveMealGroup();
        if (activeGroup is null)
        {
            QuickAddTargetText.Visibility = Visibility.Collapsed;
        }
        else
        {
            QuickAddTargetText.Text = "Adding to " + activeGroup.DisplayName;
            QuickAddTargetText.Visibility = Visibility.Visible;
        }
    }

    private void ClearSelectionV2()
    {
        _selectedTrackedIds.Clear();
        _selectionAnchorId = null;
        _activeMealKey = null;
        UpdateSelectionVisualsV2();
    }

    private void UpdateTodayButtonHighlightV2()
    {
        var isToday = _selectedDate.Date == DateTime.Today;
        TodayButton.Style = _defaultTodayButtonStyle;
        TodayButton.Background = isToday
            ? new SolidColorBrush(Color.FromArgb(255, 0, 120, 212))
            : _defaultTodayButtonBackground;
        TodayButton.Foreground = isToday
            ? new SolidColorBrush(Color.FromArgb(255, 255, 255, 255))
            : _defaultTodayButtonForeground;
        TodayButton.BorderBrush = isToday
            ? new SolidColorBrush(Color.FromArgb(255, 0, 120, 212))
            : _defaultTodayButtonBorderBrush;
    }
}
