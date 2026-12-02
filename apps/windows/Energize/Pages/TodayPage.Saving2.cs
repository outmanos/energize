using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private async Task<string?> PromptMealNameV2Async(string title, string description)
    {
        var nameBox = new TextBox { Header = "Meal name", PlaceholderText = "e.g. Chicken salad" };
        var error = new TextBlock
        {
            Text = "Enter a name.", FontSize = 12,
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 196, 43, 28)),
            Visibility = Visibility.Collapsed
        };
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(new TextBlock { Text = description, TextWrapping = TextWrapping.Wrap });
        content.Children.Add(nameBox);
        content.Children.Add(error);
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot, Title = title, Content = content,
            PrimaryButtonText = "Save", CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        dialog.PrimaryButtonClick += (_, args) =>
        {
            if (!string.IsNullOrWhiteSpace(nameBox.Text))
                return;
            args.Cancel = true;
            error.Visibility = Visibility.Visible;
            nameBox.Focus(FocusState.Programmatic);
        };
        return await dialog.ShowThemedAsync() == ContentDialogResult.Primary ? nameBox.Text.Trim() : null;
    }

    private static MealTemplate CreateMealTemplateV2(string title, IEnumerable<FoodTracked> items)
    {
        var templateItems = items.Select((item, index) =>
        {
            var clone = BackupJson.CloneTracked(item);
            clone.Id = Guid.NewGuid().ToString();
            clone.MealGroupId = null;
            clone.MealGroupTitle = null;
            clone.MealGroupInstanceId = null;
            clone.MealSortOrder = index * 10.0;
            clone.DateAdded = 0;
            clone.DateEaten = 0;
            return clone;
        }).ToList();
        return new MealTemplate { Id = Guid.NewGuid().ToString(), Title = title, Items = templateItems };
    }

    private void AssignMealToGroupV2(MealGroup group, MealTemplate meal)
    {
        var instanceId = EnsureGroupInstanceV2(group);
        foreach (var item in group.Items)
        {
            item.MealGroupId = meal.Id;
            item.MealGroupTitle = meal.Title;
            item.MealGroupInstanceId = instanceId;
            AppServices.Database.UpsertTrackedFood(item);
        }
        _activeMealKey = "instance:" + instanceId;
    }
}
