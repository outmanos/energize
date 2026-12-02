using System.Text;
using Energize.Services;
using Microsoft.UI.Xaml;

namespace Energize;

public partial class App : Application
{
    public static MainWindow? MainWindow { get; private set; }
    private static readonly string StartupLog = Path.Combine(Path.GetTempPath(), "Energize-startup.log");
    private static readonly SingleInstanceService SingleInstance = new();

    public App()
    {
        try
        {
            File.WriteAllText(StartupLog, string.Empty);
            Log("App constructor start");

            if (!SingleInstance.IsFirstInstance)
            {
                Log("Another instance is already running; showing its window.");
                SingleInstanceService.BringExistingWindowToFront();
                Environment.Exit(0);
                return;
            }

            AppServices.Initialize();
            InitializeComponent();
            Log("App constructor complete");
        }
        catch (Exception ex)
        {
            Log("App constructor failed: " + ex);
            throw;
        }
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            Log("OnLaunched start");
            MainWindow = new MainWindow();
            Log("MainWindow constructed");

            var startMinimized = AppServices.MinimizeToTrayEnabled && Environment.GetCommandLineArgs()
                .Any(arg => string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));

            if (startMinimized)
            {
                Log("Starting minimized to tray");
                MainWindow.Activate();
                MainWindow.HideToTray();
            }
            else
            {
                MainWindow.Activate();
            }

            Log("MainWindow activated");
        }
        catch (Exception ex)
        {
            Log("OnLaunched failed: " + ex);
            throw;
        }
    }

    public static void Log(string message)
    {
        try
        {
            File.AppendAllText(StartupLog, $"{DateTime.Now:O} {message}{Environment.NewLine}", Encoding.UTF8);
        }
        catch { }
    }
}
