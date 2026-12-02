using Energize.Controls;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class MealsPage : Page
{
    private List<MealTemplate> _meals = new();

    public MealsPage()
    {
        InitializeComponent();
        Loaded += MealsPage_Loaded;
    }

    private void MealsPage_Loaded(object sender, RoutedEventArgs e) => Reload();

    private void Reload()
    {
        _meals = AppServices.Database.GetMeals();
        MealsList.ItemsSource = _meals;
        EmptyState.Visibility = _meals.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void CreateMeal_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new MealEditorDialog { XamlRoot = XamlRoot };
        if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary && dialog.ResultMeal is not null)
        {
            AppServices.Database.UpsertMeal(dialog.ResultMeal);
            ShowStatus($"Saved {dialog.ResultMeal.Title}.", InfoBarSeverity.Success);
            Reload();
        }
    }

    private async void EditMeal_Click(object sender, RoutedEventArgs e)
    {
        var meal = GetMeal(sender);
        if (meal is null) return;

        var dialog = new MealEditorDialog(meal) { XamlRoot = XamlRoot };
        if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary && dialog.ResultMeal is not null)
        {
            AppServices.Database.UpsertMeal(dialog.ResultMeal);
            ShowStatus($"Saved {dialog.ResultMeal.Title}.", InfoBarSeverity.Success);
            Reload();
        }
    }

    private async void AddMeal_Click(object sender, RoutedEventArgs e)
    {
        var meal = GetMeal(sender);
        if (meal is null) return;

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

        var items = meal.CreateServingItems(servingName, quantity);
        if (items.Count == 0)
            return;

        var now = DateTime.Now;
        var dateMs = BackupJson.LocalDateTimeToUnixMs(now);
        var instanceId = Guid.NewGuid().ToString();
        for (var index = 0; index < items.Count; index++)
        {
            var tracked = items[index];
            tracked.Id = Guid.NewGuid().ToString();
            tracked.DateAdded = dateMs;
            tracked.DateEaten = dateMs;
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

    private async void DeleteMeal_Click(object sender, RoutedEventArgs e)
    {
        var meal = GetMeal(sender);
        if (meal is null) return;

        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Delete meal?",
            Content = $"Delete {meal.Title}? Existing tracked foods are not affected.",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };

        if (await confirm.ShowThemedAsync() != ContentDialogResult.Primary)
            return;

        AppServices.Database.DeleteMeal(meal.Id);
        ShowStatus($"Deleted {meal.Title}.", InfoBarSeverity.Informational);
        Reload();
    }

    private void GoToToday_Click(object sender, RoutedEventArgs e) => App.MainWindow?.NavigateToTag("today");

    private MealTemplate? GetMeal(object sender)
    {
        var id = (sender as FrameworkElement)?.Tag as string;
        return _meals.FirstOrDefault(m => m.Id == id);
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusInfoBar.Title = message;
        StatusInfoBar.Severity = severity;
        StatusInfoBar.IsOpen = true;
    }
}
