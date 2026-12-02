using Energize.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Controls;

public sealed partial class MealServingDialog : ContentDialog
{
    private readonly MealTemplate _meal;

    public string? ResultServingName { get; private set; }
    public double ResultQuantity { get; private set; } = 1;

    public MealServingDialog(
        MealTemplate meal,
        string? selectedServingName,
        double quantity = 1,
        string primaryButtonText = "Add")
    {
        InitializeComponent();
        _meal = meal;
        Title = meal.Title;
        PrimaryButtonText = primaryButtonText;
        DescriptionText.Text = $"Choose how much of {meal.Title} to add.";

        ServingBox.Items.Add(new ComboBoxItem { Content = $"Whole meal ({meal.TotalWeight:0.#} g)", Tag = null });
        foreach (var serving in meal.ParsedServingSizes)
            ServingBox.Items.Add(new ComboBoxItem { Content = $"{serving.Key} ({serving.Value:0.#} g)", Tag = serving.Key });
        ServingBox.SelectedItem = ServingBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(option => string.Equals(option.Tag?.ToString(), selectedServingName, StringComparison.Ordinal))
            ?? ServingBox.Items[0];
        QuantityBox.Value = double.IsNaN(quantity) || quantity <= 0 ? 1 : Math.Round(quantity, 2);
        ServingBox.SelectionChanged += (_, _) => UpdateSummary();
        QuantityBox.ValueChanged += (_, _) => UpdateSummary();
        UpdateSummary();
    }

    private void UpdateSummary()
    {
        var servingName = (ServingBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        var quantity = double.IsNaN(QuantityBox.Value) || QuantityBox.Value <= 0 ? 1 : QuantityBox.Value;
        var unitWeight = !string.IsNullOrWhiteSpace(servingName)
            ? _meal.ParsedServingSizes.GetValueOrDefault(servingName, _meal.TotalWeight)
            : _meal.TotalWeight;
        var totalWeight = unitWeight * quantity;
        var calories = _meal.TotalWeight > 0
            ? _meal.TotalCalories * totalWeight / _meal.TotalWeight
            : _meal.TotalCalories;
        var servingLabel = string.IsNullOrWhiteSpace(servingName) ? "whole meal" : servingName;
        SummaryText.Text = $"{quantity:0.##} × {servingLabel} · {totalWeight:0.#} g · {calories:0} kcal";
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var quantity = QuantityBox.Value;
        if (double.IsNaN(quantity) || quantity <= 0)
        {
            args.Cancel = true;
            ErrorText.Text = "Enter a positive number of servings.";
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        ResultServingName = (ServingBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        ResultQuantity = Math.Round(quantity, 2);
    }
}