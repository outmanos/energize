using Energize.Controls;
using Energize.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private Food? _dragQuickFood;
    private FoodTracked? _dragTrackedFood;
    private UIElement? _dragPointerSource;
    private Action? _releasePointerCaptureAction;
    private Point _dragStartPoint;
    private bool _pointerDown;
    private bool _isManualDragging;
    private bool _dragCopy;
    private bool _dragOutside;
    private MealGroup? _dragTargetGroup;
    private FoodTracked? _dragTargetFood;
    private bool _dragInsertBefore;
    private int? _dragInsertionIndex;
    private Border? _dropMarker;
    private Border? _dragTooltip;
    private TextBlock? _dragTooltipText;
    private Border? _dragGhost;
    private StackPanel? _dragVisual;
    private DateTime _suppressQuickAddClickUntil;

    private void InitializeManualDragHandlers()
    {
    }

    private void QuickFoodItem_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(null).Properties.IsLeftButtonPressed || IsInsideV2<Button>(e.OriginalSource))
            return;
        if (sender is not FrameworkElement { Tag: Food food } source)
            return;

        _dragQuickFood = food;
        _dragTrackedFood = null;
        BeginPointerCandidate(e, source);
    }

    private void QuickFoodItem_PointerMoved(object sender, PointerRoutedEventArgs e) => ContinuePointerDrag(e);

    private void QuickFoodItem_PointerReleased(object sender, PointerRoutedEventArgs e) => CompletePointerDrag(e);

    private void QuickFoodItem_PointerCanceled(object sender, PointerRoutedEventArgs e) => EndManualDrag();

    private void QuickFoodItem_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (_isManualDragging)
            EndManualDrag();
    }

    private void Card_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(null).Properties.IsLeftButtonPressed || IsInsideV2<Button>(e.OriginalSource))
            return;
        if (sender is not TrackedFoodCard card)
            return;

        _dragQuickFood = null;
        _dragTrackedFood = card.Food;
        BeginPointerCandidate(e, card);
    }

    private void Card_PointerMoved(object sender, PointerRoutedEventArgs e) => ContinuePointerDrag(e);

    private void Card_PointerReleased(object sender, PointerRoutedEventArgs e) => CompletePointerDrag(e);

    private void Card_PointerCanceled(object sender, PointerRoutedEventArgs e) => EndManualDrag();

    private void Card_PointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        if (_isManualDragging)
            EndManualDrag();
    }

    private void BeginPointerCandidate(PointerRoutedEventArgs e, UIElement source)
    {
        _dragStartPoint = e.GetCurrentPoint(this).Position;
        _dragPointerSource = source;
        _releasePointerCaptureAction = () => source.ReleasePointerCapture(e.Pointer);
        _pointerDown = true;
        source.CapturePointer(e.Pointer);

    }

    private void ContinuePointerDrag(PointerRoutedEventArgs e)
    {
        if (!_pointerDown && !_isManualDragging)
            return;

        var pointer = e.GetCurrentPoint(this);
        if (!pointer.Properties.IsLeftButtonPressed)
        {
            CompletePointerDrag(e);
            return;
        }

        if (!_isManualDragging)
        {
            var dx = pointer.Position.X - _dragStartPoint.X;
            var dy = pointer.Position.Y - _dragStartPoint.Y;
            if (dx * dx + dy * dy < 64)
                return;
            _isManualDragging = true;
        }

        UpdateManualDragTarget(e);
        e.Handled = true;
    }

    private void CompletePointerDrag(PointerRoutedEventArgs e)
    {
        if (!_pointerDown && !_isManualDragging)
            return;

        if (_isManualDragging)
        {
            PerformManualDrop();
            _suppressQuickAddClickUntil = DateTime.UtcNow.AddMilliseconds(500);
            e.Handled = true;
        }
        else if (_dragQuickFood is not null && _dragPointerSource is FrameworkElement source)
        {
            var point = e.GetCurrentPoint(this).Position;
            if (ContainsPoint(GetBoundsRelativeToPage(source), point))
            {
                AddFoodV2(_dragQuickFood, GetActiveMealGroup());
                e.Handled = true;
            }
        }

        EndManualDrag();
    }
    private void UpdateManualDragTarget(PointerRoutedEventArgs e)
    {
        _dragCopy = e.KeyModifiers.HasFlag(VirtualKeyModifiers.Control);
        var pagePoint = e.GetCurrentPoint(this).Position;
        TrackedFoodCard? card = null;
        var cardBounds = default(Rect);
        foreach (var candidate in _trackedCards.Values)
        {
            var bounds = GetBoundsRelativeToPage(candidate);
            if (ContainsPoint(bounds, pagePoint))
            {
                card = candidate;
                cardBounds = bounds;
                break;
            }
        }

        _dragTargetGroup = null;
        _dragTargetFood = null;
        _dragInsertBefore = false;
        _dragInsertionIndex = null;
        _dragOutside = false;

        if (card is not null)
        {
            _dragTargetGroup = FindGroupForFood(card.Food.Id);
        }
        else
        {
            foreach (var pair in _mealGroupBorders)
            {
                var bounds = GetBoundsRelativeToPage(pair.Value);
                if (!ContainsPoint(bounds, pagePoint))
                    continue;
                _dragTargetGroup = _mealGroups.FirstOrDefault(group => group.Key == pair.Key);
                break;
            }

            if (_dragTargetGroup is null)
            {
                var panePoint = e.GetCurrentPoint(TrackedPaneGrid).Position;
                _dragOutside = panePoint.X >= 0 && panePoint.Y >= 0 &&
                               panePoint.X <= TrackedPaneGrid.ActualWidth &&
                               panePoint.Y <= TrackedPaneGrid.ActualHeight;
            }
        }

        if (_dragTargetGroup is not null)
        {
            _dragInsertionIndex = FindInsertionIndex(_dragTargetGroup, pagePoint);
            if (_dragTargetGroup.Items.Count > 0)
            {
                if (_dragInsertionIndex.Value < _dragTargetGroup.Items.Count)
                {
                    _dragTargetFood = _dragTargetGroup.Items[_dragInsertionIndex.Value];
                    _dragInsertBefore = true;
                }
                else
                {
                    _dragTargetFood = _dragTargetGroup.Items[^1];
                    _dragInsertBefore = false;
                }
            }
        }

        var caption = GetDragCaption();
        UpdateDropMarker();
        UpdateDragTooltip(caption, e.GetCurrentPoint(TrackedPaneGrid).Position);
    }

    private string GetDragCaption()
    {
        if (IsSameFoodMergeDrop())
        {
            if (_dragQuickFood is not null)
                return string.IsNullOrWhiteSpace(_dragQuickFood.DefaultServingSize)
                    ? "Increase portion by 100 g"
                    : "Increase serving";
            return string.IsNullOrWhiteSpace(_dragTargetFood?.SelectedServingSize)
                ? (_dragCopy ? "Copy portion into item" : "Increase portion")
                : (_dragCopy ? "Copy serving into item" : "Increase serving");
        }

        if (_dragTargetGroup is null)
            return _dragOutside ? (_dragCopy ? "Copy outside meal" : "Move outside meal") : "Drag to a meal or tracked food";

        var sourceGroup = _dragTrackedFood is null ? null : FindGroupForFood(_dragTrackedFood.Id);
        if (_dragTrackedFood is not null && sourceGroup?.Key == _dragTargetGroup.Key)
            return _dragCopy ? "Copy in meal" : "Reorder in meal";

        if (_dragTargetGroup.Items.Count == 1 && !_dragTargetGroup.IsSaved)
            return _dragCopy ? "Copy into meal" : "Turn into meal";

        if (_dragQuickFood is not null)
            return "Add to meal";

        return _dragCopy ? "Copy to meal" : "Move to meal";
    }

    private void UpdateDropMarker()
    {
        if (_dropMarker?.Parent is Panel oldParent)
            oldParent.Children.Remove(_dropMarker);

        if (IsSameFoodMergeDrop())
            return;

        if (_dragTargetGroup is null ||
            !_mealGroupPanels.TryGetValue(_dragTargetGroup.Key, out var panel) ||
            (_dragTargetGroup.Items.Count == 1 && !_dragTargetGroup.IsSaved))
            return;

        var index = _dragInsertionIndex ?? _dragTargetGroup.Items.Count;

        _dropMarker ??= new Border
        {
            Height = 3,
            CornerRadius = new CornerRadius(1.5),
            Background = new SolidColorBrush(Color.FromArgb(255, 0, 120, 212)),
            Margin = new Thickness(12, 2, 12, 2)
        };

        panel.Children.Insert(Math.Clamp(index, 0, panel.Children.Count), _dropMarker);
    }

    private void UpdateDragTooltip(string caption, Point position)
    {
        if (_dragVisual is null)
        {
            var title = _dragTrackedFood?.Title ?? _dragQuickFood?.Title ?? "Food";
            var detail = _dragTrackedFood?.AmountDisplay ?? _dragQuickFood?.MacroSummary ?? string.Empty;
            var content = new StackPanel { Spacing = 1 };
            content.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 12,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 220
            });
            if (!string.IsNullOrWhiteSpace(detail))
            {
                content.Children.Add(new TextBlock
                {
                    Text = detail,
                    FontSize = 10,
                    Foreground = new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 220
                });
            }

            _dragGhost = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(235, 24, 24, 24)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(255, 0, 120, 212)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 6, 9, 6),
                Opacity = 0.95,
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = content
            };

            _dragTooltipText = new TextBlock { Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 255, 255)), FontSize = 12 };
            _dragTooltip = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(245, 0, 95, 170)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(10, 5, 10, 5),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = _dragTooltipText
            };

            _dragVisual = new StackPanel
            {
                Spacing = 5,
                IsHitTestVisible = false,
                Children = { _dragGhost, _dragTooltip }
            };
            DragOverlayCanvas.Children.Add(_dragVisual);
        }

        _dragTooltipText!.Text = caption;
        Canvas.SetLeft(_dragVisual, position.X + 16);
        Canvas.SetTop(_dragVisual, position.Y + 18);
    }
    private void EndManualDrag()
    {
        if (_dropMarker?.Parent is Panel parent)
            parent.Children.Remove(_dropMarker);
        if (_dragVisual is not null)
            DragOverlayCanvas.Children.Remove(_dragVisual);

        _dropMarker = null;
        _dragTooltip = null;
        _dragTooltipText = null;
        _dragGhost = null;
        _dragVisual = null;
        _releasePointerCaptureAction?.Invoke();
        _dragQuickFood = null;
        _dragTrackedFood = null;
        _dragPointerSource = null;
        _releasePointerCaptureAction = null;
        _dragTargetGroup = null;
        _dragTargetFood = null;
        _dragOutside = false;
        _dragCopy = false;
        _dragInsertBefore = false;
        _dragInsertionIndex = null;
        _pointerDown = false;
        _isManualDragging = false;
    }




    private bool IsSameFoodMergeDrop()
    {
        if (_dragTargetFood is null)
            return false;

        if (_dragTrackedFood is not null)
        {
            return _dragTrackedFood.Id != _dragTargetFood.Id &&
                   string.Equals(_dragTrackedFood.Title.Trim(), _dragTargetFood.Title.Trim(), StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(_dragTrackedFood.SelectedServingSize ?? string.Empty,
                                 _dragTargetFood.SelectedServingSize ?? string.Empty,
                                 StringComparison.OrdinalIgnoreCase);
        }

        if (_dragQuickFood is not null)
        {
            return string.Equals(_dragQuickFood.Title.Trim(), _dragTargetFood.Title.Trim(), StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(_dragQuickFood.DefaultServingSize ?? string.Empty,
                                 _dragTargetFood.SelectedServingSize ?? string.Empty,
                                 StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }
    private int FindInsertionIndex(MealGroup group, Point pagePoint)
    {
        var visibleCards = 0;
        var index = 0;
        for (var i = 0; i < group.Items.Count; i++)
        {
            if (!_trackedCards.TryGetValue(group.Items[i].Id, out var card) || card.ActualHeight <= 0)
                continue;
            visibleCards++;
            var bounds = GetBoundsRelativeToPage(card);
            if (pagePoint.Y > bounds.Y + bounds.Height / 2)
                index = i + 1;
        }
        return visibleCards == 0 ? group.Items.Count : index;
    }
    private Rect GetBoundsRelativeToPage(FrameworkElement element) =>
        element.TransformToVisual(this).TransformBounds(
            new Rect(0, 0, Math.Max(0, element.ActualWidth), Math.Max(0, element.ActualHeight)));

    private static bool ContainsPoint(Rect bounds, Point point) =>
        point.X >= bounds.X && point.Y >= bounds.Y &&
        point.X <= bounds.X + bounds.Width && point.Y <= bounds.Y + bounds.Height;
    private static T? FindAncestor<T>(DependencyObject? source) where T : DependencyObject
    {
        var current = source;
        while (current is not null)
        {
            if (current is T match)
                return match;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }
}
