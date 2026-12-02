using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Energize.Services;

public sealed class SingleInstanceService : IDisposable
{
    private const string MutexName = @"Local\Energize.SingleInstance";
    private const int SW_RESTORE = 9;

    private readonly Mutex _mutex;

    public bool IsFirstInstance { get; }

    public SingleInstanceService()
    {
        _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
        IsFirstInstance = createdNew;
    }

    public static void BringExistingWindowToFront()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var window = FindWindow(null, "Energize");
            if (window != IntPtr.Zero)
            {
                ShowWindow(window, SW_RESTORE);
                SetForegroundWindow(window);
                return;
            }

            Thread.Sleep(100);
        }
    }

    public void Dispose()
    {
        if (IsFirstInstance)
        {
            try { _mutex.ReleaseMutex(); } catch { }
        }

        _mutex.Dispose();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindow(string? lpClassName, string lpWindowName);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
