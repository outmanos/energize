using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Energize.Controls;

public sealed partial class DatePickerPanel : UserControl
{
    private readonly HashSet<DateTime> _trackedDates;
    private readonly DateTime _selectedDate;
    private readonly SolidColorBrush _trackedDateBrush =
        new(Color.FromArgb(255, 100, 180, 240));
    private bool _reapplyQueued;

    public event EventHandler<DateTime>? DateSelected;

    public DatePickerPanel(DateTime selectedDate, IEnumerable<DateTime> trackedDates)
    {
        InitializeComponent();

        _selectedDate = selectedDate.Date;
        _trackedDates = trackedDates.Select(date => date.Date).ToHashSet();
        Calendar.SelectedDates.Add(_selectedDate);
        Calendar.SetDisplayDate(_selectedDate);

        Calendar.LayoutUpdated += (_, _) => ScheduleTrackedColorReapply();
        Calendar.SizeChanged += (_, _) => ScheduleTrackedColorReapply();
        Calendar.PointerMoved += (_, _) => ScheduleTrackedColorReapply();
        Calendar.PointerWheelChanged += (_, _) => ScheduleTrackedColorReapply();
    }

    private void Calendar_CalendarViewDayItemChanging(CalendarView sender, CalendarViewDayItemChangingEventArgs args)
    {
        if (args.Phase < 2)
        {
            args.RegisterUpdateCallback(Calendar_CalendarViewDayItemChanging);
            return;
        }

        ApplyTrackedColor(args.Item);
        ScheduleTrackedColorReapply();
    }

    private void ScheduleTrackedColorReapply()
    {
        if (_reapplyQueued)
            return;

        _reapplyQueued = true;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            _reapplyQueued = false;
            foreach (var item in FindVisualChildren<CalendarViewDayItem>(Calendar))
                ApplyTrackedColor(item);
        });
    }

    private void ApplyTrackedColor(CalendarViewDayItem item)
    {
        var text = FindVisualChild<TextBlock>(item);
        if (_trackedDates.Contains(item.Date.Date) && item.Date.Date != _selectedDate)
        {
            item.Foreground = _trackedDateBrush;
            if (text is not null)
                text.Foreground = _trackedDateBrush;
        }
        else
        {
            item.ClearValue(Control.ForegroundProperty);
            text?.ClearValue(TextBlock.ForegroundProperty);
        }
    }

    private static T? FindVisualChild<T>(DependencyObject root) where T : FrameworkElement
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                return match;
            if (FindVisualChild<T>(child) is { } nested)
                return nested;
        }
        return null;
    }

    private static IEnumerable<T> FindVisualChildren<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                yield return match;
            foreach (var nested in FindVisualChildren<T>(child))
                yield return nested;
        }
    }

    private void Calendar_SelectedDatesChanged(CalendarView sender, CalendarViewSelectedDatesChangedEventArgs args)
    {
        var date = args.AddedDates.LastOrDefault();
        if (date == default)
            date = args.RemovedDates.LastOrDefault();
        if (date != default)
            DateSelected?.Invoke(this, date.Date);
    }
}