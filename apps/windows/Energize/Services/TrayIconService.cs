using System.Runtime.InteropServices;

namespace Energize.Services;

public sealed class TrayNavigationRequestedEventArgs : EventArgs
{
    public TrayNavigationRequestedEventArgs(string tag) => Tag = tag;
    public string Tag { get; }
}

public sealed class TrayIconService : IDisposable
{
    private const int WM_APP = 0x8000;
    private const int WM_TRAYICON = WM_APP + 1;
    private const int WM_CONTEXTMENU = 0x007B;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_XBUTTONUP = 0x020C;
    private const int WM_APPCOMMAND = 0x0319;
    private const int APPCOMMAND_BROWSER_BACKWARD = 1;
    private const int APPCOMMAND_BROWSER_FORWARD = 2;
    private const int XBUTTON1 = 1;
    private const int XBUTTON2 = 2;

    private const int NIM_ADD = 0;
    private const int NIM_MODIFY = 1;
    private const int NIM_DELETE = 2;

    private const int NIF_MESSAGE = 0x00000001;
    private const int NIF_ICON = 0x00000002;
    private const int NIF_TIP = 0x00000004;
    private const int NIF_INFO = 0x00000010;

    private const int NIIF_INFO = 0x00000001;

    private const int MF_STRING = 0x00000000;
    private const int MF_SEPARATOR = 0x00000800;

    private const int TPM_RETURNCMD = 0x0100;
    private const int TPM_RIGHTBUTTON = 0x0002;

    private const int IMAGE_ICON = 1;
    private const int LR_LOADFROMFILE = 0x0010;

    private readonly IntPtr _windowHandle;
    private readonly SUBCLASSPROC _subclassProc;
    private readonly IntPtr _iconHandle;
    private readonly uint _trayId = 1;
    private bool _disposed;
    private DateTime _lastMouseNavigationUtc = DateTime.MinValue;

    public event EventHandler? OpenRequested;
    public event EventHandler<TrayNavigationRequestedEventArgs>? NavigationRequested;
    public event EventHandler? SettingsRequested;
    public event EventHandler? ExitRequested;
    public event EventHandler? BackRequested;
    public event EventHandler? ForwardRequested;

    public TrayIconService(IntPtr windowHandle)
    {
        _windowHandle = windowHandle;
        _subclassProc = SubclassProc;

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        _iconHandle = LoadImage(IntPtr.Zero, iconPath, IMAGE_ICON, 16, 16, LR_LOADFROMFILE);
        if (_iconHandle == IntPtr.Zero)
            throw new InvalidOperationException($"Could not load tray icon: {iconPath}");

        SetWindowSubclass(_windowHandle, _subclassProc, UIntPtr.Zero, IntPtr.Zero);
        AddOrUpdateIcon(showInfo: false);
    }

    public void EnsureVisible() => AddOrUpdateIcon(showInfo: false);

    public void ShowMinimizedNotification()
    {
        var data = CreateIconData(includeInfo: true);
        data.szInfoTitle = "Energize";
        data.szInfo = "Still running in the notification area. Right-click the tray icon for options.";
        data.dwInfoFlags = NIIF_INFO;
        data.uTimeoutOrVersion = 5000;
        data.uFlags |= NIF_INFO;
        Shell_NotifyIcon(NIM_MODIFY, ref data);
    }

    private void AddOrUpdateIcon(bool showInfo)
    {
        var data = CreateIconData(includeInfo: showInfo);
        if (showInfo)
        {
            data.szInfoTitle = "Energize";
            data.szInfo = "Still running in the notification area.";
            data.dwInfoFlags = NIIF_INFO;
            data.uTimeoutOrVersion = 3000;
            data.uFlags |= NIF_INFO;
        }

        if (!Shell_NotifyIcon(NIM_ADD, ref data))
        {
            var updated = Shell_NotifyIcon(NIM_MODIFY, ref data);
            App.Log($"Tray icon add failed; modify result={updated}.");
        }
        else
        {
            App.Log("Tray icon added.");
        }
    }

    private NOTIFYICONDATA CreateIconData(bool includeInfo)
    {
        return new NOTIFYICONDATA
        {
            cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
            hWnd = _windowHandle,
            uID = _trayId,
            uFlags = (uint)(NIF_MESSAGE | NIF_ICON | NIF_TIP | (includeInfo ? NIF_INFO : 0)),
            uCallbackMessage = (uint)WM_TRAYICON,
            hIcon = _iconHandle,
            szTip = "Energize - food tracker",
            szInfo = string.Empty,
            szInfoTitle = string.Empty
        };
    }

