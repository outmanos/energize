using Microsoft.Win32;

namespace Energize.Services;

public static class StartupService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Energize";
    private const string LegacyValueName = "EnergizeLite";

    public static event EventHandler? Changed;

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            if (key?.GetValue(ValueName) is string value && !string.IsNullOrWhiteSpace(value))
                return true;
            if (key?.GetValue(LegacyValueName) is not string legacyValue || string.IsNullOrWhiteSpace(legacyValue))
                return false;

            SetEnabled(true);
            using var writableKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true);
            writableKey?.DeleteValue(LegacyValueName, throwOnMissingValue: false);
            return true;
        }
    }


    public static void EnsureCurrentExecutableRegistration()
    {
        if (!IsEnabled)
            return;

        var executable = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(executable))
            return;

        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
        var currentValue = key?.GetValue(ValueName) as string;
        var expectedValue = $"\"{executable}\"";
        if (!string.Equals(currentValue, expectedValue, StringComparison.OrdinalIgnoreCase))
            SetEnabled(true);
    }
    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKeyPath, writable: true)
            ?? throw new InvalidOperationException("Could not open the Windows startup registry key.");

        if (enabled)
        {
            var executable = Environment.ProcessPath
                ?? throw new InvalidOperationException("Could not determine the application executable path.");
            key.SetValue(ValueName, $"\"{executable}\"", RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }

        Changed?.Invoke(null, EventArgs.Empty);
    }
}
