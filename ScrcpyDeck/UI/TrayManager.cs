using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using ScrcpyDeck.Interop;

namespace ScrcpyDeck.UI;

/// <summary>
/// Pure Win32 system tray icon and popup menu manager built directly on Shell_NotifyIconW
/// and TrackPopupMenuEx, eliminating direct System.Windows.Forms and System.Drawing dependencies.
/// </summary>
public sealed class TrayManager : IDisposable
{
    private const uint TrayIconId = 1;

    private const uint CmdToggleControl = 1001;
    private const uint CmdShowWindow = 1002;
    private const uint CmdOpenSettings = 1003;
    private const uint CmdConnectOrDisconnect = 1004;
    private const uint CmdReconnect = 1005;
    private const uint CmdExit = 1006;

    private readonly HwndSource _messageSink;
    private readonly IntPtr _sinkHwnd;
    private readonly IntPtr _iconHandle;
    private readonly bool _ownsIcon;
    private readonly uint _taskbarCreatedMsg;

    private string _connectionStatusText = string.Empty;
    private string _controlStatusText = string.Empty;
    private string _toggleControlText = string.Empty;
    private string _showWindowText = string.Empty;
    private string _openSettingsText = string.Empty;
    private string _connectOrDisconnectText = string.Empty;
    private string _reconnectText = string.Empty;
    private string _exitText = string.Empty;
    private string _tooltipText = "ScrcpyDeck";

    private bool _isConnected;
    private bool _showToggleItem = true;
    private bool _iconAdded;
    private bool _disposed;

    public event Action? ShowMainWindowRequested;
    public event Action? OpenSettingsRequested;
    public event Action? ToggleAndroidControlRequested;
    public event Action? ConnectOrDisconnectRequested;
    public event Action? ReconnectRequested;
    public event Action? ExitRequested;

    public TrayManager()
    {
        var sinkParams = new HwndSourceParameters("ScrcpyDeckTrayMessageSink")
        {
            PositionX = -32000,
            PositionY = -32000,
            Width = 0,
            Height = 0,
            WindowStyle = unchecked((int)NativeConstants.WS_POPUP),
            ExtendedWindowStyle = (int)NativeConstants.WS_EX_TOOLWINDOW
        };

        _taskbarCreatedMsg = NativeMethods.RegisterWindowMessageW("TaskbarCreated");
        _messageSink = new HwndSource(sinkParams);
        _messageSink.AddHook(WndProc);
        _sinkHwnd = _messageSink.Handle;

        (_iconHandle, _ownsIcon) = LoadNativeTrayIcon();
        RefreshStaticLabels();

        _tooltipText = LocalizationManager.Tr("ScrcpyDeck — Idle", "ScrcpyDeck — Siap");
        RegisterTrayIcon();
    }

    private void RegisterTrayIcon()
    {
        var nid = CreateBaseNotifyData(NativeConstants.NIF_MESSAGE | NativeConstants.NIF_ICON | NativeConstants.NIF_TIP);
        nid.uCallbackMessage = NativeConstants.WM_TRAYICON;
        nid.hIcon = _iconHandle;
        nid.szTip = TruncateTooltip(_tooltipText);

        _iconAdded = NativeMethods.Shell_NotifyIconW(NativeConstants.NIM_ADD, ref nid);
    }

    public void RefreshStaticLabels()
    {
        _showWindowText = LocalizationManager.Tr("Show ScrcpyDeck Window", "Tampilkan Jendela ScrcpyDeck");
        _openSettingsText = LocalizationManager.Tr("Open Preferences", "Buka Pengaturan");
        _reconnectText = LocalizationManager.Tr("Reconnect", "Sambungkan Ulang");
        _exitText = LocalizationManager.Tr("Exit", "Keluar");
    }

