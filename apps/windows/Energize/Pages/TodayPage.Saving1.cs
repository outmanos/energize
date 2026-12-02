using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private async Task SaveGroupAsMealV2Async(MealGroup group)
    {
        if (FindMatchingMealTemplateV2(group.Items) is not null)
            return;
        var title = await PromptMealNameV2Async("Save as meal", "Save these foods as a reusable meal.");
        if (title is null)
            return;
        var meal = CreateMealTemplateV2(title, group.Items);
        AppServices.Database.UpsertMeal(meal);
        AssignMealToGroupV2(group, meal);
        AppServices.NotifyDataChanged();
        ShowStatus($"Saved {meal.Title} to My meals.", InfoBarSeverity.Success);
    }

    private async Task SaveDayAsMealV2Async()
    {
        var items = GetSelectedFoods();
        if (items.Count == 0)
            items = _currentTracked.ToList();
        if (items.Count == 0)
        {
            ShowStatus("Track some foods first, then save them as a meal.", InfoBarSeverity.Informational);
            return;
        }

        var title = await PromptMealNameV2Async("Save as meal", "Give the meal a name so it is easy to find in My meals.");
        if (title is null)
            return;
        var meal = CreateMealTemplateV2(title, items);
        AppServices.Database.UpsertMeal(meal);
        var group = _mealGroups.FirstOrDefault(candidate =>
            candidate.Items.Count == items.Count &&
            candidate.Items.All(item => items.Any(selected => selected.Id == item.Id)));
        if (group is not null)
            AssignMealToGroupV2(group, meal);
        AppServices.NotifyDataChanged();
        ShowStatus($"Saved {meal.Title} to My meals.", InfoBarSeverity.Success);
    }
}
