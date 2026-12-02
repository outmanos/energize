using Energize.Controls;
using Energize.Pages;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace Energize;

public sealed partial class MainPage : Page
{
    private bool _introductionShown;
    private object? _pendingNavigationParameter;
    private readonly List<string> _navigationHistory = new();
    private int _historyIndex = -1;
    private bool _navigatingHistory;

    public MainPage()
    {
        InitializeComponent();
        AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(MainPage_KeyDown), handledEventsToo: true);
        Loaded += MainPage_Loaded;
    }

    private async void MainPage_Loaded(object sender, RoutedEventArgs e)
    {
        if (_introductionShown || AppServices.Database.GetCompletedIntroductionVersion() is not null)
            return;

        _introductionShown = true;
        var dialog = new IntroductionDialog { XamlRoot = XamlRoot };
        await dialog.ShowThemedAsync();
    }


    private void MainPage_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (FocusManager.GetFocusedElement(XamlRoot) is TextBox or PasswordBox or ComboBox or NumberBox)
            return;

        var alt = Microsoft.UI.Input.InputKeyboardSource
            .GetKeyStateForCurrentThread(VirtualKey.Menu)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

        if (e.Key == VirtualKey.Left && alt)
        {
            e.Handled = true;
            NavigateHistory(-1);
        }
        else if (e.Key == VirtualKey.Right && alt)
        {
            e.Handled = true;
            NavigateHistory(1);
        }
        else if (e.Key == VirtualKey.GoBack)
        {
            e.Handled = true;
            NavigateHistory(-1);
        }
        else if (e.Key == VirtualKey.GoForward)
        {
            e.Handled = true;
            NavigateHistory(1);
        }
    }
    private void NavigateHistory(int direction)
    {
        if (_navigationHistory.Count == 0)
            return;

        var targetIndex = Math.Clamp(_historyIndex + direction, 0, _navigationHistory.Count - 1);
        if (targetIndex == _historyIndex)
            return;

        _historyIndex = targetIndex;
        _navigatingHistory = true;
        try
        {
            var tag = _navigationHistory[_historyIndex];
            if (tag == "settings")
            {
                ContentFrame.Navigate(typeof(SettingsPage));
                NavView.SelectedItem = NavView.SettingsItem;
                return;
            }

            var item = NavView.MenuItems.OfType<NavigationViewItem>()
                .FirstOrDefault(candidate => string.Equals(candidate.Tag?.ToString(), tag, StringComparison.Ordinal));
            if (item is not null)
                NavView.SelectedItem = item;
        }
        finally
        {
            _navigatingHistory = false;
        }
    }

    private void RecordHistory(string tag)
    {
        if (_navigatingHistory)
            return;

        if (_historyIndex < _navigationHistory.Count - 1)
            _navigationHistory.RemoveRange(_historyIndex + 1, _navigationHistory.Count - _historyIndex - 1);
        if (_navigationHistory.Count == 0 || _navigationHistory[^1] != tag)
            _navigationHistory.Add(tag);
        _historyIndex = _navigationHistory.Count - 1;
    }

    public void NavigateToTag(string tag, object? parameter = null)
    {
        var item = NavView.MenuItems
            .OfType<NavigationViewItem>()
            .FirstOrDefault(i => string.Equals(i.Tag?.ToString(), tag, StringComparison.Ordinal));
        if (item is null)
            return;

        _pendingNavigationParameter = parameter;
        if (ReferenceEquals(NavView.SelectedItem, item))
        {
            var page = PageForTag(tag);
            ContentFrame.Navigate(page, parameter);
            _pendingNavigationParameter = null;
        }
        else
        {
            NavView.SelectedItem = item;
        }
    }

    private static Type PageForTag(string tag) => tag switch
    {
        "today" => typeof(TodayPage),
        "search" => typeof(SearchPage),
        "foods" => typeof(FoodsPage),
        "meals" => typeof(MealsPage),
        "profile" => typeof(ProfilePage),
        "backup" => typeof(BackupPage),
        _ => typeof(TodayPage)
    };




    public void NavigateBack() => NavigateHistory(-1);

    public void NavigateForward() => NavigateHistory(1);
    public void NavigateToSettings()
    {
        NavView.SelectedItem = NavView.SettingsItem;
    }
    public void ToggleNavigationPane()
    {
        NavView.IsPaneOpen = !NavView.IsPaneOpen;
    }
    private void NavView_Loaded(object sender, RoutedEventArgs e)
    {
        if (NavView.SettingsItem is NavigationViewItem settingsItem)
        {
            var settingsLabel = LocalizationService.Get("NavSettings");
            settingsItem.Content = settingsLabel;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(settingsItem, settingsLabel);
        }
        NavView.SelectedItem = NavView.MenuItems[0];
        NavView.IsPaneOpen = true;
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            RecordHistory("settings");
            ContentFrame.Navigate(typeof(SettingsPage));
            return;
        }

        if (args.SelectedItem is NavigationViewItem item)
        {
            var tag = item.Tag?.ToString() ?? "today";
            RecordHistory(tag);
            var page = PageForTag(tag);
            var parameter = _pendingNavigationParameter;
            _pendingNavigationParameter = null;
            if (ContentFrame.CurrentSourcePageType != page || parameter is not null)
                ContentFrame.Navigate(page, parameter);
        }
    }
}