    public void UpdateState(
        bool isConnected,
        string targetLabel,
        bool isAndroidControlActive,
        string hotkeyLabel,
        bool isDirectTouchVideoMode = false)
    {
        if (_disposed)
        {
            return;
        }

        _isConnected = isConnected;
        RefreshStaticLabels();

        _connectionStatusText = isConnected
            ? LocalizationManager.Tr($"Status: Connected ({targetLabel})", $"Status: Terhubung ({targetLabel})")
            : LocalizationManager.Tr("Status: Disconnected", "Status: Terputus");

        if (isDirectTouchVideoMode)
        {
            _controlStatusText = isConnected
                ? LocalizationManager.Tr("Control: Direct Touch on Android Screen", "Kontrol: Mode Sentuh di Layar Android")
                : LocalizationManager.Tr("Mode: Android Screen (Touch Mode)", "Mode: Layar Android (Mode Sentuh)");
            _showToggleItem = false;
        }
        else
        {
            _controlStatusText = isAndroidControlActive
                ? LocalizationManager.Tr("Active Control: ANDROID (Locked)", "Kontrol Aktif: ANDROID (Terkunci)")
                : LocalizationManager.Tr("Active Control: PC", "Kontrol Aktif: PC");
            _showToggleItem = true;
            _toggleControlText = LocalizationManager.Tr(
                $"Toggle Android Control ({hotkeyLabel})",
                $"Alihkan Kontrol Android ({hotkeyLabel})");
        }

        _connectOrDisconnectText = isConnected
            ? LocalizationManager.Tr("Disconnect", "Putuskan Koneksi")
            : LocalizationManager.Tr("Connect Now", "Sambungkan Sekarang");

        string rawTooltip = isConnected
            ? isDirectTouchVideoMode
                ? LocalizationManager.Tr($"ScrcpyDeck — Active Screen ({targetLabel})", $"ScrcpyDeck — Layar Aktif ({targetLabel})")
                : LocalizationManager.Tr(
                    $"ScrcpyDeck — Connected ({targetLabel}) | Control: {(isAndroidControlActive ? "Android" : "PC")}",
                    $"ScrcpyDeck — Terhubung ({targetLabel}) | Kontrol: {(isAndroidControlActive ? "Android" : "PC")}")
            : LocalizationManager.Tr("ScrcpyDeck — Idle", "ScrcpyDeck — Tidak terhubung");

        _tooltipText = TruncateTooltip(rawTooltip);
        if (_iconAdded)
        {
            var nid = CreateBaseNotifyData(NativeConstants.NIF_TIP);
            nid.szTip = _tooltipText;
            NativeMethods.Shell_NotifyIconW(NativeConstants.NIM_MODIFY, ref nid);
        }
    }

    public void ShowBalloonNotification(string title, string message, int timeoutMs = 2500)
    {
        if (_disposed || !_iconAdded)
        {
            return;
        }

        var nid = CreateBaseNotifyData(NativeConstants.NIF_INFO);
        nid.szInfoTitle = Truncate(title, 63);
        nid.szInfo = Truncate(message, 255);
        nid.uTimeoutOrVersion = (uint)Math.Clamp(timeoutMs, 1000, 10000);
        nid.dwInfoFlags = NativeConstants.NIIF_INFO;
        NativeMethods.Shell_NotifyIconW(NativeConstants.NIM_MODIFY, ref nid);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (_disposed)
        {
            return IntPtr.Zero;
        }

        if (_taskbarCreatedMsg != 0 && (uint)msg == _taskbarCreatedMsg)
        {
            RegisterTrayIcon();
            return IntPtr.Zero;
        }

        if ((uint)msg == NativeConstants.WM_TRAYICON)
        {
            uint mouseMsg = (uint)(lParam.ToInt64() & 0xFFFF);
            if (mouseMsg == NativeConstants.WM_LBUTTONDBLCLK)
            {
                handled = true;
                DispatchToUi(() => ShowMainWindowRequested?.Invoke());
            }
            else if (mouseMsg is NativeConstants.WM_RBUTTONUP or NativeConstants.WM_CONTEXTMENU)
            {
                handled = true;
                ShowNativeContextMenu();
            }
        }

        return IntPtr.Zero;
    }

