using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private MenuFlyout CreateMealContextFlyoutV2(MealGroup group)
    {
        var menu = new MenuFlyout();
        var addToMeals = new MenuFlyoutItem { Text = "Add to my meals" };
        var matchingTemplate = FindMatchingMealTemplateV2(group.Items);
        addToMeals.IsEnabled = matchingTemplate is null;
        ToolTipService.SetToolTip(addToMeals, matchingTemplate is null
            ? "Save these foods as a reusable meal."
            : "Already saved in My meals.");
        addToMeals.Click += async (_, _) => await SaveGroupAsMealV2Async(group);
        menu.Items.Add(addToMeals);

        var templateForServing = !string.IsNullOrWhiteSpace(group.TemplateId)
            ? _mealTemplates.FirstOrDefault(template => template.Id == group.TemplateId)
            : matchingTemplate;
        var changeServing = new MenuFlyoutItem { Text = "Change serving…" };
        changeServing.IsEnabled = templateForServing is not null &&
                                   templateForServing.ParsedServingSizes.Count > 0;
        changeServing.Click += async (_, _) =>
        {
            if (templateForServing is not null)
                await ChangeMealServingV2Async(group, templateForServing);
        };
        menu.Items.Add(changeServing);
        menu.Items.Add(new MenuFlyoutSeparator());

        var copy = new MenuFlyoutItem { Text = "Copy" };
        copy.Click += (_, _) => CopyFoodsV2(group.Items.ToList(), "meal");
        menu.Items.Add(copy);

        var copyToday = new MenuFlyoutItem { Text = "Copy to today" };
        copyToday.Click += (_, _) => CopyFoodsToDateV2(group.Items.ToList(), DateTime.Today);
        menu.Items.Add(copyToday);

        var copyDate = new MenuFlyoutItem { Text = "Copy to date…" };
        copyDate.Click += async (_, _) => await CopyFoodsToDateDialogV2Async(group.Items.ToList());
        menu.Items.Add(copyDate);

        var moveDate = new MenuFlyoutItem { Text = "Move to date…" };
        moveDate.Click += async (_, _) => await MoveFoodsToDateDialogV2Async(group.Items.ToList());
        menu.Items.Add(moveDate);

        var setTime = new MenuFlyoutItem { Text = "Set time…" };
        setTime.Click += async (_, _) => await SetFoodsTimeV2Async(group.Items.ToList());
        menu.Items.Add(setTime);

        menu.Items.Add(new MenuFlyoutSeparator());
        var delete = new MenuFlyoutItem { Text = "Delete" };
        delete.Click += (_, _) => RemoveTrackedBatchV2(group.Items.ToList());
        menu.Items.Add(delete);
        return menu;
    }
}
