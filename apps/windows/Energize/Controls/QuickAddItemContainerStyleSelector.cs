using Energize.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Controls;

public sealed class QuickAddItemContainerStyleSelector : StyleSelector
{
    public Style? FoodStyle { get; set; }
    public Style? ActionsStyle { get; set; }

    protected override Style? SelectStyleCore(object item, DependencyObject container) =>
        item is QuickAddListItem { Food: null } ? ActionsStyle : FoodStyle;
}
