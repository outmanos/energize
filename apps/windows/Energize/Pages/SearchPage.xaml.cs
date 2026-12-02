using Energize.Controls;
using Energize.Models;
using Energize.Services;
using Energize.Services.NutritionSources;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Windows.System;

namespace Energize.Pages;

public sealed partial class SearchPage : Page
{
    private readonly CiqualService _ciqual = new();
    private readonly SwissFoodDatabaseService _swiss = new();
    private readonly OpenFoodFactsService _openFoodFacts = new();
    private CancellationTokenSource? _searchCancellation;
    private CancellationTokenSource? _providerStatusCancellation;
    private string? _pendingAutoSearchQuery;
    private bool _isLoaded;

    public SearchPage()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _isLoaded = true;
            UpdateSourceSummary();
            TryRunPendingAutoSearch();
        };
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is not string query)
            return;

        QueryBox.Text = query;
        _pendingAutoSearchQuery = query;
        TryRunPendingAutoSearch();
        DispatcherQueue.TryEnqueue(() => QueryBox.Focus(FocusState.Programmatic));
    }

    private void TryRunPendingAutoSearch()
    {
        if (!_isLoaded || string.IsNullOrWhiteSpace(_pendingAutoSearchQuery))
            return;

        var query = _pendingAutoSearchQuery;
        _pendingAutoSearchQuery = null;
        QueryBox.Text = query;
        DispatcherQueue.TryEnqueue(async () => await SearchAsync());
    }

    private void UpdateSourceSummary()
    {
        var sources = new List<string>();
        if (AppServices.CiqualSearchEnabled)
            sources.Add("Ciqual (offline)");
        if (AppServices.SwissSearchEnabled)
            sources.Add("Swiss DB (offline)");
        if (AppServices.OpenFoodFactsSearchEnabled)
            sources.Add("Open Food Facts (online)");

        SourceSummaryText.Text = sources.Count == 0
            ? "No food sources enabled"
            : string.Join(" · ", sources);
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await SearchAsync();

    private async void QueryBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
            await SearchAsync();
    }

    private async Task SearchAsync()
    {
        var query = QueryBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(query))
            return;

        var ciqualEnabled = AppServices.CiqualSearchEnabled;
        var swissEnabled = AppServices.SwissSearchEnabled;
        var openFoodFactsEnabled = AppServices.OpenFoodFactsSearchEnabled;
        if (!ciqualEnabled && !swissEnabled && !openFoodFactsEnabled)
        {
            ShowStatus("Enable a food source in Settings.", InfoBarSeverity.Warning);
            return;
        }

        _searchCancellation?.Cancel();
        _searchCancellation = new CancellationTokenSource();
        var cancellationToken = _searchCancellation.Token;

        SearchProgress.IsActive = true;
        ResultsList.ItemsSource = null;
        EmptyState.Visibility = Visibility.Collapsed;
        StatusInfoBar.IsOpen = false;

        var results = new List<FoodSearchResult>();
        var localMatches = AppServices.Database.GetCustomFoods()
            .Where(food => SearchText.MatchesQuery(food.Title, query))
            .OrderBy(food => food.Title, StringComparer.CurrentCultureIgnoreCase)
            .Select(food => new FoodSearchResult
            {
                Food = food.DeepClone(),
                SourceLabel = "My foods",
                Subtitle = string.IsNullOrWhiteSpace(food.MacroSummary) ? "Saved food" : food.MacroSummary
            });
        results.AddRange(localMatches);
        var errors = new List<string>();
        var ciqualTask = ciqualEnabled
            ? _ciqual.SearchAsync(query, cancellationToken)
            : Task.FromResult<IReadOnlyList<FoodSearchResult>>(Array.Empty<FoodSearchResult>());
        var swissTask = swissEnabled
            ? _swiss.SearchAsync(query, cancellationToken)
            : Task.FromResult<IReadOnlyList<FoodSearchResult>>(Array.Empty<FoodSearchResult>());
        var openFoodFactsTask = openFoodFactsEnabled
            ? _openFoodFacts.SearchAsync(query, cancellationToken)
            : Task.FromResult<IReadOnlyList<FoodSearchResult>>(Array.Empty<FoodSearchResult>());
        var hasLocalSource = ciqualEnabled || swissEnabled;

        try
        {
            if (ciqualEnabled)
            {
                try { results.AddRange(await ciqualTask); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { errors.Add("Ciqual: " + ex.Message); }
            }

            if (swissEnabled)
            {
                try { results.AddRange(await swissTask); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { errors.Add("Swiss DB: " + ex.Message); }
            }

            if (hasLocalSource && !cancellationToken.IsCancellationRequested)
            {
                ShowResults(results, searchComplete: !openFoodFactsEnabled);
                SearchProgress.IsActive = openFoodFactsEnabled;
                if (openFoodFactsEnabled)
                {
                    _providerStatusCancellation?.Cancel();
                    _providerStatusCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    _ = ShowProviderSearchingStatusAsync(results.Count, _providerStatusCancellation.Token);
                }
                else if (errors.Count > 0)
                {
                    ShowStatus(string.Join(" ", errors), InfoBarSeverity.Warning);
                }
            }

            if (openFoodFactsEnabled)
            {
                try
                {
                    results.AddRange(await openFoodFactsTask);
                    _providerStatusCancellation?.Cancel();
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        ShowResults(results, searchComplete: true);
                        if (errors.Count > 0)
                            ShowStatus(string.Join(" ", errors), InfoBarSeverity.Warning);
                        else
                            StatusInfoBar.IsOpen = false;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception)
                {
                    _providerStatusCancellation?.Cancel();
                    if (!cancellationToken.IsCancellationRequested)
                    {
                        ShowResults(results, searchComplete: true);
                        ShowStatus(
                            results.Count > 0
                                ? "Open Food Facts is unavailable. Showing local results."
                                : "Open Food Facts is unavailable and no local matches were found.",
                            InfoBarSeverity.Warning);
                    }
                }
            }
            else if (!cancellationToken.IsCancellationRequested)
            {
                ShowResults(results, searchComplete: true);
                if (errors.Count == 0)
                    StatusInfoBar.IsOpen = false;
            }
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            if (!cancellationToken.IsCancellationRequested)
                SearchProgress.IsActive = false;
        }
    }    private async Task ShowProviderSearchingStatusAsync(int localResultCount, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(650, cancellationToken);
            if (cancellationToken.IsCancellationRequested)
                return;

            ShowStatus(
                localResultCount == 0
                    ? "Searching Open Food Facts..."
                    : "Ciqual results shown. Searching Open Food Facts...",
                InfoBarSeverity.Informational,
                isClosable: false);
        }
        catch (OperationCanceledException)
        {
        }
    }
    private void ShowResults(List<FoodSearchResult> results, bool searchComplete)
    {
        ResultsList.ItemsSource = null;
        ResultsList.ItemsSource = results;
        EmptyState.Visibility = searchComplete && results.Count == 0
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void ShowStatus(string message, InfoBarSeverity severity, bool isClosable = true)
    {
        StatusInfoBar.Title = message;
        StatusInfoBar.Severity = severity;
        StatusInfoBar.IsClosable = isClosable;
        StatusInfoBar.IsOpen = true;
    }



    private void ManageMyFoods_Click(object sender, RoutedEventArgs e) =>
        App.MainWindow?.NavigateToTag("foods");
    private async void CreateFood_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new FoodEditorDialog(null, QueryBox.Text?.Trim()) { XamlRoot = XamlRoot };
        if (await dialog.ShowThemedAsync() == ContentDialogResult.Primary)
        {
            AppServices.Database.UpsertCustomFood(dialog.ResultFood);
            AppServices.NotifyDataChanged();
            ShowStatus($"{dialog.ResultFood.Title} added to your foods.", InfoBarSeverity.Success);
        }
    }
    private async void ResultsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not FoodSearchResult result)
            return;

        var food = result.Food;

        if (food.Origin == "OFF" && food.Calories is null)
        {
            ShowStatus("Loading product data...", InfoBarSeverity.Informational, isClosable: false);
            try
            {
                if (!string.IsNullOrWhiteSpace(food.Ean))
                    food = await _openFoodFacts.LookupBarcodeAsync(food.Ean, CancellationToken.None) ?? food;

                if (food.Calories is null && food.Protein is null && food.Carbs is null && food.Fat is null)
                    food = await _openFoodFacts.LookupByNameAsync(food.Title, CancellationToken.None) ?? food;
            }
            catch
            {
                // Keep the search hit; the preview will explain that nutrition is unavailable.
            }
        }

        if (food.Calories is null && food.Protein is null && food.Carbs is null && food.Fat is null)
        {
            var manualDialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = food.Title,
                Content = new TextBlock
                {
                    Text = "Open Food Facts found this product, but it has no nutrition values. You can create a food entry manually using this product name.",
                    TextWrapping = TextWrapping.Wrap
                },
                PrimaryButtonText = "Create food",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };
            if (await manualDialog.ShowThemedAsync() != ContentDialogResult.Primary)
                return;

            var seed = new Food { Id = Guid.NewGuid().ToString(), Title = food.Title, Ean = food.Ean, Origin = "CUSTOM" };
            var editor = new FoodEditorDialog(seed, asNew: true) { XamlRoot = XamlRoot };
            if (await editor.ShowThemedAsync() == ContentDialogResult.Primary)
            {
                AppServices.Database.UpsertCustomFood(editor.ResultFood);
                AppServices.NotifyDataChanged();
                ShowStatus($"{editor.ResultFood.Title} added to your foods.", InfoBarSeverity.Success);
            }
            return;
        }

        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new TextBlock
        {
            Text = result.SourceLabel,
            Opacity = 0.7,
            FontSize = 12
        });
        content.Children.Add(new TextBlock
        {
            Text = food.MacroSummary,
            TextWrapping = TextWrapping.Wrap
        });
        if (!string.IsNullOrWhiteSpace(food.Ean))
        {
            content.Children.Add(new TextBlock
            {
                Text = "EAN " + food.Ean,
                Opacity = 0.7,
                FontSize = 12
            });
        }

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = food.Title,
            Content = content,
            PrimaryButtonText = "Add to today",
            SecondaryButtonText = "Save to my foods",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };

        var dialogResult = await dialog.ShowThemedAsync();
        if (dialogResult == ContentDialogResult.Secondary)
        {
            var saved = food.DeepClone();
            saved.Id = Guid.NewGuid().ToString();
            AppServices.Database.UpsertCustomFood(saved);
            AppServices.NotifyDataChanged();
            ShowStatus($"{saved.Title} saved to your foods.", InfoBarSeverity.Success);
            return;
        }

        if (dialogResult != ContentDialogResult.Primary)
        {
            StatusInfoBar.IsOpen = false;
            return;
        }

        var dateMs = BackupJson.LocalDateTimeToUnixMs(DateTime.Now);
        var tracked = BackupJson.CreateTracked(food, 100, dateMs, selectedServingSize: null);
        AppServices.Database.UpsertTrackedFood(tracked);
        AppServices.NotifyDataChanged();

        ShowStatus($"{food.Title} added to today.", InfoBarSeverity.Success);
    }
}
