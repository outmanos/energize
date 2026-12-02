using System.Diagnostics;
using System.Globalization;
using Energize.Controls;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Energize.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _loading;
    private UpdateCheckResult? _availableUpdate;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += SettingsPage_Loaded;
        Unloaded += SettingsPage_Unloaded;
    }

    private void SettingsPage_Loaded(object sender, RoutedEventArgs e)
    {
        _loading = true;

        var theme = AppServices.Database.GetPreference("theme") ?? "system";
        var language = LocalizationService.Language;
        LanguageComboBox.SelectedIndex = language == LocalizationService.French ? 1 : 0;
        ThemeComboBox.SelectedIndex = theme switch
        {
            "light" => 1,
            "dark" => 2,
            _ => 0
        };

        StartupService.Changed -= StartupService_Changed;
        StartupService.Changed += StartupService_Changed;
        StartWithWindowsToggle.IsOn = StartupService.IsEnabled;
        MinimizeToTrayToggle.IsOn = AppServices.MinimizeToTrayEnabled;
        CiqualToggle.IsOn = AppServices.CiqualSearchEnabled;
        SwissToggle.IsOn = AppServices.SwissSearchEnabled;
        OpenFoodFactsToggle.IsOn = AppServices.OpenFoodFactsSearchEnabled;
        MealGroupingToggle.IsOn = AppServices.MealGroupingEnabled;
        ShowGreetingToggle.IsOn = AppServices.ShowGreetingEnabled;

        _loading = false;

        LocalizeAboutDescription();
        LocalizeAboutVersion();
        DatabasePathText.Text = AppServices.Database.DatabasePath;
        CustomCountText.Text = AppServices.Database.GetCustomFoodCount().ToString();
        TrackedCountText.Text = AppServices.Database.GetTrackedFoodCount().ToString();
        var tracking = AppServices.Database.GetTrackingSummary();
        TrackedDaysCountText.Text = tracking.DaysTracked.ToString(CultureInfo.CurrentCulture);
        FirstTrackedDayText.Text = tracking.FirstDay is null
            ? LocalizationService.Get("DatabaseNoTrackingData")
            : tracking.FirstDay.Value.ToString("d", LocalizationService.SystemCulture);
    }

    private void LocalizeAboutVersion()
    {
        var version = typeof(SettingsPage).Assembly.GetName().Version;
        var displayVersion = version is null
            ? "1.0.0"
            : $"{version.Major}.{version.Minor}.{Math.Max(0, version.Build)}";
        AboutVersionText.Text = string.Format(
            CultureInfo.CurrentCulture,
            LocalizationService.Get("SettingsPage_37.Text"),
            displayVersion);
    }
    private void LocalizeAboutDescription()
    {
        AboutDescriptionText.Inlines.Clear();
        AboutDescriptionText.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run
        {
            Text = LocalizationService.Get("AboutLead")
        });

        var link = new Microsoft.UI.Xaml.Documents.Hyperlink
        {
            NavigateUri = new Uri("https://codeberg.org/epinez/Energize")
        };
        link.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run
        {
            Text = LocalizationService.Get("AboutAndroidApp")
        });
        AboutDescriptionText.Inlines.Add(link);
        AboutDescriptionText.Inlines.Add(new Microsoft.UI.Xaml.Documents.Run
        {
            Text = "."
        });
    }
    private void SettingsPage_Unloaded(object sender, RoutedEventArgs e)
    {
        StartupService.Changed -= StartupService_Changed;
    }

    private void StartupService_Changed(object? sender, EventArgs e)
    {
        if (_loading)
            return;

        _loading = true;
        StartWithWindowsToggle.IsOn = StartupService.IsEnabled;
        _loading = false;
    }

    private void LanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LanguageComboBox.SelectedItem is not ComboBoxItem item)
            return;

        var language = item.Tag?.ToString() ?? LocalizationService.English;
        AppServices.Database.SetPreference("language", language);
        LanguageInfoBar.Title = LocalizationService.Get("LanguageRestart");
        LanguageInfoBar.Severity = InfoBarSeverity.Informational;
        LanguageInfoBar.IsOpen = true;
    }

    private void RestartForLanguageButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _ = Microsoft.Windows.AppLifecycle.AppInstance.Restart(string.Empty);
            return;
        }
        catch
        {
        }

        try
        {
            var executable = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(executable))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = $"/c ping 127.0.0.1 -n 3 > nul & start \"\" \"{executable}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                Application.Current.Exit();
            }
        }
        catch
        {
        }
    }
    private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeComboBox.SelectedItem is not ComboBoxItem item)
            return;

        var tag = item.Tag?.ToString() ?? "system";
        AppServices.Database.SetPreference("theme", tag);
        ThemeService.ApplyTheme(tag);
    }


    private void CiqualToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        AppServices.CiqualSearchEnabled = CiqualToggle.IsOn;
    }

    private void SwissToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        AppServices.SwissSearchEnabled = SwissToggle.IsOn;
    }

    private async void OpenFoodFactsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        if (OpenFoodFactsToggle.IsOn)
        {
            var consent = new OnlineSourceConsentDialog { XamlRoot = XamlRoot };
            if (await consent.ShowThemedAsync() != ContentDialogResult.Primary)
            {
                _loading = true;
                OpenFoodFactsToggle.IsOn = false;
                _loading = false;
                return;
            }
        }

        AppServices.OpenFoodFactsSearchEnabled = OpenFoodFactsToggle.IsOn;
    }

    private void ShowGreetingToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        AppServices.ShowGreetingEnabled = ShowGreetingToggle.IsOn;
    }
    private void MealGroupingToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        AppServices.MealGroupingEnabled = MealGroupingToggle.IsOn;
    }
    private void StartWithWindowsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        StartupService.SetEnabled(StartWithWindowsToggle.IsOn);
    }

    private void MinimizeToTrayToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
            return;

        AppServices.MinimizeToTrayEnabled = MinimizeToTrayToggle.IsOn;
    }



    private async void DownloadUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_availableUpdate is null)
            return;

        CheckForUpdatesButton.IsEnabled = false;
        DownloadUpdateButton.IsEnabled = false;
        OpenReleaseButton.IsEnabled = false;
        UpdateDownloadProgressBar.Value = 0;
        UpdateDownloadProgressBar.IsIndeterminate = _availableUpdate.DownloadSize is null;
        UpdateDownloadProgressBar.Visibility = Visibility.Visible;
        UpdateInfoBar.Severity = InfoBarSeverity.Informational;
        UpdateInfoBar.Title = LocalizationService.Get("UpdateDownloadingTitle");
        UpdateInfoBar.Message = string.Empty;
        UpdateInfoBar.IsOpen = true;

        var progress = new Progress<double>(value =>
        {
            if (value < 0)
                return;
            UpdateDownloadProgressBar.IsIndeterminate = false;
            UpdateDownloadProgressBar.Value = value * 100;
        });

        try
        {
            var installerPath = await UpdateService.DownloadInstallerAsync(_availableUpdate, progress);
            UpdateInfoBar.Severity = InfoBarSeverity.Success;
            UpdateInfoBar.Title = LocalizationService.Get("UpdateDownloadedTitle");
            UpdateInfoBar.Message = LocalizationService.Get("UpdateDownloadedMessage");
            Process.Start(new ProcessStartInfo
            {
                FileName = installerPath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            UpdateInfoBar.Severity = InfoBarSeverity.Error;
            UpdateInfoBar.Title = LocalizationService.Get("UpdateDownloadFailedTitle");
            UpdateInfoBar.Message = ex.Message;
        }
        finally
        {
            UpdateDownloadProgressBar.Visibility = Visibility.Collapsed;
            CheckForUpdatesButton.IsEnabled = true;
            DownloadUpdateButton.IsEnabled = true;
            OpenReleaseButton.IsEnabled = true;
        }
    }
    private async void CheckForUpdates_Click(object sender, RoutedEventArgs e)
    {
        CheckForUpdatesButton.IsEnabled = false;
        OpenReleaseButton.Visibility = Visibility.Collapsed;
        DownloadUpdateButton.Visibility = Visibility.Collapsed;
        DownloadUpdateButton.IsEnabled = true;
        OpenReleaseButton.IsEnabled = true;
        UpdateDownloadProgressBar.Visibility = Visibility.Collapsed;
        _availableUpdate = null;
        UpdateInfoBar.Severity = InfoBarSeverity.Informational;
        UpdateInfoBar.Title = "Checking for updates…";
        UpdateInfoBar.Message = string.Empty;
        UpdateInfoBar.IsOpen = true;

        try
        {
            var result = await UpdateService.CheckForUpdatesAsync();
            UpdateInfoBar.Severity = result.Succeeded
                ? (result.UpdateAvailable ? InfoBarSeverity.Success : InfoBarSeverity.Informational)
                : InfoBarSeverity.Warning;
            UpdateInfoBar.Title = result.Message;
            UpdateInfoBar.Message = $"Current version: {result.CurrentVersion}";
            if (result.UpdateAvailable && !string.IsNullOrWhiteSpace(result.ReleaseUrl))
            {
                OpenReleaseButton.NavigateUri = new Uri(result.ReleaseUrl);
                OpenReleaseButton.Visibility = Visibility.Visible;
                if (!string.IsNullOrWhiteSpace(result.DownloadUrl))
                {
                    _availableUpdate = result;
                    DownloadUpdateButton.Visibility = Visibility.Visible;
                }
            }
        }
        finally
        {
            CheckForUpdatesButton.IsEnabled = true;
        }
    }
    private async void ShowIntroduction_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new IntroductionDialog(isReplay: true) { XamlRoot = XamlRoot };
        await dialog.ShowThemedAsync();
    }
    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        var path = AppServices.Database.DatabasePath;
        if (File.Exists(path))
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"")
            {
                UseShellExecute = true
            });
        }
        else
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            Process.Start(new ProcessStartInfo("explorer.exe", Path.GetDirectoryName(path)!)
            {
                UseShellExecute = true
            });
        }
    }
}
