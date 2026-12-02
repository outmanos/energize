using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Energize.Controls;

public sealed partial class MealEditorDialog : ContentDialog
{
    private readonly List<FoodTracked> _items = new();
    private readonly List<MealServingRow> _servingRows = new();
    private readonly MealTemplate? _existingMeal;

    public MealTemplate? ResultMeal { get; private set; }

    public MealEditorDialog(MealTemplate? existingMeal = null)
    {
        InitializeComponent();
        _existingMeal = existingMeal;
        Title = existingMeal is null ? "Create meal" : "Edit meal";
        AmountBox.Minimum = 0;
        AmountBox.Maximum = 100000;
        AmountBox.SmallChange = 1;
        FoodComboBox.ItemsSource = AppServices.Database.GetCustomFoods();

        if (existingMeal is not null)
        {
            MealTitleBox.Text = existingMeal.Title;
            foreach (var item in existingMeal.Items)
            {
                _items.Add(BackupJson.CloneTracked(item));
            }
        }
        else
        {
            MealTitleBox.Text = string.Empty;
        }

        if (existingMeal is not null)
        {
            foreach (var serving in existingMeal.ParsedServingSizes)
                AddServingRow(serving.Key, serving.Value);
        }

        RenderItems();
        UpdateTotalWeightText();
        if (FoodComboBox.Items.Count == 0)
            EmptyHint.Text = "Add some foods to My foods first.";
    }

