using System.Runtime.InteropServices;

namespace AudioLanes.App;

/// <summary>
/// Notification-area icon and global hotkeys, implemented with plain Win32 (no third-party library):
/// a message-only window receives the tray callbacks and WM_HOTKEY. Everything runs on the UI thread.
/// </summary>
internal sealed partial class TrayIcon : IDisposable
{
    public sealed record MenuItem(string Text, Action? OnClick, bool IsChecked = false, bool IsSeparator = false, bool IsEnabled = true);

    private const int WmApp = 0x8000;
    private const int WmTrayCallback = WmApp + 1;
    private const int WmHotkey = 0x0312;
    private const int WmLButtonUp = 0x0202;
    private const int WmRButtonUp = 0x0205;
    private const int WmContextMenu = 0x007B;
    private const int NimAdd = 0, NimModify = 1, NimDelete = 2;
    private const int NifMessage = 0x1, NifIcon = 0x2, NifTip = 0x4;
    private const uint ModAlt = 0x1, ModControl = 0x2, ModNoRepeat = 0x4000;
    private const uint MfString = 0x0, MfGrayed = 0x1, MfChecked = 0x8, MfSeparator = 0x800;
    private const uint TpmReturnCmd = 0x100, TpmRightButton = 0x2;
    private static readonly IntPtr HwndMessage = new(-3);

    private readonly WndProc _wndProc; // kept alive: native code holds a pointer to it
    private readonly Action _onOpen;
    private readonly Func<IReadOnlyList<MenuItem>> _menu;
    private readonly Action<int> _onHotkey;
    private readonly string _className = "AudioLanesTray_" + Guid.NewGuid().ToString("N");
    private readonly List<int> _hotkeys = [];
    private IntPtr _hwnd;
    private IntPtr _icon;
    private bool _added;

    public TrayIcon(string iconPath, string tooltip, Action onOpen, Func<IReadOnlyList<MenuItem>> menu, Action<int> onHotkey)
    {
        _onOpen = onOpen;
        _menu = menu;
        _onHotkey = onHotkey;
        _wndProc = WindowProc;

        var wc = new WNDCLASSEXW
        {
            cbSize = Marshal.SizeOf<WNDCLASSEXW>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = GetModuleHandleW(null),
            lpszClassName = _className,
        };
        if (RegisterClassExW(ref wc) == 0)
        {
            throw new InvalidOperationException("Could not register the tray window class.");
        }

        _hwnd = CreateWindowExW(0, _className, "AudioLanes", 0, 0, 0, 0, 0, HwndMessage, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
        if (_hwnd == IntPtr.Zero)
        {
            throw new InvalidOperationException("Could not create the tray window.");
        }

        _icon = LoadImageW(IntPtr.Zero, iconPath, 1 /* IMAGE_ICON */, 0, 0, 0x10 /* LR_LOADFROMFILE */ | 0x40 /* LR_DEFAULTSIZE */);
        var data = NewData(tooltip);
        _added = Shell_NotifyIconW(NimAdd, ref data);
    }

    /// <summary>Registers Ctrl+Alt+1..N. Returns how many could be registered (another app may own some).</summary>
    public int RegisterHotkeys(int count)
    {
        var ok = 0;
        for (var i = 1; i <= count; i++)
        {
            if (RegisterHotKey(_hwnd, i, ModControl | ModAlt | ModNoRepeat, (uint)('0' + i)))
            {
                _hotkeys.Add(i);
                ok++;
            }
        }

        return ok;
    }

    public void SetTooltip(string text)
    {
        if (!_added)
        {
            return;
        }

        var data = NewData(text);
        Shell_NotifyIconW(NimModify, ref data);
    }

    public void Dispose()
    {
        foreach (var id in _hotkeys)
        {
            UnregisterHotKey(_hwnd, id);
        }

        _hotkeys.Clear();
        if (_added)
        {
            var data = NewData(string.Empty);
            Shell_NotifyIconW(NimDelete, ref data);
            _added = false;
        }

        if (_icon != IntPtr.Zero)
        {
            DestroyIcon(_icon);
            _icon = IntPtr.Zero;
        }

        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
            UnregisterClassW(_className, GetModuleHandleW(null));
        }
    }

    private NOTIFYICONDATAW NewData(string tooltip) => new()
    {
        cbSize = Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = NifMessage | NifIcon | NifTip,
        uCallbackMessage = WmTrayCallback,
        hIcon = _icon,
        szTip = tooltip.Length > 127 ? tooltip[..127] : tooltip,
        szInfo = string.Empty,
        szInfoTitle = string.Empty,
    };

    private IntPtr WindowProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (msg == WmTrayCallback)
            {
                var evt = (int)(lParam.ToInt64() & 0xFFFF);
                if (evt == WmLButtonUp)
                {
                    _onOpen();
                }
                else if (evt is WmRButtonUp or WmContextMenu)
                {
                    ShowMenu();
                }

                return IntPtr.Zero;
            }

            if (msg == WmHotkey)
            {
                _onHotkey(wParam.ToInt32());
                return IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            CrashLog.Write(ex); // never let an exception cross into native code
        }

        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private void ShowMenu()
    {
        var items = _menu();
        var menu = CreatePopupMenu();
        try
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item.IsSeparator)
                {
                    AppendMenuW(menu, MfSeparator, UIntPtr.Zero, null);
                    continue;
                }

                var flags = MfString | (item.IsChecked ? MfChecked : 0) | (item.IsEnabled && item.OnClick is not null ? 0 : MfGrayed);
                AppendMenuW(menu, flags, (UIntPtr)(uint)(i + 1), item.Text);
            }

            GetCursorPos(out var point);
            SetForegroundWindow(_hwnd); // required so the menu closes when clicking elsewhere
            var command = TrackPopupMenuEx(menu, TpmReturnCmd | TpmRightButton, point.X, point.Y, _hwnd, IntPtr.Zero);
            PostMessageW(_hwnd, 0, IntPtr.Zero, IntPtr.Zero);
            if (command > 0 && command <= items.Count)
            {
                items[command - 1].OnClick?.Invoke();
            }
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    private delegate IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public int cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;
        public int dwState;
        public int dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;
        public int uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

#pragma warning disable SYSLIB1054 // ByValTStr structs need classic marshalling
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIconW(int message, ref NOTIFYICONDATAW data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW wc);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool UnregisterClassW(string className, IntPtr instance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(int exStyle, string className, string windowName, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? moduleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImageW(IntPtr instance, string name, uint type, int cx, int cy, uint load);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(IntPtr menu, uint flags, UIntPtr id, string? text);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr hwnd, IntPtr tpm);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
#pragma warning restore SYSLIB1054
}
