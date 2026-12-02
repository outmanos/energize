using Energize.Controls;
using Energize.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class TodayPage
{
    private TrackedFoodCard CreateTrackedCardV2(FoodTracked food, MealGroup group)
    {
        var card = new TrackedFoodCard();
        card.SetFood(food);
        card.SetSelected(_selectedTrackedIds.Contains(food.Id));
        card.MinusRequested += (_, _) => ChangeAmountV2(food, -1);
        card.PlusRequested += (_, _) => ChangeAmountV2(food, 1);
        card.SelectionRequested += Card_SelectionRequestedV2;
        card.EditAmountRequested += async (_, _) => await EditTrackedAmountV2Async(food);
        card.Decrease10Requested += (_, _) => FineTuneGramsV2(food, -10);
        card.Increase10Requested += (_, _) => FineTuneGramsV2(food, 10);
        card.MoveUpRequested += (_, _) => MoveTrackedOrderV2(food, -1);
        card.MoveDownRequested += (_, _) => MoveTrackedOrderV2(food, 1);
        card.SetTimeRequested += async (_, _) => await SetFoodsTimeV2Async(GetSelectionForCard(food).ToList());
        card.CopyRequested += (_, _) => CopyFoodsV2(GetSelectionForCard(food).ToList(), "tracked foods");
        card.PasteRequested += async (_, _) => await PasteTrackedFoodsV2Async();
        card.CopyToNextDayRequested += (_, _) => CopyFoodsToDateV2(GetSelectionForCard(food).ToList(), _selectedDate.AddDays(1));
        card.CopyToDateRequested += async (_, _) => await CopyFoodsToDateDialogV2Async(GetSelectionForCard(food).ToList());
        card.RemoveRequested += (_, _) => RemoveTrackedBatchV2(new[] { food });
        card.MoveToSelectedMealRequested += (_, _) => MoveTrackedToActiveMealV2(food);
        card.AddHandler(UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler(Card_PointerPressed), true);
        card.AddHandler(UIElement.PointerMovedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler(Card_PointerMoved), true);
        card.AddHandler(UIElement.PointerReleasedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler(Card_PointerReleased), true);
        card.AddHandler(UIElement.PointerCanceledEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler(Card_PointerCanceled), true);
        card.AddHandler(UIElement.PointerCaptureLostEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler(Card_PointerCaptureLost), true);
        card.AllowDrop = true;
        card.DragOver += Card_DragOverV2;
        card.Drop += async (_, args) => await Card_DropV2Async(args, card, group);
        _trackedCards[food.Id] = card;
        return card;
    }
}