    private void ShowNativeContextMenu()
    {
        if (_disposed || _sinkHwnd == IntPtr.Zero)
        {
            return;
        }

        IntPtr hMenu = NativeMethods.CreatePopupMenu();
        if (hMenu == IntPtr.Zero)
        {
            return;
        }

        try
        {
            const uint disabledFlags = NativeConstants.MF_STRING | NativeConstants.MF_GRAYED | NativeConstants.MF_DISABLED;
            NativeMethods.AppendMenuW(hMenu, disabledFlags, UIntPtr.Zero, _connectionStatusText);
            NativeMethods.AppendMenuW(hMenu, disabledFlags, UIntPtr.Zero, _controlStatusText);

            if (_showToggleItem)
            {
                NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_SEPARATOR, UIntPtr.Zero, null);
                uint toggleFlags = _isConnected ? NativeConstants.MF_STRING : disabledFlags;
                NativeMethods.AppendMenuW(hMenu, toggleFlags, new UIntPtr(CmdToggleControl), _toggleControlText);
            }

            NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_SEPARATOR, UIntPtr.Zero, null);
            NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_STRING, new UIntPtr(CmdShowWindow), _showWindowText);
            NativeMethods.SetMenuDefaultItem(hMenu, CmdShowWindow, 0);
            NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_STRING, new UIntPtr(CmdOpenSettings), _openSettingsText);

            NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_SEPARATOR, UIntPtr.Zero, null);
            NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_STRING, new UIntPtr(CmdConnectOrDisconnect), _connectOrDisconnectText);
            if (_isConnected)
            {
                NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_STRING, new UIntPtr(CmdReconnect), _reconnectText);
            }

            NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_SEPARATOR, UIntPtr.Zero, null);
            NativeMethods.AppendMenuW(hMenu, NativeConstants.MF_STRING, new UIntPtr(CmdExit), _exitText);

            if (!NativeMethods.GetCursorPos(out var pt))
            {
                pt = new POINT { X = 100, Y = 100 };
            }

            // Required Win32 sequence so clicking outside the popup closes the menu cleanly
            NativeMethods.SetForegroundWindow(_sinkHwnd);
            int selectedCmd = NativeMethods.TrackPopupMenuEx(
                hMenu,
                NativeConstants.TPM_RIGHTBUTTON | NativeConstants.TPM_NONOTIFY | NativeConstants.TPM_RETURNCMD | NativeConstants.TPM_BOTTOMALIGN,
                pt.X,
                pt.Y,
                _sinkHwnd,
                IntPtr.Zero);
            NativeMethods.PostMessageW(_sinkHwnd, NativeConstants.WM_NULL, IntPtr.Zero, IntPtr.Zero);

            switch ((uint)selectedCmd)
            {
                case CmdToggleControl:
                    DispatchToUi(() => ToggleAndroidControlRequested?.Invoke());
                    break;
                case CmdShowWindow:
                    DispatchToUi(() => ShowMainWindowRequested?.Invoke());
                    break;
                case CmdOpenSettings:
                    DispatchToUi(() => OpenSettingsRequested?.Invoke());
                    break;
                case CmdConnectOrDisconnect:
                    DispatchToUi(() => ConnectOrDisconnectRequested?.Invoke());
                    break;
                case CmdReconnect:
                    DispatchToUi(() => ReconnectRequested?.Invoke());
                    break;
                case CmdExit:
                    DispatchToUi(() => ExitRequested?.Invoke());
                    break;
            }
        }
        finally
        {
            NativeMethods.DestroyMenu(hMenu);
        }
    }

    private NOTIFYICONDATAW CreateBaseNotifyData(uint flags) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _sinkHwnd,
        uID = TrayIconId,
        uFlags = flags,
        szTip = string.Empty,
        szInfo = string.Empty,
        szInfoTitle = string.Empty
    };

    private static (IntPtr Handle, bool OwnsHandle) LoadNativeTrayIcon()
    {
        try
        {
            string? exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
            {
                uint count = NativeMethods.ExtractIconExW(exePath, 0, out IntPtr hLarge, out IntPtr hSmall, 1);
                if (count > 0 && (hSmall != IntPtr.Zero || hLarge != IntPtr.Zero))
                {
                    if (hSmall != IntPtr.Zero)
                    {
                        if (hLarge != IntPtr.Zero && hLarge != hSmall)
                        {
                            NativeMethods.DestroyIcon(hLarge);
                        }
                        return (hSmall, true);
                    }

                    return (hLarge, true);
                }
            }

            string diskIconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
            if (File.Exists(diskIconPath))
            {
                IntPtr hFileIcon = NativeMethods.LoadImageW(
                    IntPtr.Zero,
                    diskIconPath,
                    NativeConstants.IMAGE_ICON,
                    0,
                    0,
                    NativeConstants.LR_LOADFROMFILE | NativeConstants.LR_DEFAULTSIZE);
                if (hFileIcon != IntPtr.Zero)
                {
                    return (hFileIcon, true);
                }
            }
        }
        catch
        {
            // Fall through to standard system application icon
        }

        IntPtr fallback = NativeMethods.LoadIconW(IntPtr.Zero, new IntPtr(NativeConstants.IDI_APPLICATION));
        return (fallback, false);
    }

    private static string TruncateTooltip(string value) => Truncate(value, 127);

    private static string Truncate(string? value, int maxChars)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value.Length <= maxChars ? value : value[..maxChars];
    }

    private static void DispatchToUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            action();
        }
        else
        {
            dispatcher.BeginInvoke(action);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            if (_iconAdded)
            {
                var nid = CreateBaseNotifyData(0);
                NativeMethods.Shell_NotifyIconW(NativeConstants.NIM_DELETE, ref nid);
                _iconAdded = false;
            }
        }
        catch
        {
            // Ignore shell cleanup failures during shutdown
        }

        try
        {
            _messageSink.RemoveHook(WndProc);
            _messageSink.Dispose();
        }
        catch
        {
            // Ignored
        }

        if (_ownsIcon && _iconHandle != IntPtr.Zero)
        {
            NativeMethods.DestroyIcon(_iconHandle);
        }
    }
}