    private IntPtr SubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData)
    {
        if (uMsg == WM_XBUTTONUP)
        {
            var button = (int)((wParam.ToInt64() >> 16) & 0xFFFF);
            if (button == XBUTTON1)
                RaiseMouseNavigation(forward: false);
            else if (button == XBUTTON2)
                RaiseMouseNavigation(forward: true);
            return IntPtr.Zero;
        }

        if (uMsg == WM_APPCOMMAND)
        {
            var command = (int)((lParam.ToInt64() >> 16) & 0x0FFF);
            if (command == APPCOMMAND_BROWSER_BACKWARD)
                RaiseMouseNavigation(forward: false);
            else if (command == APPCOMMAND_BROWSER_FORWARD)
                RaiseMouseNavigation(forward: true);
            return IntPtr.Zero;
        }

        if (uMsg == WM_TRAYICON)
        {
            var mouseMessage = (int)(lParam.ToInt64() & 0xFFFF);
            if (mouseMessage is WM_LBUTTONUP or WM_LBUTTONDBLCLK)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
                return IntPtr.Zero;
            }

            if (mouseMessage is WM_RBUTTONUP or WM_CONTEXTMENU)
            {
                ShowContextMenu();
                return IntPtr.Zero;
            }
        }

        return DefSubclassProc(hWnd, uMsg, wParam, lParam);
    }


    private void RaiseMouseNavigation(bool forward)
    {
        var now = DateTime.UtcNow;
        if (now - _lastMouseNavigationUtc < TimeSpan.FromMilliseconds(250))
            return;
        _lastMouseNavigationUtc = now;
        if (forward)
            ForwardRequested?.Invoke(this, EventArgs.Empty);
        else
            BackRequested?.Invoke(this, EventArgs.Empty);
    }
    private void ShowContextMenu()
    {
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero)
            return;

        try
        {
            AppendMenu(menu, MF_STRING, 1, "Tracking");
            AppendMenu(menu, MF_STRING, 2, "Search");
            AppendMenu(menu, MF_STRING, 3, "Foods");
            AppendMenu(menu, MF_STRING, 4, "Meals");
            AppendMenu(menu, MF_STRING, 5, "Profile");
            AppendMenu(menu, MF_STRING, 6, "Backup");
            AppendMenu(menu, MF_STRING, 7, "Settings");
            AppendMenu(menu, MF_SEPARATOR, 0, null);
            AppendMenu(menu, MF_STRING, 8, "Exit");

            SetMenuDefaultItem(menu, 1, 0);
            GetCursorPos(out var point);
            SetForegroundWindow(_windowHandle);
            var command = TrackPopupMenuEx(
                menu,
                TPM_RETURNCMD | TPM_RIGHTBUTTON,
                point.X,
                point.Y,
                _windowHandle,
                IntPtr.Zero);
            PostMessage(_windowHandle, 0, IntPtr.Zero, IntPtr.Zero);

            switch (command)
            {
                case 1: NavigationRequested?.Invoke(this, new("today")); break;
                case 2: NavigationRequested?.Invoke(this, new("search")); break;
                case 3: NavigationRequested?.Invoke(this, new("foods")); break;
                case 4: NavigationRequested?.Invoke(this, new("meals")); break;
                case 5: NavigationRequested?.Invoke(this, new("profile")); break;
                case 6: NavigationRequested?.Invoke(this, new("backup")); break;
                case 7: SettingsRequested?.Invoke(this, EventArgs.Empty); break;
                case 8: ExitRequested?.Invoke(this, EventArgs.Empty); break;
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        var data = CreateIconData(includeInfo: false);
        Shell_NotifyIcon(NIM_DELETE, ref data);
        RemoveWindowSubclass(_windowHandle, _subclassProc, UIntPtr.Zero);

        if (_iconHandle != IntPtr.Zero)
            DestroyIcon(_iconHandle);
    }

    private delegate IntPtr SUBCLASSPROC(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam, UIntPtr uIdSubclass, IntPtr dwRefData);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;

        public uint dwState;
        public uint dwStateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;

        public uint uTimeoutOrVersion;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;

        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NOTIFYICONDATA lpData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfnSubclass, UIntPtr uIdSubclass, IntPtr dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SUBCLASSPROC pfnSubclass, UIntPtr uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr hInst, string name, int type, int cx, int cy, int fuLoad);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, int uFlags, int uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern bool SetMenuDefaultItem(IntPtr hMenu, uint uItem, uint fByPos);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hWnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}