    private void ContentDialog_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape)
            return;

        e.Handled = true;
        Hide();
    }

    private void DialogRoot_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Escape)
            return;

        e.Handled = true;
        Hide();
    }

    private void AddIngredient_Click(object sender, RoutedEventArgs e)
    {
        if (FoodComboBox.SelectedItem is not Food food)
        {
            ShowError("Choose a food to add.");
            return;
        }

        var amount = AmountBox.Value;
        if (double.IsNaN(amount) || amount <= 0)
        {
            ShowError("Enter a positive amount in grams.");
            return;
        }

        var item = BackupJson.CreateTracked(food, amount, 0, selectedServingSize: null);
        _items.Add(item);
        ErrorText.Visibility = Visibility.Collapsed;
        RenderItems();
    }

    private void RenderItems()
    {
        IngredientPanel.Children.Clear();
        EmptyHint.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        for (var index = 0; index < _items.Count; index++)
        {
            var item = _items[index];
            var row = new Grid { ColumnSpacing = 8, MinHeight = 48 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var label = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
            label.Children.Add(new TextBlock
            {
                Text = item.Title,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            var summary = new TextBlock
            {
                Text = RowSummary(item),
                FontSize = 11,
                Opacity = 0.65
            };
            label.Children.Add(summary);
            row.Children.Add(label);

            var amountBox = new NumberBox
            {
                Value = item.Amount,
                MinWidth = 0,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Minimum = 0.01,
                Maximum = 100000,
                SmallChange = 1,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
                VerticalAlignment = VerticalAlignment.Center
            };
            amountBox.TabIndex = 10 + index * 3;
            Grid.SetColumn(amountBox, 1);
            row.Children.Add(amountBox);

            var servingCombo = new ComboBox
            {
                MinWidth = 110,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center
            };
            servingCombo.Items.Add(new ComboBoxItem { Content = "grams", Tag = "__grams__" });
            foreach (var serving in item.ParsedServingSizes)
                servingCombo.Items.Add(new ComboBoxItem { Content = serving.Key, Tag = serving.Key });
            servingCombo.SelectedItem = servingCombo.Items
                .OfType<ComboBoxItem>()
                .FirstOrDefault(option => string.Equals(option.Tag?.ToString(), item.SelectedServingSize ?? "__grams__", StringComparison.Ordinal))
                ?? servingCombo.Items[0];
            servingCombo.TabIndex = 11 + index * 3;
            Grid.SetColumn(servingCombo, 2);
            row.Children.Add(servingCombo);

            servingCombo.SelectionChanged += (_, _) =>
            {
                var tag = (servingCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString();
                var gramAmount = item.CalculatedAmount;
                if (string.IsNullOrWhiteSpace(tag) || tag == "__grams__")
                {
                    item.SelectedServingSize = null;
                    item.Amount = Math.Round(gramAmount, 1);
                }
                else
                {
                    var servingWeight = item.ParsedServingSizes.GetValueOrDefault(tag, 1);
                    item.SelectedServingSize = tag;
                    item.Amount = Math.Round(gramAmount / servingWeight, 2);
                }
                amountBox.Value = item.Amount;
                summary.Text = RowSummary(item);
                UpdateTotalWeightText();
            };

            amountBox.ValueChanged += (_, args) =>
            {
                if (double.IsNaN(args.NewValue) || args.NewValue <= 0)
                    return;

                item.Amount = args.NewValue;
                summary.Text = RowSummary(item);
                UpdateTotalWeightText();
            };

            var remove = new Button
            {
                Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
                Width = 34,
                Height = 34,
                Padding = new Thickness(0),
                CornerRadius = new CornerRadius(17),
                VerticalAlignment = VerticalAlignment.Center
            };
            remove.TabIndex = 12 + index * 3;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(remove, "Remove ingredient");
            ToolTipService.SetToolTip(remove, "Remove ingredient");
            remove.Click += (_, _) =>
            {
                _items.Remove(item);
                RenderItems();
                UpdateTotalWeightText();
            };
            Grid.SetColumn(remove, 3);
            row.Children.Add(remove);
            IngredientPanel.Children.Add(row);
        }
    }

    private void AddServingButton_Click(object sender, RoutedEventArgs e) => AddServingRow(string.Empty, double.NaN);

    private void AddServingRow(string name, double weight)
    {
        var row = new Grid { ColumnSpacing = 8 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var nameBox = new TextBox
        {
            PlaceholderText = "Serving name",
            Text = name,
            TabIndex = 31 + _servingRows.Count * 3
        };
        row.Children.Add(nameBox);

        var weightBox = new NumberBox
        {
            Value = double.IsNaN(weight) ? double.NaN : weight,
            Minimum = 0.01,
            Maximum = 100000,
            SmallChange = 1,
            PlaceholderText = "Weight (g)",
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            TabIndex = 32 + _servingRows.Count * 3
        };
        Grid.SetColumn(weightBox, 1);
        row.Children.Add(weightBox);

        var remove = new Button
        {
            Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
            Width = 34,
            Height = 34,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(17),
            TabIndex = 33 + _servingRows.Count * 3
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(remove, "Remove meal serving");
        ToolTipService.SetToolTip(remove, "Remove meal serving");
        var servingRow = new MealServingRow(nameBox, weightBox, row);
        _servingRows.Add(servingRow);
        remove.Click += (_, _) =>
        {
            _servingRows.Remove(servingRow);
            ServingSizesPanel.Children.Remove(row);
            UpdateTotalWeightText();
        };
        Grid.SetColumn(remove, 2);
        row.Children.Add(remove);
        ServingSizesPanel.Children.Add(row);
    }

    private void UpdateTotalWeightText()
    {
        if (MealTotalWeightText is null)
            return;
        MealTotalWeightText.Text = $"Total: {_items.Sum(item => item.CalculatedAmount):0.#} g";
    }

    private sealed record MealServingRow(TextBox NameBox, NumberBox WeightBox, Grid RowGrid);
    private static string RowSummary(FoodTracked item) =>
        $"{item.CalculatedAmount:0.#} g · {item.TotalCalories:0} kcal · {item.TotalProtein:0.#} g protein";
    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var title = MealTitleBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(title))
        {
            ShowError("Give the meal a name.");
            args.Cancel = true;
            return;
        }

        if (_items.Count == 0)
        {
            ShowError("Add at least one ingredient.");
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
                ShowError("Each meal serving needs a name and a positive weight.");
                args.Cancel = true;
                return;
            }
            servingSizes[name] = weight;
        }

        ResultMeal = new MealTemplate
        {
            Id = _existingMeal?.Id ?? Guid.NewGuid().ToString(),
            Title = title,
            ServingSizes = BackupJson.SerializeServingSizes(servingSizes),
            Items = _items.Select(BackupJson.CloneTracked).ToList()
        };
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
