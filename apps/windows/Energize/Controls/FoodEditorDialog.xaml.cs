using Energize.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Controls;

public sealed partial class FoodEditorDialog : ContentDialog
{
    private readonly Food _food;
    private readonly List<ServingRow> _servingRows = new();

    public Food ResultFood => _food;

    public FoodEditorDialog(Food? existingFood, string? suggestedTitle = null, bool asNew = false)
    {
        InitializeComponent();
        _food = existingFood?.DeepClone() ?? new Food { Id = Guid.NewGuid().ToString(), Origin = "CUSTOM" };
        if (asNew)
        {
            _food.Id = Guid.NewGuid().ToString();
            _food.Origin = "CUSTOM";
        }
        if (!string.IsNullOrWhiteSpace(suggestedTitle))
            _food.Title = suggestedTitle.Trim();
        Title = existingFood is null || asNew ? "Add food" : "Edit food";
        PopulateFields();
    }

    private void PopulateFields()
    {
        TitleTextBox.Text = _food.Title;
        EanTextBox.Text = _food.Ean ?? string.Empty;
        CaloriesBox.Value = _food.Calories ?? double.NaN;
        ProteinBox.Value = _food.Protein ?? double.NaN;
        CarbsBox.Value = _food.Carbs ?? double.NaN;
        FatBox.Value = _food.Fat ?? double.NaN;
        SaturatedFatBox.Value = _food.SaturatedFat ?? double.NaN;
        FiberBox.Value = _food.Fiber ?? double.NaN;
        SugarBox.Value = _food.Sugar ?? double.NaN;
        SodiumBox.Value = _food.Sodium ?? double.NaN;

        foreach (var serving in _food.ParsedServingSizes)
            AddServingRow(serving.Key, serving.Value);
    }

    private void AddServingButton_Click(object sender, RoutedEventArgs e)
    {
        AddServingRow(string.Empty, double.NaN);
    }

    private void AddServingRow(string name, double weight)
    {
        var rowGrid = new Grid { ColumnSpacing = 8 };
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var nameBox = new TextBox
        {
            PlaceholderText = "Serving name",
            Text = name,
            CornerRadius = new CornerRadius(8)
        };
        Grid.SetColumn(nameBox, 0);

        var weightBox = new NumberBox
        {
            PlaceholderText = "grams",
            Minimum = 0,
            SmallChange = 1,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            Value = weight
        };
        Grid.SetColumn(weightBox, 1);

        var deleteButton = new Button
        {
            Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
            Width = 34,
            Height = 34,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(17),
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0)
        };
        Grid.SetColumn(deleteButton, 2);

        var row = new ServingRow(nameBox, weightBox, rowGrid);
        _servingRows.Add(row);

        deleteButton.Click += (_, _) =>
        {
            _servingRows.Remove(row);
            ServingSizesPanel.Children.Remove(rowGrid);
        };

        rowGrid.Children.Add(nameBox);
        rowGrid.Children.Add(weightBox);
        rowGrid.Children.Add(deleteButton);
        ServingSizesPanel.Children.Add(rowGrid);
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        var title = TitleTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            ShowError("Give the food a name.");
            args.Cancel = true;
            return;
        }

        var servingSizes = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var row in _servingRows)
        {
            var name = row.NameBox.Text.Trim();
            var weight = row.WeightBox.Value;
            if (string.IsNullOrWhiteSpace(name) && double.IsNaN(weight))
                continue;

            if (string.IsNullOrWhiteSpace(name) || double.IsNaN(weight) || weight <= 0)
            {
                ShowError("Each serving size needs a name and a positive weight.");
                args.Cancel = true;
                return;
            }

            servingSizes[name] = weight;
        }

        _food.Title = title;
        _food.Origin = "CUSTOM";
        _food.Ean = string.IsNullOrWhiteSpace(EanTextBox.Text.Trim()) ? null : EanTextBox.Text.Trim();
        _food.Calories = NullableNumber(CaloriesBox.Value);
        _food.Protein = NullableNumber(ProteinBox.Value);
        _food.Carbs = NullableNumber(CarbsBox.Value);
        _food.Fat = NullableNumber(FatBox.Value);
        _food.SaturatedFat = NullableNumber(SaturatedFatBox.Value);
        _food.Fiber = NullableNumber(FiberBox.Value);
        _food.Sugar = NullableNumber(SugarBox.Value);
        _food.Sodium = NullableNumber(SodiumBox.Value);
        _food.ServingSizes = BackupJson.SerializeServingSizes(servingSizes);
    }

    private static double? NullableNumber(double value) => double.IsNaN(value) ? null : value;

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    private sealed record ServingRow(TextBox NameBox, NumberBox WeightBox, Grid RowGrid);
}
