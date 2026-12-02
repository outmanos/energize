using Energize.Models;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using System.Text;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.UI.Core;

namespace Energize.Controls;

public sealed class TrackedFoodSelectionEventArgs : EventArgs
{
    public TrackedFoodSelectionEventArgs(bool control, bool shift, bool contextMenu)
    {
        Control = control;
        Shift = shift;
        ContextMenu = contextMenu;
    }

    public bool Control { get; }
    public bool Shift { get; }
    public bool ContextMenu { get; }
}

public sealed partial class TrackedFoodCard : UserControl
{
    private readonly Brush _normalBorderBrush;
    private readonly Thickness _normalBorderThickness;
    private bool _isSelected;

    public FoodTracked Food { get; private set; } = new();
    public bool IsSelected => _isSelected;

    public event EventHandler? MinusRequested;
    public event EventHandler? PlusRequested;
    public event EventHandler<TrackedFoodSelectionEventArgs>? SelectionRequested;
    public event EventHandler? EditAmountRequested;
    public event EventHandler? Decrease10Requested;
    public event EventHandler? Increase10Requested;
    public event EventHandler? MoveUpRequested;
    public event EventHandler? MoveDownRequested;
    public event EventHandler? MoveToSelectedMealRequested;
    public event EventHandler? SetTimeRequested;
    public event EventHandler? CopyRequested;
    public event EventHandler? PasteRequested;
    public event EventHandler? CopyToNextDayRequested;
    public event EventHandler? CopyToDateRequested;
    public event EventHandler? RemoveRequested;

    public TrackedFoodCard()
    {
        InitializeComponent();
        _normalBorderBrush = CardBorder.BorderBrush;
        _normalBorderThickness = CardBorder.BorderThickness;
    }

    public void SetFood(FoodTracked food)
    {
        Food = food;
        AutomationProperties.SetName(this, food.Title);
        TitleText.Text = food.Title;
        TimeText.Text = food.TimeDisplay;
        DetailText.Text = food.MacroLine;
        CaloriesText.Text = food.CaloriesDisplay;
        AmountText.Text = food.AmountDisplay;
        var decreaseTip = !string.IsNullOrWhiteSpace(food.SelectedServingSize) &&
                          food.ParsedServingSizes.Count <= 1 &&
                          food.Amount <= 1.0001
            ? "Remove item"
            : string.IsNullOrWhiteSpace(food.SelectedServingSize)
                ? "Decrease portion by 10 g"
                : "Decrease serving";
        var increaseTip = string.IsNullOrWhiteSpace(food.SelectedServingSize)
            ? "Increase portion by 10 g"
            : "Increase serving";
        ToolTipService.SetToolTip(MinusButton, decreaseTip);
        ToolTipService.SetToolTip(PlusButton, increaseTip);
        ToolTipService.SetToolTip(AmountButton, "Edit amount or serving");
        AutomationProperties.SetName(MinusButton, decreaseTip);
        AutomationProperties.SetName(PlusButton, increaseTip);
        AutomationProperties.SetName(AmountButton, $"Edit amount or serving: {food.CaloriesDisplay}, {food.AmountDisplay}");
    }

    public void SetSelected(bool selected)
    {
        _isSelected = selected;
        SelectedCheck.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        CardBorder.BorderBrush = selected
            ? new SolidColorBrush(Windows.UI.Color.FromArgb(255, 0, 120, 212))
            : _normalBorderBrush;
        CardBorder.BorderThickness = selected ? new Thickness(2) : _normalBorderThickness;
    }

    private void CardBorder_DragStarting(UIElement sender, DragStartingEventArgs args)
    {
        args.Data.SetText("energize-tracked:" + Food.Id);
        args.Data.RequestedOperation = DataPackageOperation.Move | DataPackageOperation.Copy;
        args.Data.Properties.Title = Food.Title;
    }

    private void CardBorder_Tapped(object sender, TappedRoutedEventArgs e)
    {
        if (IsButtonSource(e.OriginalSource))
            return;

        SelectionRequested?.Invoke(this, new TrackedFoodSelectionEventArgs(IsKeyDown(VirtualKey.Control), IsKeyDown(VirtualKey.Shift), false));
        e.Handled = true;
    }

    private void CardBorder_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        SelectionRequested?.Invoke(this, new TrackedFoodSelectionEventArgs(IsKeyDown(VirtualKey.Control), IsKeyDown(VirtualKey.Shift), true));
        e.Handled = true;
    }

    private static bool IsKeyDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);

    private static bool IsButtonSource(object? source)
    {
        var current = source as DependencyObject;
        while (current is not null)
        {
            if (current is Button)
                return true;
            current = VisualTreeHelper.GetParent(current);
        }
        return false;
    }

    private void MinusButton_Click(object sender, RoutedEventArgs e) => MinusRequested?.Invoke(this, EventArgs.Empty);
    private void PlusButton_Click(object sender, RoutedEventArgs e) => PlusRequested?.Invoke(this, EventArgs.Empty);
    private void AmountButton_Click(object sender, RoutedEventArgs e) => EditAmountRequested?.Invoke(this, EventArgs.Empty);
    private void EditAmountItem_Click(object sender, RoutedEventArgs e) => EditAmountRequested?.Invoke(this, EventArgs.Empty);
    private void Decrease10Item_Click(object sender, RoutedEventArgs e) => Decrease10Requested?.Invoke(this, EventArgs.Empty);
    private void Increase10Item_Click(object sender, RoutedEventArgs e) => Increase10Requested?.Invoke(this, EventArgs.Empty);
    private void MoveUpItem_Click(object sender, RoutedEventArgs e) => MoveUpRequested?.Invoke(this, EventArgs.Empty);
    private void MoveDownItem_Click(object sender, RoutedEventArgs e) => MoveDownRequested?.Invoke(this, EventArgs.Empty);
    private void SetTimeItem_Click(object sender, RoutedEventArgs e) => SetTimeRequested?.Invoke(this, EventArgs.Empty);
    private void CopyItem_Click(object sender, RoutedEventArgs e) => CopyRequested?.Invoke(this, EventArgs.Empty);
    private void PasteItem_Click(object sender, RoutedEventArgs e) => PasteRequested?.Invoke(this, EventArgs.Empty);
    private void CopyToNextDayItem_Click(object sender, RoutedEventArgs e) => CopyToNextDayRequested?.Invoke(this, EventArgs.Empty);
    private void CopyToDateItem_Click(object sender, RoutedEventArgs e) => CopyToDateRequested?.Invoke(this, EventArgs.Empty);
    private void MoveToSelectedMealItem_Click(object sender, RoutedEventArgs e) => MoveToSelectedMealRequested?.Invoke(this, EventArgs.Empty);
    private void RemoveItem_Click(object sender, RoutedEventArgs e) => RemoveRequested?.Invoke(this, EventArgs.Empty);
}
