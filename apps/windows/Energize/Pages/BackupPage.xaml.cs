using System.Diagnostics;
using System.Globalization;
using Energize.Models;
using Energize.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using WinRT.Interop;

namespace Energize.Pages;

public sealed partial class BackupPage : Page
{
    public BackupPage()
    {
        InitializeComponent();
        Loaded += BackupPage_Loaded;
    }

    private void BackupPage_Loaded(object sender, RoutedEventArgs e) => ReloadStats();

    private void ReloadStats()
    {
        CustomCountText.Text = AppServices.Database.GetCustomFoodCount().ToString();
        TrackedCountText.Text = AppServices.Database.GetTrackedFoodCount().ToString();
        var tracking = AppServices.Database.GetTrackingSummary();
        TrackedDaysCountText.Text = tracking.DaysTracked.ToString(CultureInfo.CurrentCulture);
        FirstTrackedDayText.Text = tracking.FirstDay is null
            ? LocalizationService.Get("DatabaseNoTrackingData")
            : tracking.FirstDay.Value.ToString("d", LocalizationService.SystemCulture);
        DatabasePathText.Text = AppServices.Database.DatabasePath;
    }

    private async void ImportMerge_Click(object sender, RoutedEventArgs e) => await ImportBackupAsync(replace: false);

    private async void ImportReplace_Click(object sender, RoutedEventArgs e) => await ImportBackupAsync(replace: true);

    private async Task ImportBackupAsync(bool replace)
    {
        try
        {
            var picker = new FileOpenPicker();
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            picker.FileTypeFilter.Add(".json");
            picker.FileTypeFilter.Add(".aes");
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;

            var text = await FileIO.ReadTextAsync(file);
            var trimmed = text.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');

            if (!trimmed.StartsWith("{"))
            {
                var password = await PromptPasswordAsync("Decrypt backup");
                if (password is null)
                    return;

                try
                {
                    text = EncryptionService.Decrypt(text, password);
                }
                catch (InvalidDataException)
                {
                    throw new InvalidOperationException("Wrong password or invalid encrypted backup.");
                }
            }

            var backup = BackupJson.Deserialize<BackupData>(text);
            if (backup is null)
                throw new InvalidOperationException("The selected file is not a valid Energize backup.");

            if (replace)
            {
                var confirm = new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    Title = "Replace all local data?",
                    Content = "This deletes current foods, tracked entries and app state before importing the backup. This cannot be undone.",
                    PrimaryButtonText = "Replace",
                    CloseButtonText = "Cancel",
                    DefaultButton = ContentDialogButton.Close
                };

                if (await confirm.ShowThemedAsync() != ContentDialogResult.Primary)
                    return;
            }

            var result = AppServices.Database.ImportBackup(backup, replace);
            ReloadStats();
            AppServices.NotifyDataChanged();
            ShowStatus(
                $"{result.CustomFoodCount} foods and {result.TrackedFoodCount} tracked entries imported successfully.",
                InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            ShowStatus(ex.Message, InfoBarSeverity.Error);
        }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var backup = AppServices.Database.CreateBackup();
            var json = BackupJson.Serialize(backup);

            var picker = new FileSavePicker
            {
                SuggestedFileName = $"energize-backup-{DateTime.Now:yyyyMMdd-HHmm}"
            };
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            picker.FileTypeChoices.Add("Energize JSON backup", new List<string> { ".json" });

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            await FileIO.WriteTextAsync(file, json, UnicodeEncoding.Utf8);
            ShowStatus($"Backup exported to {file.Path}.", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            ShowStatus(ex.Message, InfoBarSeverity.Error);
        }
    }


    private async void ExportEncrypted_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var password = await PromptPasswordAsync("Encrypt backup");
            if (password is null)
                return;

            var backup = AppServices.Database.CreateBackup();
            var encrypted = EncryptionService.Encrypt(BackupJson.Serialize(backup), password);

            var picker = new FileSavePicker
            {
                SuggestedFileName = $"energize-backup-{DateTime.Now:yyyyMMdd-HHmm}"
            };
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            picker.FileTypeChoices.Add("Encrypted Energize backup", new List<string> { ".aes" });

            var file = await picker.PickSaveFileAsync();
            if (file is null)
                return;

            await FileIO.WriteTextAsync(file, encrypted, UnicodeEncoding.Utf8);
            ShowStatus($"Encrypted backup exported to {file.Path}.", InfoBarSeverity.Success);
        }
        catch (Exception ex)
        {
            ShowStatus(ex.Message, InfoBarSeverity.Error);
        }
    }

    private async Task<string?> PromptPasswordAsync(string title)
    {
        var passwordBox = new PasswordBox
        {
            Header = "Password",
            PlaceholderText = "Backup password"
        };

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = passwordBox,
            PrimaryButtonText = "Continue",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false
        };

        passwordBox.PasswordChanged += (_, _) =>
            dialog.IsPrimaryButtonEnabled = !string.IsNullOrEmpty(passwordBox.Password);

        return await dialog.ShowThemedAsync() == ContentDialogResult.Primary
            ? passwordBox.Password
            : null;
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

    private void ShowStatus(string message, InfoBarSeverity severity)
    {
        StatusInfoBar.Title = message;
        StatusInfoBar.Severity = severity;
        StatusInfoBar.IsOpen = true;
    }
}