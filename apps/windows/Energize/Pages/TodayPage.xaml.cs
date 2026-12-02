using System.Globalization;
using System.Text.Json.Nodes;
using Energize.Controls;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System.Numerics;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI;

namespace Energize.Pages;

public sealed partial class TodayPage : Page
{
    private const string DragPrefix = "energize-food:";
    private DateTime _selectedDate = DateTime.Today;
    private List<Food> _allFoods = new();
    private List<FoodTracked> _currentTracked = new();
    private readonly HashSet<string> _selectedTrackedIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, TrackedFoodCard> _trackedCards = new(StringComparer.Ordinal);
    private string? _selectionAnchorId;
    private FoodTracked? _lastDeleted;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _statusDismissTimer;
    private int _statusDismissVersion;

    public TodayPage()
    {
        InitializeComponent();
        UpdateTrackingGreeting();
        _statusDismissTimer = DispatcherQueue.CreateTimer();
        _statusDismissTimer.Interval = TimeSpan.FromSeconds(5);
        _statusDismissTimer.IsRepeating = false;
        _statusDismissTimer.Tick += async (_, _) => await DismissStatusSmoothlyAsync();
        Loaded += TodayPage_Loaded;
        Unloaded += TodayPage_Unloaded;
        AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(TodayPage_KeyDown), handledEventsToo: true);
        InitializeTrackingEnhancements();
    }

    private void UpdateTrackingGreeting()
    {
        if (!AppServices.ShowGreetingEnabled)
        {
            TrackingGreetingText.Text = string.Empty;
            TrackingGreetingText.Visibility = Visibility.Collapsed;
            return;
        }

        TrackingGreetingText.Visibility = Visibility.Visible;
        var hour = DateTime.Now.Hour;
        var key = hour is >= 5 and < 12
            ? "GreetingMorning"
            : hour is >= 12 and < 18
                ? "GreetingAfternoon"
                : "GreetingEvening";
        TrackingGreetingText.Text = LocalizationService.Get(key);
    }
    private async void TodayPage_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (IsTextInputFocusedV2())
            return;

        var control = Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(VirtualKey.Control)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        switch (e.Key)
        {
            case VirtualKey.A when control:
                e.Handled = true;
                ToggleSelectAll();
                break;
            case VirtualKey.C when control:
                e.Handled = true;
                CopySelectedTracked();
                break;
            case VirtualKey.V when control:
                e.Handled = true;
                await PasteTrackedFoodsAsync();
                break;
            case VirtualKey.Up when control:
                e.Handled = true;
                JumpMealV2(-1);
                break;
            case VirtualKey.Down when control:
                e.Handled = true;
                JumpMealV2(1);
                break;
            case VirtualKey.Up:
                e.Handled = true;
                SelectRelativeV2(-1);
                break;
            case VirtualKey.Down:
                e.Handled = true;
                SelectRelativeV2(1);
                break;
            case VirtualKey.Delete:
                e.Handled = true;
                DeleteSelectedV2();
                break;
            case VirtualKey.Escape:
                e.Handled = true;
                ClearSelectionV2();
                break;
        }
    }

    private void TodayPage_Loaded(object sender, RoutedEventArgs e)
    {
        AppServices.DataChanged -= AppServices_DataChanged;
        AppServices.DataChanged += AppServices_DataChanged;
        LoadPage();
    }

    private void TodayPage_Unloaded(object sender, RoutedEventArgs e)
    {
        AppServices.DataChanged -= AppServices_DataChanged;
    }

    private void AppServices_DataChanged(object? sender, EventArgs e) => ReloadTrackedData();

    private void LoadPage(bool clearSelection = false)
    {
        if (clearSelection)
        {
            _selectedTrackedIds.Clear();
            _selectionAnchorId = null;
        }

        DateText.Text = _selectedDate.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture);
        UpdateTodayButtonHighlightV2();
        _allFoods = AppServices.Database.GetCustomFoods();
        ReloadTrackedData();
        RefreshQuickAdd();
    }

    private void ReloadTrackedData()
    {
        _mealTemplates = AppServices.Database.GetMeals();
        _currentTracked = OrderTrackedForDisplay(AppServices.Database.GetTrackedFoods(_selectedDate));
        _selectedTrackedIds.RemoveWhere(id => _currentTracked.All(food => food.Id != id));
        if (_selectionAnchorId is not null && _currentTracked.All(food => food.Id != _selectionAnchorId))
            _selectionAnchorId = null;

        RefreshTracked();
        RefreshSummary();
    }

    private void RefreshQuickAdd()
    {
        var search = FoodSearchBox.Text?.Trim() ?? string.Empty;
        var frequency = AppServices.Database.GetAllTrackedFoods()
            .GroupBy(f => f.Title, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        var meals = _mealTemplates
            .Where(meal => string.IsNullOrWhiteSpace(search) || SearchText.MatchesQuery(meal.Title, search))
            .OrderBy(meal => meal.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var foods = _allFoods
            .Where(food => string.IsNullOrWhiteSpace(search) || SearchText.MatchesQuery(food.Title, search))
            .OrderByDescending(food => frequency.TryGetValue(food.Title, out var count) ? count : 0)
            .ThenBy(food => food.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var hasSearch = !string.IsNullOrWhiteSpace(search);
        var displayItems = meals.Select(meal => new QuickAddListItem { Meal = meal }).ToList();
        displayItems.AddRange(foods.Select(food => new QuickAddListItem { Food = food }));
        if (hasSearch)
            displayItems.Add(new QuickAddListItem { HasResults = meals.Count > 0 || foods.Count > 0 });
        QuickFoodList.ItemsSource = displayItems;
        QuickAddEmptyState.Visibility = !hasSearch && _allFoods.Count == 0 && _mealTemplates.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        if (!hasSearch && _allFoods.Count == 0 && _mealTemplates.Count == 0)
        {
            QuickAddEmptyTitle.Text = "Your foods will show up here.";
            QuickAddEmptyDetail.Text = "Search for a food or add your own.";
        }
    }

    private void RefreshTracked()
    {
        RefreshTrackedV2();
    }
    private Border CreateMealGroup(IReadOnlyList<FoodTracked> meal)
    {
        var panel = new StackPanel { Spacing = 5 };
        panel.Children.Add(CreateMealHeader(meal));

        foreach (var food in meal)
            panel.Children.Add(CreateTrackedCard(food));

        return new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(18, 128, 128, 128)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(62, 128, 128, 128)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(8, 8, 8, 2),
            Margin = new Thickness(0, 3, 0, 12),
            Child = panel
        };
    }

    private UIElement CreateMealHeader(IReadOnlyList<FoodTracked> meal)
    {
        var totalCalories = meal.Sum(food => food.TotalCalories);
        var line = new Grid { Margin = new Thickness(4, 2, 4, 5) };
        line.ColumnDefinitions.Add(new ColumnDefinition());
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var labelPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        labelPanel.Children.Add(new FontIcon
        {
            Glyph = "\uE8D4",
            FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 0, 120, 212))
        });
        labelPanel.Children.Add(new TextBlock
        {
            Text = $"Meal at {meal[0].TimeDisplay} · {meal.Count} items",
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold
        });
        line.Children.Add(labelPanel);

        var calories = new TextBlock
        {
            Text = $"{totalCalories:0} kcal",
            FontSize = 12,
            Opacity = 0.7
        };
        Grid.SetColumn(calories, 1);
        line.Children.Add(calories);
        return line;
    }

    private TrackedFoodCard CreateTrackedCard(FoodTracked food)
    {
        var card = new TrackedFoodCard();
        card.SetFood(food);
        card.SetSelected(_selectedTrackedIds.Contains(food.Id));
        card.MinusRequested += (_, _) => ChangeAmount(food, -1);
        card.PlusRequested += (_, _) => ChangeAmount(food, 1);
        card.SelectionRequested += Card_SelectionRequested;
        card.EditAmountRequested += async (_, _) => await EditTrackedAmountAsync(food);
        card.Decrease10Requested += (_, _) => FineTuneGrams(food, -10);
        card.Increase10Requested += (_, _) => FineTuneGrams(food, 10);
        card.SetTimeRequested += async (_, _) => await SetTrackedTimeAsync(food);
        card.CopyRequested += (_, _) => CopyFoodsFromCard(food);
        card.PasteRequested += async (_, _) => await PasteTrackedFoodsAsync();
        card.CopyToNextDayRequested += (_, _) => CopyFoodsToDate(GetSelectionForCard(food), _selectedDate.AddDays(1));
        card.CopyToDateRequested += async (_, _) => await CopyFoodsToDateDialogAsync(GetSelectionForCard(food));
        card.RemoveRequested += (_, _) => RemoveTracked(food);
        _trackedCards[food.Id] = card;
        return card;
    }

    private void Card_SelectionRequested(object? sender, TrackedFoodSelectionEventArgs e)
    {
        if (sender is not TrackedFoodCard card)
            return;

        if (e.ContextMenu)
        {
            if (!_selectedTrackedIds.Contains(card.Food.Id))
                SelectOnly(card.Food);
            _selectionAnchorId = card.Food.Id;
            UpdateSelectionVisuals();
            return;
        }

        if (e.Shift)
            SelectRange(card.Food);
        else if (e.Control)
            ToggleSelection(card.Food);
        else
            SelectOnly(card.Food);

        _selectionAnchorId = card.Food.Id;
        UpdateSelectionVisuals();
    }

    private static List<List<FoodTracked>> GroupTrackedFoods(List<FoodTracked> foods)
    {
        var groups = new List<List<FoodTracked>>();
        foreach (var food in foods)
        {
            var current = groups.LastOrDefault();
            if (current is not null && current.Count > 0 &&
                Math.Abs((food.DateEaten - current[0].DateEaten) / 60000.0) <= 2)
            {
                current.Add(food);
            }
            else
            {
                groups.Add(new List<FoodTracked> { food });
            }
        }
        return groups;
    }

    private void RefreshSummary()
    {
        var summary = DayNutritionSummary.From(_currentTracked);
        CaloriesValueText.Text = $"{summary.Calories:0} kcal";
        ProteinValueText.Text = $"{summary.Protein:0.#} g";
        CarbsValueText.Text = $"{summary.Carbs:0.#} g";
        FatValueText.Text = $"{summary.Fat:0.#} g";

        var targets = AppServices.Database.GetBodyTargets();
        SetTarget(CaloriesProgress, CaloriesTargetText, summary.Calories, ReadTarget(targets, "caloriesTarget"), "kcal");
        SetTarget(ProteinProgress, ProteinTargetText, summary.Protein, ReadTarget(targets, "proteinTarget"), "g");
        SetTarget(CarbsProgress, CarbsTargetText, summary.Carbs, ReadTarget(targets, "carbsTarget"), "g");
        SetTarget(FatProgress, FatTargetText, summary.Fat, ReadTarget(targets, "fatTarget"), "g");
    }

    private static double? ReadTarget(JsonNode? bodyTargets, string key)
    {
        if (bodyTargets is not JsonObject obj || !obj.TryGetPropertyValue(key, out var node) || node is null)
            return null;

        try { return node.GetValue<double>(); }
        catch { return null; }
    }

    private static void SetTarget(ProgressBar progress, TextBlock label, double value, double? target, string unit)
    {
        if (target is null || target <= 0)
        {
            progress.Visibility = Visibility.Collapsed;
            label.Text = $"{value:0.#} {unit}";
            return;
        }

        progress.Visibility = Visibility.Visible;
        progress.Minimum = 0;
        progress.Maximum = 100;
        progress.Value = Math.Min(100, value / target.Value * 100);
        label.Text = $"{value:0.#} / {target.Value:0.#} {unit}";
    }

    private async void AddCustomFoodFromQuickAdd_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FoodEditorDialog(null, FoodSearchBox.Text?.Trim()) { XamlRoot = XamlRoot };
        if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary)
        {
            AppServices.Database.UpsertCustomFood(dialog.ResultFood);
            AppServices.NotifyDataChanged();
            StatusInfoBar.IsOpen = false;
        }
    }

    private void SearchFoodsFromQuickAdd_Click(object sender, RoutedEventArgs e) =>
        App.MainWindow?.NavigateToTag("foods", FoodSearchBox.Text?.Trim());

    private void SearchDatabasesFromQuickAdd_Click(object sender, RoutedEventArgs e) =>
        App.MainWindow?.NavigateToTag("search", FoodSearchBox.Text?.Trim());



    private async void QuickAddAddAmount_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Food food })
            return;

        var targetGroup = GetActiveMealGroup();
        var defaultServing = food.DefaultServingSize;
        var timestamp = targetGroup?.Timestamp ??
                        BackupJson.LocalDateTimeToUnixMs(_selectedDate.Date + DateTime.Now.TimeOfDay);
        var draft = BackupJson.CreateTracked(
            food,
            defaultServing is null ? 100 : 1,
            timestamp,
            defaultServing);

        var dialog = new TrackedFoodEditDialog(draft)
        {
            XamlRoot = XamlRoot,
            Title = "Add food",
            PrimaryButtonText = "Add"
        };
        if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary || !dialog.WasConfirmed)
            return;

        draft.Amount = dialog.ResultAmount;
        draft.SelectedServingSize = dialog.ResultServingSize;
        AddTrackedDraftV2(draft, targetGroup);
    }

    private async void QuickAddEditFood_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: Food food })
            return;

        var dialog = new FoodEditorDialog(food) { XamlRoot = XamlRoot };
        if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary)
        {
            AppServices.Database.UpsertCustomFood(dialog.ResultFood);
            AppServices.NotifyDataChanged();
            _allFoods = AppServices.Database.GetCustomFoods();
            RefreshQuickAdd();
        }
    }
    private async Task AddQuickAddResultAsync(QuickAddListItem item)
    {
        if (item.Food is not null)
        {
            AddFoodV2(item.Food, GetActiveMealGroup());
            return;
        }

        if (item.Meal is not null)
            await AddMealV2Async(item.Meal);
    }

    private async Task AddMealV2Async(MealTemplate meal)
    {
        string? servingName = null;
        var quantity = 1.0;
        if (meal.ParsedServingSizes.Count > 0)
        {
            var servingDialog = new MealServingDialog(meal, meal.DefaultServingSize)
            {
                XamlRoot = XamlRoot
            };
            if (await servingDialog.ShowThemedAsync() != ContentDialogResult.Primary)
                return;
            servingName = servingDialog.ResultServingName;
            quantity = servingDialog.ResultQuantity;
        }

        var timestamp = BackupJson.LocalDateTimeToUnixMs(_selectedDate.Date + DateTime.Now.TimeOfDay);
        var instanceId = Guid.NewGuid().ToString();
        var items = meal.CreateServingItems(servingName, quantity)
            .OrderBy(item => item.MealSortOrder ?? double.MaxValue)
            .ToList();
        for (var index = 0; index < items.Count; index++)
        {
            var tracked = BackupJson.CloneTracked(items[index]);
            tracked.Id = Guid.NewGuid().ToString();
            tracked.DateAdded = timestamp;
            tracked.DateEaten = timestamp;
            tracked.MealGroupInstanceId = instanceId;
            tracked.MealGroupId = meal.Id;
            tracked.MealGroupTitle = meal.Title;
            tracked.MealGroupServingName = servingName;
            tracked.MealGroupServingQuantity = quantity;
            tracked.MealSortOrder = index * 10.0;
            AppServices.Database.UpsertTrackedFood(tracked);
        }

        AppServices.NotifyDataChanged();
        var servingText = string.IsNullOrWhiteSpace(servingName)
            ? string.Empty
            : $" ({quantity:0.##} × {servingName})";
        ShowStatus($"{meal.Title} added to today{servingText}.", InfoBarSeverity.Success);
    }

    private async void QuickFoodList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is QuickAddListItem item)
            await AddQuickAddResultAsync(item);
    }

    private void QuickFoodItem_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        if (sender is FrameworkElement { Tag: Food food })
        {
            args.Data.SetText(QuickAddDragPrefix + food.Id);
            args.Data.RequestedOperation = DataPackageOperation.Copy;
            args.Data.Properties.Title = food.Title;
        }
    }
    private void TrackedDrop_DragOver(object sender, DragEventArgs e)
    {
        e.AcceptedOperation = DataPackageOperation.Copy | DataPackageOperation.Move;
        e.Handled = true;
        if (e.DragUIOverride is not null)
        {
            e.DragUIOverride.Caption = "Drop into tracked foods";
            e.DragUIOverride.IsCaptionVisible = true;
        }
    }

    private async void TrackedDrop_Drop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        await HandleDropV2Async(e, targetGroup: null, targetFood: null, insertBefore: false);
    }
    private void AddFood(Food food)
    {
        AddFoodV2(food, GetActiveMealGroup());
    }
    private void ChangeAmount(FoodTracked food, int direction)
    {
        ChangeAmountV2(food, direction);
    }

    private void ChangeAmountLegacy(FoodTracked food, int direction)
    {
        if (!string.IsNullOrWhiteSpace(food.SelectedServingSize))
            food.Amount += direction;
        else
            food.Amount += direction * 10;

        if (food.Amount <= 0)
        {
            food.Amount = string.IsNullOrWhiteSpace(food.SelectedServingSize) ? 10 : 1;
            RemoveTracked(food);
            return;
        }

        AppServices.Database.UpsertTrackedFood(food);
        AppServices.NotifyDataChanged();
    }

    private void FineTuneGrams(FoodTracked food, double delta)
    {
        var grams = food.CalculatedAmount + delta;
        if (grams <= 0)
        {
            RemoveTracked(food);
            return;
        }

        food.SelectedServingSize = null;
        food.Amount = Math.Round(grams, 1);
        AppServices.Database.UpsertTrackedFood(food);
        AppServices.NotifyDataChanged();
        ShowStatus($"{food.Title}: {food.Amount:0.#} g", InfoBarSeverity.Informational);
    }

    private async Task EditTrackedAmountAsync(FoodTracked food)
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

    private async Task SetTrackedTimeAsync(FoodTracked clickedFood)
    {
        var items = GetSelectionForCard(clickedFood).ToList();
        var currentTime = BackupJson.UnixMsToLocal(items[0].DateEaten).TimeOfDay;
        var picker = new TimePicker
        {
            ClockIdentifier = "24HourClock",
            Time = currentTime
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = items.Count == 1 ? "Set time" : $"Set time for {items.Count} items",
            Content = picker,
            PrimaryButtonText = "Apply",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary)
            return;

        var dateMs = BackupJson.LocalDateTimeToUnixMs(_selectedDate.Date + picker.Time);
        foreach (var item in items)
        {
            item.DateEaten = dateMs;
            AppServices.Database.UpsertTrackedFood(item);
        }
        AppServices.NotifyDataChanged();
    }

    private void CopySelectedTracked()
    {
        var selected = GetSelectedFoods();
        if (selected.Count == 0)
        {
            ShowStatus("Select one or more tracked foods to copy.", InfoBarSeverity.Informational);
            return;
        }

        ClipboardService.CopyTrackedFoods(selected);
        ShowStatus($"Copied {selected.Count} tracked foods.", InfoBarSeverity.Success);
    }

    private void CopyFoodsFromCard(FoodTracked food)
    {
        var items = GetSelectionForCard(food).ToList();
        ClipboardService.CopyTrackedFoods(items);
        ShowStatus($"Copied {items.Count} tracked foods.", InfoBarSeverity.Success);
    }

    private async void CopySelected_Click(object sender, RoutedEventArgs e)
    {
        CopySelectedTracked();
        await Task.CompletedTask;
    }

    private async Task PasteTrackedFoodsAsync()
    {
        await PasteTrackedFoodsV2Async();
    }

    private async Task PasteTrackedFoodsLegacyAsync()
    {
        var copiedFoods = await ClipboardService.TryReadTrackedFoodsAsync();
        if (copiedFoods is null || copiedFoods.Count == 0)
        {
            ShowStatus("Copy tracked foods first.", InfoBarSeverity.Informational);
            return;
        }

        CopyFoodsToDate(copiedFoods, _selectedDate, showStatus: false);
        ShowStatus($"Pasted {copiedFoods.Count} foods into this day.", InfoBarSeverity.Success);
    }

    private void CopyFoodsToDate(IReadOnlyList<FoodTracked> foods, DateTime targetDate, bool showStatus = true) => CopyFoodsToDateV2(foods, targetDate, showStatus);

    private void CopyFoodsToDateLegacy(IReadOnlyList<FoodTracked> foods, DateTime targetDate, bool showStatus = true)
    {
        var nowMs = BackupJson.LocalDateTimeToUnixMs(DateTime.Now);
        foreach (var food in foods)
        {
            var clone = BackupJson.CloneTracked(food);
            clone.Id = Guid.NewGuid().ToString();
            clone.DateAdded = nowMs;
            var originalTime = BackupJson.UnixMsToLocal(food.DateEaten).TimeOfDay;
            clone.DateEaten = BackupJson.LocalDateTimeToUnixMs(targetDate.Date + originalTime);
            AppServices.Database.UpsertTrackedFood(clone);
        }

        AppServices.NotifyDataChanged();
        if (showStatus)
            ShowStatus($"Copied {foods.Count} foods to {targetDate:dddd, d MMMM}.", InfoBarSeverity.Success);
    }

    private async Task CopyFoodsToDateDialogAsync(IReadOnlyList<FoodTracked> foods)
    {
        var picker = new CalendarDatePicker
        {
            Date = new DateTimeOffset(_selectedDate),
            PlaceholderText = "Choose a date"
        };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Copy to date",
            Content = picker,
            PrimaryButtonText = "Copy",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary || picker.Date is not DateTimeOffset date)
            return;

        CopyFoodsToDate(foods, date.DateTime);
    }

    private async void PasteDay_Click(object sender, RoutedEventArgs e) => await PasteTrackedFoodsAsync();

    private async void SaveDayAsMeal_Click(object sender, RoutedEventArgs e)
    {
        await SaveDayAsMealV2Async();
    }

    private async void SaveDayAsMealLegacy_Click(object sender, RoutedEventArgs e)
    {
        var items = GetSelectedFoods();
        if (items.Count == 0)
            items = _currentTracked.ToList();

        if (items.Count == 0)
        {
            ShowStatus("Track some foods first, then save them as a meal.", InfoBarSeverity.Informational);
            return;
        }

        var nameBox = new TextBox { PlaceholderText = "Meal name", Text = "My meal" };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Save as meal",
            Content = nameBox,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        if (await dialog.ShowThemedAsync() != ContentDialogResult.Primary)
            return;

        var title = nameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(title))
            title = "My meal";

        var meal = new MealTemplate
        {
            Id = Guid.NewGuid().ToString(),
            Title = title,
            Items = items.Select(BackupJson.CloneTracked).ToList()
        };
        AppServices.Database.UpsertMeal(meal);
        ShowStatus($"Saved {title} as a meal.", InfoBarSeverity.Success);
    }

    private void SelectAll_Click(object sender, RoutedEventArgs e) => ToggleSelectAll();

    private void ToggleSelectAll()
    {
        if (_selectedTrackedIds.Count == _currentTracked.Count)
        {
            _selectedTrackedIds.Clear();
            _selectionAnchorId = null;
        }
        else
        {
            foreach (var food in _currentTracked)
                _selectedTrackedIds.Add(food.Id);
            _selectionAnchorId = _currentTracked.LastOrDefault()?.Id;
        }
        UpdateSelectionVisuals();
    }

    private void SelectOnly(FoodTracked food)
    {
        _selectedTrackedIds.Clear();
        _selectedTrackedIds.Add(food.Id);
    }

    private void ToggleSelection(FoodTracked food)
    {
        if (!_selectedTrackedIds.Add(food.Id))
            _selectedTrackedIds.Remove(food.Id);
    }

    private void SelectRange(FoodTracked target)
    {
        var ordered = OrderTrackedForDisplay(_currentTracked);
        var anchorIndex = _selectionAnchorId is null
            ? -1
            : ordered.FindIndex(food => food.Id == _selectionAnchorId);
        var targetIndex = ordered.FindIndex(food => food.Id == target.Id);
        if (anchorIndex < 0 || targetIndex < 0)
        {
            SelectOnly(target);
            return;
        }

        _selectedTrackedIds.Clear();
        var start = Math.Min(anchorIndex, targetIndex);
        var end = Math.Max(anchorIndex, targetIndex);
        for (var i = start; i <= end; i++)
            _selectedTrackedIds.Add(ordered[i].Id);
    }

    private List<FoodTracked> GetSelectedFoods() =>
        _currentTracked.Where(food => _selectedTrackedIds.Contains(food.Id)).ToList();

    private IReadOnlyList<FoodTracked> GetSelectionForCard(FoodTracked food)
    {
        var selected = GetSelectedFoods();
        return selected.Any(item => item.Id == food.Id) ? selected : new[] { food };
    }

    private void UpdateSelectionVisuals()
    {
        UpdateSelectionVisualsV2();
    }

    private void UpdateSelectionVisualsLegacy()
    {
        foreach (var (id, card) in _trackedCards)
            card.SetSelected(_selectedTrackedIds.Contains(id));

        SelectAllIcon.Glyph = _currentTracked.Count > 0 && _selectedTrackedIds.Count == _currentTracked.Count
            ? "\uE73E"
            : "\uE8B3";

        TrackedCountText.Text = _selectedTrackedIds.Count > 0
            ? $"{_currentTracked.Count} items · {_selectedTrackedIds.Count} selected"
            : (_currentTracked.Count == 1 ? "1 item" : $"{_currentTracked.Count} items");
    }

    private void RemoveTracked(FoodTracked food)
    {
        _lastDeleted = BackupJson.CloneTracked(food);
        AppServices.Database.DeleteTrackedFood(food.Id);
        _selectedTrackedIds.Remove(food.Id);
        AppServices.NotifyDataChanged();
        StatusInfoBar.Title = "Food removed";
        StatusInfoBar.Message = $"{food.Title} was removed from this day.";
        StatusInfoBar.IsOpen = true;
        RestartStatusDismissTimer();
    }

    private void UndoButton_Click(object sender, RoutedEventArgs e)
    {
        UndoV2();
    }

    private void UndoButtonLegacy_Click(object sender, RoutedEventArgs e)
    {
        if (_lastDeleted is null)
            return;

        AppServices.Database.UpsertTrackedFood(_lastDeleted);
        _lastDeleted = null;
        StatusInfoBar.IsOpen = false;
        AppServices.NotifyDataChanged();
    }


    private void DateButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new DatePickerPanel(
            _selectedDate,
            AppServices.Database.GetTrackedDates());
        var flyout = new Flyout
        {
            Content = picker,
            Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom
        };

        picker.DateSelected += (_, date) =>
        {
            flyout.Hide();
            _selectedDate = date;
            LoadPage(clearSelection: true);
        };
        flyout.ShowAt(DateButton);
    }
    private void PreviousDay_Click(object sender, RoutedEventArgs e)
    {
        _selectedDate = _selectedDate.AddDays(-1);
        StatusInfoBar.IsOpen = false;
        LoadPage(clearSelection: true);
    }

    private void NextDay_Click(object sender, RoutedEventArgs e)
    {
        _selectedDate = _selectedDate.AddDays(1);
        StatusInfoBar.IsOpen = false;
        LoadPage(clearSelection: true);
    }

    private void TodayButton_Click(object sender, RoutedEventArgs e)
    {
        _selectedDate = DateTime.Today;
        StatusInfoBar.IsOpen = false;
        LoadPage(clearSelection: true);
    }


    private void QuickAddAddButton_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: QuickAddListItem item } button)
            item.AddButton = button;
    }
    private async void QuickAddAddButton_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter ||
            sender is not FrameworkElement { DataContext: QuickAddListItem item })
            return;

        e.Handled = true;
        await AddQuickAddResultAsync(item);
    }
    private async void FoodSearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter || string.IsNullOrWhiteSpace(FoodSearchBox.Text))
            return;

        if (QuickFoodList.ItemsSource is not IEnumerable<QuickAddListItem> items)
            return;

        var item = items.FirstOrDefault(candidate => candidate.Food is not null || candidate.Meal is not null);
        if (item is null)
            return;

        e.Handled = true;
        if (item.Meal is not null && item.AddButton is not null)
        {
            item.AddButton.Focus(FocusState.Programmatic);
            return;
        }

        await AddQuickAddResultAsync(item);
    }

    private void FoodSearchBox_TextChanged(object sender, TextChangedEventArgs e) => RefreshQuickAdd();

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        UndoButton.Visibility = Visibility.Collapsed;
        StatusInfoBar.Title = message;
        StatusInfoBar.Message = string.Empty;
        StatusInfoBar.Severity = severity;
        StatusInfoBar.IsOpen = true;
        RestartStatusDismissTimer();
    }

    private void RestartStatusDismissTimer()
    {
        if (_statusDismissTimer is null)
            return;
        _statusDismissVersion++;
        ResetStatusAnimation();
        _statusDismissTimer.Stop();
        _statusDismissTimer.Start();
    }

    private async Task DismissStatusSmoothlyAsync()
    {
        if (!StatusInfoBar.IsOpen)
            return;

        var version = _statusDismissVersion;
        var visual = ElementCompositionPreview.GetElementVisual(StatusInfoBar);
        var compositor = visual.Compositor;
        var duration = TimeSpan.FromMilliseconds(180);

        var fade = compositor.CreateScalarKeyFrameAnimation();
        fade.InsertKeyFrame(0f, 1f);
        fade.InsertKeyFrame(1f, 0f);
        fade.Duration = duration;

        var slide = compositor.CreateVector3KeyFrameAnimation();
        slide.InsertKeyFrame(0f, visual.Offset);
        slide.InsertKeyFrame(1f, visual.Offset + new Vector3(0, -8, 0));
        slide.Duration = duration;

        visual.StartAnimation("Opacity", fade);
        visual.StartAnimation("Offset", slide);
        await Task.Delay(duration + TimeSpan.FromMilliseconds(20));

        if (version != _statusDismissVersion)
            return;

        StatusInfoBar.IsOpen = false;
        ResetStatusAnimation();
    }

    private void ResetStatusAnimation()
    {
        if (StatusInfoBar is null)
            return;
        var visual = ElementCompositionPreview.GetElementVisual(StatusInfoBar);
        visual.StopAnimation("Opacity");
        visual.StopAnimation("Offset");
        visual.Opacity = 1f;
        visual.Offset = Vector3.Zero;
    }
}
