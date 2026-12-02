using Windows.UI;
using Energize.Controls;
using Energize.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private Border CreateMealGroupV2(MealGroup group)
    {
        var contentPanel = new StackPanel { Spacing = 5 };
        foreach (var food in group.Items)
            contentPanel.Children.Add(CreateTrackedCardV2(food, group));

        var chevron = new FontIcon { Glyph = _collapsedMealKeys.Contains(group.Key) ? "\uE76C" : "\uE70D", FontSize = 12 };
        var toggleButton = new Button
        {
            Width = 28, Height = 28, Padding = new Thickness(0), CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)), BorderThickness = new Thickness(0),
            Content = chevron, VerticalAlignment = VerticalAlignment.Top
        };
        AutomationProperties.SetName(toggleButton, $"Toggle {group.DisplayName}");
        ToolTipService.SetToolTip(toggleButton, _collapsedMealKeys.Contains(group.Key) ? "Expand meal" : "Collapse meal");

        var headerText = new TextBlock
        {
            Text = group.DisplayName + (group.IsChanged ? " *" : string.Empty),
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center
        };
        var itemCount = new TextBlock
        {
            Text = $"{group.Items.Count} items", FontSize = 11, Opacity = 0.65, VerticalAlignment = VerticalAlignment.Center
        };
        var calories = new TextBlock
        {
            Text = $"{group.TotalCalories:0} kcal", FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Opacity = 0.8, VerticalAlignment = VerticalAlignment.Center
        };
        var labelPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        labelPanel.Children.Add(new FontIcon
        {
            Glyph = "\uE8D4", FontSize = 13,
            Foreground = new SolidColorBrush(Color.FromArgb(255, 0, 120, 212)),
            VerticalAlignment = VerticalAlignment.Center
        });
        labelPanel.Children.Add(headerText);
        labelPanel.Children.Add(itemCount);

        var headerContent = new Grid { Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)) };
        headerContent.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerContent.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerContent.Children.Add(labelPanel);
        Grid.SetColumn(calories, 1);
        headerContent.Children.Add(calories);

        var headerButton = new Button
        {
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Content = headerContent
        };
        AutomationProperties.SetName(headerButton, $"{group.DisplayName}{(group.IsChanged ? " *" : string.Empty)}, {group.Items.Count} items, {group.TotalCalories:0} calories. Select as meal target.");
        ToolTipService.SetToolTip(headerButton, group.IsChanged
            ? "This meal has changed from its saved template. Use Add to my meals to save it as a new template."
            : "Select this meal as the add target");
        headerButton.AllowDrop = true;
        headerButton.DragOver += MealGroup_DragOverV2;
        headerButton.Drop += async (_, args) => await MealGroup_DropV2Async(args, group);

        var header = new Grid { Padding = new Thickness(4, 2, 4, 5), Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.Children.Add(toggleButton);
        Grid.SetColumn(headerButton, 1);
        header.Children.Add(headerButton);
        var groupBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(18, 128, 128, 128)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(62, 128, 128, 128)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16),
            Padding = new Thickness(8, 8, 8, 2), Margin = new Thickness(0, 3, 0, 12),
            AllowDrop = true, Child = new StackPanel { Children = { header, contentPanel } }
        };

        if (_collapsedMealKeys.Contains(group.Key))
            contentPanel.Visibility = Visibility.Collapsed;

        toggleButton.Click += (_, args) =>
        {
            if (_collapsedMealKeys.Remove(group.Key))
            {
                contentPanel.Visibility = Visibility.Visible;
                chevron.Glyph = "\uE70D";
                ToolTipService.SetToolTip(toggleButton, "Collapse meal");
            }
            else
            {
                _collapsedMealKeys.Add(group.Key);
                contentPanel.Visibility = Visibility.Collapsed;
                chevron.Glyph = "\uE76C";
                ToolTipService.SetToolTip(toggleButton, "Expand meal");
            }
        };

        headerButton.Click += (_, _) => ActivateMealGroupV2(group);
        groupBorder.RightTapped += (_, args) => { args.Handled = true; ActivateMealGroupV2(group); };
        groupBorder.ContextFlyout = CreateMealContextFlyoutV2(group);
        groupBorder.DragOver += MealGroup_DragOverV2;
        groupBorder.Drop += async (_, args) => await MealGroup_DropV2Async(args, group);
        _mealGroupBorders[group.Key] = groupBorder;
        return groupBorder;
    }
}
