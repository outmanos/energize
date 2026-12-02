using System.Runtime.InteropServices;
using Energize.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI;
using WinRT.Interop;

namespace Energize;

public sealed partial class MainWindow : Window
{
    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;
    private const int SW_RESTORE = 9;

    private readonly IntPtr _windowHandle;
    private readonly TrayIconService _trayIcon;
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _windowPlacementSaveTimer;
    private bool _exitRequested;
    private bool _isHiddenToTray;

    public bool IsHiddenToTray => _isHiddenToTray;

    public MainWindow()
    {
        App.Log("MainWindow InitializeComponent start");
        InitializeComponent();
        App.Log("MainWindow InitializeComponent complete");

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        try { AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico")); }
        catch (Exception ex) { App.Log("SetIcon failed: " + ex.Message); }

        AppWindow.Resize(new SizeInt32(1900, 1150));

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.SetBorderAndTitleBar(true, true);
        }

        if (Content is FrameworkElement root)
        {
            root.RequestedTheme = AppServices.Database.GetPreference("theme") switch
            {
                "light" => ElementTheme.Light,
                "dark" => ElementTheme.Dark,
                _ => ElementTheme.Default
            };
            root.ActualThemeChanged += (_, _) => ApplyTitleBarTheme(root.ActualTheme);
            ApplyTitleBarTheme(root.ActualTheme);
        }

        App.Log("Navigating to MainPage");
        RootFrame.Navigate(typeof(MainPage));
        App.Log("Navigation complete");

        _windowHandle = WindowNative.GetWindowHandle(this);
        _trayIcon = new TrayIconService(_windowHandle);
        _trayIcon.OpenRequested += (_, _) => DispatcherQueue.TryEnqueue(ShowFromTray);
        _trayIcon.NavigationRequested += (_, args) => DispatcherQueue.TryEnqueue(() =>
        {
            ShowFromTray();
            NavigateToTag(args.Tag);
        });
        _trayIcon.SettingsRequested += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            ShowFromTray();
            if (RootFrame.Content is MainPage mainPage)
                mainPage.NavigateToSettings();
        });
        _trayIcon.ExitRequested += (_, _) => DispatcherQueue.TryEnqueue(ExitApplication);
        _trayIcon.BackRequested += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (RootFrame.Content is MainPage mainPage)
                mainPage.NavigateBack();
        });
        _trayIcon.ForwardRequested += (_, _) => DispatcherQueue.TryEnqueue(() =>
        {
            if (RootFrame.Content is MainPage mainPage)
                mainPage.NavigateForward();
        });

        _windowPlacementSaveTimer = DispatcherQueue.CreateTimer();
        _windowPlacementSaveTimer.Interval = TimeSpan.FromMilliseconds(350);
        _windowPlacementSaveTimer.IsRepeating = false;
        _windowPlacementSaveTimer.Tick += (_, _) => SaveWindowPlacement();

        RestoreWindowPlacement();
        AppWindow.Changed += AppWindow_Changed;
        AppWindow.Closing += AppWindow_Closing;
    }
    private void ApplyTitleBarTheme(ElementTheme theme)
    {
        if (!AppWindowTitleBar.IsCustomizationSupported())
            return;

        var dark = theme == ElementTheme.Dark ||
                   (theme == ElementTheme.Default && Application.Current.RequestedTheme == ApplicationTheme.Dark);
        var titleBar = AppWindow.TitleBar;
        var foreground = dark ? Color.FromArgb(255, 255, 255, 255) : Color.FromArgb(255, 32, 32, 32);
        var inactiveForeground = dark ? Color.FromArgb(255, 180, 180, 180) : Color.FromArgb(255, 96, 96, 96);

        titleBar.BackgroundColor = Color.FromArgb(0, 0, 0, 0);
        titleBar.InactiveBackgroundColor = Color.FromArgb(0, 0, 0, 0);
        titleBar.ForegroundColor = foreground;
        titleBar.InactiveForegroundColor = inactiveForeground;
        titleBar.ButtonBackgroundColor = Color.FromArgb(0, 0, 0, 0);
        titleBar.ButtonInactiveBackgroundColor = Color.FromArgb(0, 0, 0, 0);
        titleBar.ButtonForegroundColor = foreground;
        titleBar.ButtonInactiveForegroundColor = inactiveForeground;
        titleBar.ButtonHoverBackgroundColor = dark ? Color.FromArgb(38, 255, 255, 255) : Color.FromArgb(20, 0, 0, 0);
        titleBar.ButtonHoverForegroundColor = foreground;
        titleBar.ButtonPressedBackgroundColor = dark ? Color.FromArgb(66, 255, 255, 255) : Color.FromArgb(34, 0, 0, 0);
        titleBar.ButtonPressedForegroundColor = foreground;
    }

    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args)
    {
        if (RootFrame.Content is MainPage mainPage)
            mainPage.ToggleNavigationPane();
    }
    public void NavigateToTag(string tag, object? parameter = null)
    {
        if (RootFrame.Content is MainPage mainPage)
            mainPage.NavigateToTag(tag, parameter);
    }

    public void HideToTray()
    {
        if (_exitRequested)
            return;

        App.Log("HideToTray requested.");
        SaveWindowPlacement();
        _trayIcon.EnsureVisible();
        ShowWindow(_windowHandle, SW_HIDE);
        _isHiddenToTray = true;
        _trayIcon.ShowMinimizedNotification();
        App.Log("Window hidden to tray.");
    }

    public void ShowFromTray()
    {
        App.Log("ShowFromTray requested.");
        ShowWindow(_windowHandle, SW_SHOW);
        ShowWindow(_windowHandle, SW_RESTORE);
        Activate();
        SetForegroundWindow(_windowHandle);
        _isHiddenToTray = false;
        App.Log("Window restored from tray.");
    }

    public void ExitApplication()
    {
        _exitRequested = true;
        _trayIcon.Dispose();
        Close();
    }

    private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (!args.DidPositionChange && !args.DidSizeChange)
            return;

        _windowPlacementSaveTimer.Stop();
        _windowPlacementSaveTimer.Start();
    }

    private void RestoreWindowPlacement()
    {
        var stored = AppServices.Database.GetPreference("windowPlacement");
        if (string.IsNullOrWhiteSpace(stored))
            return;

        var parts = stored.Split(',');
        if (parts.Length != 5 ||
            !int.TryParse(parts[0], out var left) ||
            !int.TryParse(parts[1], out var top) ||
            !int.TryParse(parts[2], out var width) ||
            !int.TryParse(parts[3], out var height) ||
            !int.TryParse(parts[4], out var showCmd))
            return;

        if (width <= 0 || height <= 0)
            return;

        var placement = new WINDOWPLACEMENT
        {
            length = Marshal.SizeOf<WINDOWPLACEMENT>(),
            showCmd = showCmd,
            rcNormalPosition = new RECT
            {
                Left = left,
                Top = top,
                Right = left + width,
                Bottom = top + height
            }
        };

        SetWindowPlacement(_windowHandle, ref placement);
    }

    private void SaveWindowPlacement()
    {
        try
        {
            var placement = new WINDOWPLACEMENT
            {
                length = Marshal.SizeOf<WINDOWPLACEMENT>()
            };

            if (!GetWindowPlacement(_windowHandle, ref placement))
                return;

            var rect = placement.rcNormalPosition;
            AppServices.Database.SetPreference(
                "windowPlacement",
                $"{rect.Left},{rect.Top},{rect.Right - rect.Left},{rect.Bottom - rect.Top},{placement.showCmd}");
        }
        catch
        {
            // Window placement is a convenience; never fail shutdown because of it.
        }
    }
    private void AppWindow_Closing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        App.Log($"Closing requested. exit={_exitRequested}, minimizeToTray={AppServices.MinimizeToTrayEnabled}.");
        SaveWindowPlacement();
        if (_exitRequested)
            return;

        if (!AppServices.MinimizeToTrayEnabled)
        {
            _exitRequested = true;
            _trayIcon.Dispose();
            return;
        }

        args.Cancel = true;
        HideToTray();
    }


    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPLACEMENT
    {
        public int length;
        public int flags;
        public int showCmd;
        public POINT ptMinPosition;
        public POINT ptMaxPosition;
        public RECT rcNormalPosition;
    }
    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);
}
