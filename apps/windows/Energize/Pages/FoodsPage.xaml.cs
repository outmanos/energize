using Energize.Controls;
using Energize.Services;
using Energize.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Energize.Pages;

public sealed partial class FoodsPage : Page
{
    private List<Food> _foods = new();

    public FoodsPage()
    {
        InitializeComponent();
        Loaded += FoodsPage_Loaded;
        Unloaded += FoodsPage_Unloaded;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not string query)
            return;

        SearchBox.Text = query;
        ApplyFilter();
        DispatcherQueue.TryEnqueue(() => SearchBox.Focus(FocusState.Programmatic));
    }

    private void FoodsPage_Loaded(object sender, RoutedEventArgs e)
    {
        AppServices.DataChanged -= AppServices_DataChanged;
        AppServices.DataChanged += AppServices_DataChanged;
        Reload();
    }

    private void FoodsPage_Unloaded(object sender, RoutedEventArgs e)
    {
        AppServices.DataChanged -= AppServices_DataChanged;
    }

    private void AppServices_DataChanged(object? sender, EventArgs e) => Reload();

    private void Reload()
    {
        _foods = AppServices.Database.GetCustomFoods();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var search = SearchBox.Text?.Trim() ?? string.Empty;
        var filtered = _foods
            .Where(f => string.IsNullOrWhiteSpace(search) ||
                        SearchText.Contains(f.Title, search))
            .OrderBy(f => f.Title, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        FoodsList.ItemsSource = filtered;
        FoodCountText.Text = _foods.Count == 1 ? "1 food" : $"{_foods.Count} foods";
        EmptyState.Visibility = filtered.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (filtered.Count == 0)
        {
            EmptyTitleText.Text = _foods.Count == 0
                ? "Your foods will show up here."
                : "No matching foods.";
            EmptyDetailText.Text = _foods.Count == 0
                ? "Search for a food or add your own."
                : "Try a different search, or add a new food.";
        }
    }

    private async void AddFood_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FoodEditorDialog(null) { XamlRoot = XamlRoot };
        if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary)
        {
            AppServices.Database.UpsertCustomFood(dialog.ResultFood);
            ShowStatus($"Added {dialog.ResultFood.Title}.", InfoBarSeverity.Success);
            AppServices.NotifyDataChanged();
        }
    }


    private async void PasteFood_Click(object sender, RoutedEventArgs e)
    {
        var food = await ClipboardService.TryReadFoodAsync();
        if (food is null)
        {
            ShowStatus("Copy a food first.", InfoBarSeverity.Informational);
            return;
        }

        food.Id = Guid.NewGuid().ToString();
        AppServices.Database.UpsertCustomFood(food);
        ShowStatus($"Pasted {food.Title}.", InfoBarSeverity.Success);
        AppServices.NotifyDataChanged();
    }

    private void CopyFood_Click(object sender, RoutedEventArgs e)
    {
        var id = (sender as FrameworkElement)?.Tag as string;
        var food = _foods.FirstOrDefault(f => f.Id == id);
        if (food is null) return;

        ClipboardService.CopyFood(food);
        ShowStatus($"{food.Title} copied.", InfoBarSeverity.Informational);
    }

    private void DuplicateFood_Click(object sender, RoutedEventArgs e)
    {
        var id = (sender as FrameworkElement)?.Tag as string;
        var food = _foods.FirstOrDefault(f => f.Id == id);
        if (food is null) return;

        var copy = food.DeepClone();
        copy.Id = Guid.NewGuid().ToString();
        copy.Title = $"{food.Title} (copy)";
        AppServices.Database.UpsertCustomFood(copy);
        ShowStatus($"Duplicated {food.Title}.", InfoBarSeverity.Success);
        AppServices.NotifyDataChanged();
    }

    private void SearchFoods_Click(object sender, RoutedEventArgs e)
    {
        App.MainWindow?.NavigateToTag("search");
    }
    private async void EditFood_Click(object sender, RoutedEventArgs e)
    {
        var id = (sender as FrameworkElement)?.Tag as string;
        var food = _foods.FirstOrDefault(f => f.Id == id);
        if (food is null) return;

        var dialog = new FoodEditorDialog(food) { XamlRoot = XamlRoot };
        if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary)
        {
            AppServices.Database.UpsertCustomFood(dialog.ResultFood);
            ShowStatus($"Saved {dialog.ResultFood.Title}.", InfoBarSeverity.Success);
            AppServices.NotifyDataChanged();
        }
    }

    private async void DeleteFood_Click(object sender, RoutedEventArgs e)
    {
        var id = (sender as FrameworkElement)?.Tag as string;
        var food = _foods.FirstOrDefault(f => f.Id == id);
        if (food is null) return;

        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Delete food?",
            Content = "Remove this food from the catalogue? Existing tracked entries are snapshots and will not be deleted.",
            PrimaryButtonText = "Delete",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };

        if (await confirm.ShowThemedAsync() != ContentDialogResult.Primary)
            return;

        AppServices.Database.DeleteCustomFood(food.Id);
        ShowStatus($"Deleted {food.Title}.", InfoBarSeverity.Informational);
        AppServices.NotifyDataChanged();
    }

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusInfoBar.Title = message;
        StatusInfoBar.Severity = severity;
        StatusInfoBar.IsOpen = true;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();
}
