using System.Globalization;
using Energize.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace Energize.Controls;

public sealed partial class TrackedFoodEditDialog : ContentDialog
{
    private const string GramsTag = "__grams__";
    private readonly FoodTracked _food;
    private readonly Dictionary<string, double> _servingSizes;
    private bool _loading;

    public double ResultAmount { get; private set; }
    public string? ResultServingSize { get; private set; }
    public bool WasConfirmed { get; private set; }

    public TrackedFoodEditDialog(FoodTracked food)
    {
        InitializeComponent();
        _food = food;
        _servingSizes = food.ParsedServingSizes;
        FoodTitleText.Text = food.Title;
        AmountBox.Minimum = 0.01;
        AmountBox.Maximum = 1_000_000;
        AmountBox.SmallChange = 1;

        _loading = true;
        ServingComboBox.Items.Add(new ComboBoxItem { Content = "Grams", Tag = GramsTag });
        foreach (var serving in _servingSizes)
            ServingComboBox.Items.Add(new ComboBoxItem { Content = $"{serving.Key} ({serving.Value:0.#} g)", Tag = serving.Key });

        var selectedTag = string.IsNullOrWhiteSpace(food.SelectedServingSize) ? GramsTag : food.SelectedServingSize;
        ServingComboBox.SelectedItem = ServingComboBox.Items
            .OfType<ComboBoxItem>()
            .FirstOrDefault(item => string.Equals(item.Tag?.ToString(), selectedTag, StringComparison.Ordinal))
            ?? ServingComboBox.Items[0];
        AmountBox.Value = food.Amount;
        AmountBox.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(AmountBox_KeyDown), handledEventsToo: true);
        Opened += TrackedFoodEditDialog_Opened;
        _loading = false;
        UpdateEquivalent();
    }

    private async void TrackedFoodEditDialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        await Task.Delay(120);
        DispatcherQueue.TryEnqueue(() =>
        {
            var textBox = FindDescendant<TextBox>(AmountBox);
            if (textBox is not null)
            {
                textBox.Focus(FocusState.Programmatic);
                textBox.SelectAll();
                return;
            }
            AmountBox.Focus(FocusState.Programmatic);
        });
    }

    private void AmountBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            if (TryAccept())
                Hide();
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            Hide();
        }
    }

    private bool TryAccept()
    {
        var amount = AmountBox.Value;
        var amountTextBox = FindDescendant<TextBox>(AmountBox);
        if (amountTextBox is not null &&
            (double.TryParse(amountTextBox.Text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.CurrentCulture, out var typedAmount) ||
             double.TryParse(amountTextBox.Text, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out typedAmount)))
        {
            amount = typedAmount;
        }

        if (double.IsNaN(amount) || amount <= 0)
        {
            ErrorText.Text = "Enter a positive amount.";
            ErrorText.Visibility = Visibility.Visible;
            return false;
        }

        AmountBox.Value = amount;
        ResultAmount = amount;
        ResultServingSize = GetSelectedServingSize();
        WasConfirmed = true;
        return true;
    }

    private static T? FindDescendant<T>(DependencyObject parent) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is T match)
                return match;
            var nested = FindDescendant<T>(child);
            if (nested is not null)
                return nested;
        }
        return null;
    }

    private void ServingComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;

        if (GetSelectedServingSize() is null)
            AmountBox.Value = GetCurrentGramAmount();
        else
            AmountBox.Value = 1;

        UpdateEquivalent();
    }

    private void AmountBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (!_loading)
            UpdateEquivalent();
    }

    private void UpdateEquivalent()
    {
        var amount = double.IsNaN(AmountBox.Value) ? 0 : AmountBox.Value;
        var servingName = GetSelectedServingSize();
        var grams = servingName is null
            ? amount
            : amount * _servingSizes.GetValueOrDefault(servingName, 1);
        EquivalentText.Text = $"{grams:0.#} g total";
        AmountBox.Header = servingName is null ? "Amount (g)" : "Quantity";
        ErrorText.Visibility = Visibility.Collapsed;
    }

    private double GetCurrentGramAmount()
    {
        if (string.IsNullOrWhiteSpace(_food.SelectedServingSize))
            return _food.Amount;

        return _food.Amount * _servingSizes.GetValueOrDefault(_food.SelectedServingSize, 1);
    }

    private string? GetSelectedServingSize()
    {
        var tag = (ServingComboBox.SelectedItem as ComboBoxItem)?.Tag?.ToString();
        return string.IsNullOrWhiteSpace(tag) || tag == GramsTag ? null : tag;
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!TryAccept())
            args.Cancel = true;
    }
}
