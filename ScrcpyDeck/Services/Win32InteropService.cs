using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using ScrcpyDeck.Interop;
using ScrcpyDeck.UI;

namespace ScrcpyDeck.Services;

public sealed class Win32InteropService : IDisposable
{
    public const int WM_HOTKEY = NativeConstants.WM_HOTKEY;
    public const uint MOD_ALT = NativeConstants.MOD_ALT;
    public const uint MOD_CONTROL = NativeConstants.MOD_CONTROL;
    public const uint MOD_SHIFT = NativeConstants.MOD_SHIFT;
    public const uint MOD_WIN = NativeConstants.MOD_WIN;
    public const uint MOD_NOREPEAT = NativeConstants.MOD_NOREPEAT;

    private const int HotkeyId = 0x5344; // "SD" - ScrcpyDeck

    private HwndSource? _hwndSource;
    private IntPtr _ownerHwnd;
    private bool _hotkeyRegistered;

    private IntPtr _cachedScrcpyHwnd;
    private int _cachedScrcpyPid;
    private IntPtr _previousPcForegroundHwnd;
    private IntPtr _promotedOwnerTopHwnd;
    private bool _isVideoWindowPromotedForCapture;
    private POINT _savedPcCursorPos;
    private bool _hasSavedPcCursor;
    private bool _activeSessionIsNoVideo;
    private bool _activeSessionUsesUhidMouse;
    private DateTime _lastActivationUtc = DateTime.MinValue;
    private bool _observedCursorHiddenSinceActivation;
    private bool _isAndroidControlActive;

    private readonly SemaphoreSlim _toggleLock = new(1, 1);
    private readonly DispatcherTimer _captureGuardTimer;

    public bool IsAndroidControlActive
    {
        get => _isAndroidControlActive;
        private set
        {
            if (_isAndroidControlActive != value)
            {
                _isAndroidControlActive = value;
                ControlTargetChanged?.Invoke(value);
            }
        }
    }

    public event Action? HotkeyPressed;
    public event Action<bool>? ControlTargetChanged;

    /// <summary>
    /// Optional callbacks supplied by MainWindow so Video + Mouse UHID mode can promote scrcpy's HWND
    /// from WS_CHILD to an owned borderless WS_POPUP at the exact same screen coordinates while captured,
    /// and seamlessly re-embed it back as WS_CHILD when released.
    /// </summary>
    public Func<IntPtr>? PrepareVideoHostForCapture { get; set; }
    public Action<IntPtr>? RestoreVideoHostAfterCapture { get; set; }

    public Win32InteropService()
    {
        _captureGuardTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(85)
        };
        _captureGuardTimer.Tick += OnCaptureGuardTick;
    }

    public void AttachWindowHandle(IntPtr hwnd)
    {
        if (_ownerHwnd == hwnd && _hwndSource is not null)
        {
            return;
        }

        UnregisterGlobalHotkey();
        _hwndSource?.RemoveHook(WndProc);

        _ownerHwnd = hwnd;
        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);
    }

    public (bool Success, string Message) RegisterGlobalHotkey(uint modifiers, uint virtualKey)
    {
        if (_ownerHwnd == IntPtr.Zero)
        {
            return (false, LocalizationManager.Tr(
                "Main window handle is not ready to register the Global Hotkey.",
                "Handle jendela utama belum siap untuk mendaftarkan Global Hotkey."));
        }

        UnregisterGlobalHotkey();

        if (virtualKey == 0)
        {
            return (false, LocalizationManager.Tr("Invalid hotkey key.", "Tombol hotkey tidak valid."));
        }

        bool ok = NativeMethods.RegisterHotKey(_ownerHwnd, HotkeyId, modifiers | MOD_NOREPEAT, virtualKey);
        _hotkeyRegistered = ok;

        string label = FormatHotkeyText(modifiers, virtualKey);
        return ok
            ? (true, LocalizationManager.Tr($"Global Hotkey active: {label}", $"Global Hotkey aktif: {label}"))
            : (false, LocalizationManager.Tr(
                $"Could not register {label} (it may already be in use by another app).",
                $"Gagal mendaftarkan {label} (mungkin sedang dipakai aplikasi lain)."));
    }

    public void UnregisterGlobalHotkey()
    {
        if (_hotkeyRegistered && _ownerHwnd != IntPtr.Zero)
        {
            NativeMethods.UnregisterHotKey(_ownerHwnd, HotkeyId);
            _hotkeyRegistered = false;
        }
    }

    public void ResetControlState()
    {
        _captureGuardTimer.Stop();
        NativeMethods.ClipCursor(IntPtr.Zero);
        _cachedScrcpyHwnd = IntPtr.Zero;
        _cachedScrcpyPid = 0;
        _previousPcForegroundHwnd = IntPtr.Zero;
        _promotedOwnerTopHwnd = IntPtr.Zero;
        _isVideoWindowPromotedForCapture = false;
        _hasSavedPcCursor = false;
        IsAndroidControlActive = false;
    }

    public async Task ReleaseControlIfActiveAsync(bool hideWindowOnRelease = true)
    {
        if (!IsAndroidControlActive)
        {
            return;
        }

        await _toggleLock.WaitAsync();
        try
        {
            if (IsAndroidControlActive && _cachedScrcpyHwnd != IntPtr.Zero && NativeMethods.IsWindow(_cachedScrcpyHwnd))
            {
                await ReleaseControlToPcInternalAsync(_cachedScrcpyHwnd, _activeSessionIsNoVideo, hideWindowOnRelease);
            }
            else
            {
                IsAndroidControlActive = false;
            }
        }
        finally
        {
            _toggleLock.Release();
        }
    }

    public async Task<IntPtr> WaitForScrcpyWindowReadyAsync(
        int processId,
        bool preCloakInvisible,
        bool usesUhidMouse = true,
        int timeoutMs = 20000,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        IntPtr hwnd = IntPtr.Zero;

        void SnapshotPcStateBeforeScrcpyWindow()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                NativeMethods.GetWindowThreadProcessId(fg, out uint fgPid);
                if (fgPid != (uint)processId)
                {
                    _previousPcForegroundHwnd = fg;
                }
            }

            if (NativeMethods.GetCursorPos(out var cur))
            {
                _savedPcCursorPos = cur;
                _hasSavedPcCursor = true;
            }
        }

        SnapshotPcStateBeforeScrcpyWindow();

        while (sw.ElapsedMilliseconds < timeoutMs && !ct.IsCancellationRequested)
        {
            if (hwnd == IntPtr.Zero)
            {
                hwnd = FindScrcpyWindowHandle(processId);
                if (hwnd == IntPtr.Zero)
                {
                    SnapshotPcStateBeforeScrcpyWindow();
                }
            }

            if (hwnd != IntPtr.Zero && NativeMethods.IsWindowVisible(hwnd))
            {
                if (preCloakInvisible)
                {
                    ConfigureInvisibleShieldWindow(hwnd, passThrough: !usesUhidMouse);
                }

                FlushWindowMessageQueue(hwnd);
                await Task.Delay(25, ct);
                return hwnd;
            }

            await Task.Delay(10, ct);
        }

        return hwnd;
    }

    public async Task<bool> EngageInitialAndroidControlAsync(
        IntPtr hwnd,
        int scrcpyPid,
        bool usesUhidMouse)
    {
        await _toggleLock.WaitAsync();
        try
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
            {
                return false;
            }

            return await ActivateControlToAndroidInternalAsync(
                hwnd,
                scrcpyPid,
                isNoVideoMode: true,
                usesUhidMouse: usesUhidMouse,
                snapshotCurrentPcState: false);
        }
        finally
        {
            _toggleLock.Release();
        }
    }

    public async Task DisengageCaptureForEmbeddedVideoAsync(IntPtr hwnd, int scrcpyPid, bool usesUhidMouse)
    {
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
        {
            return;
        }

        _activeSessionIsNoVideo = false;
        _activeSessionUsesUhidMouse = usesUhidMouse;

        if (usesUhidMouse)
        {
            IntPtr returnToPcHwnd = ResolveSafePcReturnWindow(hwnd);
            await ForceForegroundWindowVerifiedAsync(hwnd, (uint)scrcpyPid);
            FlushWindowMessageQueue(hwnd);
            await Task.Delay(50);

            await ForceForegroundWindowVerifiedAsync(returnToPcHwnd);
            FlushWindowMessageQueue(hwnd);
            await Task.Delay(55);
        }

        NativeMethods.ClipCursor(IntPtr.Zero);
        IsAndroidControlActive = false;
    }

    public async Task<(bool Success, bool IsAndroidNow, string Message)> ToggleAndroidControlAsync(
        int? scrcpyPid,
        bool isNoVideoMode,
        bool usesUhidMouse,
        bool hideWindowOnRelease)
    {
        await _toggleLock.WaitAsync();
        try
        {
            if (scrcpyPid is null or <= 0)
            {
                ResetControlState();
                return (false, false, LocalizationManager.Tr(
                    "Session is not running yet. Click Start first.",
                    "Sesi belum berjalan. Klik Mulai terlebih dahulu."));
            }

            IntPtr hwnd = FindScrcpyWindowHandle(scrcpyPid.Value);
            if (hwnd == IntPtr.Zero)
            {
                return (false, IsAndroidControlActive, LocalizationManager.Tr(
                    "Input engine is not ready or a no-control mode is active.",
                    "Engine input belum siap atau mode tanpa kontrol sedang aktif."));
            }

            if (!IsAndroidControlActive)
            {
                bool activated = await ActivateControlToAndroidInternalAsync(
                    hwnd,
                    scrcpyPid.Value,
                    isNoVideoMode,
                    usesUhidMouse,
                    snapshotCurrentPcState: true);
                return activated
                    ? (true, true, LocalizationManager.Tr(
                        "Control switched to ANDROID (PC cursor hidden; input goes exclusively to Android).",
                        "Kontrol dialihkan ke ANDROID (kursor PC disembunyikan dan input masuk ke Android)."))
                    : (false, false, LocalizationManager.Tr(
                        "Failed to capture input for Android.",
                        "Gagal mengaktifkan penangkapan input ke Android."));
            }

            await ReleaseControlToPcInternalAsync(hwnd, isNoVideoMode, hideWindowOnRelease);
            return (true, false, LocalizationManager.Tr(
                "Control returned to PC.",
                "Kontrol dikembalikan ke PC."));
        }
        finally
        {
            _toggleLock.Release();
        }
    }

    private async Task<bool> ActivateControlToAndroidInternalAsync(
        IntPtr hwnd,
        int scrcpyPid,
        bool isNoVideoMode,
        bool usesUhidMouse,
        bool snapshotCurrentPcState)
    {
        _activeSessionIsNoVideo = isNoVideoMode;
        _activeSessionUsesUhidMouse = usesUhidMouse;
        _cachedScrcpyHwnd = hwnd;
        _cachedScrcpyPid = scrcpyPid;

        if (snapshotCurrentPcState)
        {
            IntPtr currentFg = NativeMethods.GetForegroundWindow();
            if (currentFg != IntPtr.Zero && currentFg != hwnd)
            {
                NativeMethods.GetWindowThreadProcessId(currentFg, out uint fgPid);
                if (fgPid != (uint)scrcpyPid)
                {
                    _previousPcForegroundHwnd = currentFg;
                }
            }

            if (NativeMethods.GetCursorPos(out var curPos))
            {
                _savedPcCursorPos = curPos;
                _hasSavedPcCursor = true;
            }
        }

        if (isNoVideoMode)
        {
            ConfigureInvisibleShieldWindow(hwnd, passThrough: !usesUhidMouse);
        }
        else
        {
            IntPtr hostChildHwnd = PrepareVideoHostForCapture?.Invoke() ?? IntPtr.Zero;
            IntPtr hostTopWindow = hostChildHwnd != IntPtr.Zero
                ? NativeMethods.GetAncestor(hostChildHwnd, NativeConstants.GA_ROOT)
                : NativeMethods.GetAncestor(hwnd, NativeConstants.GA_ROOT);
            if (hostTopWindow == IntPtr.Zero || hostTopWindow == hwnd)
            {
                hostTopWindow = _ownerHwnd;
            }

            if (hostTopWindow != IntPtr.Zero && NativeMethods.IsWindow(hostTopWindow))
            {
                if (NativeMethods.IsIconic(hostTopWindow))
                {
                    NativeMethods.ShowWindow(hostTopWindow, NativeConstants.SW_RESTORE);
                }
                else if (!NativeMethods.IsWindowVisible(hostTopWindow))
                {
                    NativeMethods.ShowWindow(hostTopWindow, NativeConstants.SW_SHOW);
                }
                await ForceForegroundWindowVerifiedAsync(hostTopWindow);
            }

            if (usesUhidMouse &&
                hostChildHwnd != IntPtr.Zero &&
                NativeMethods.GetWindowRect(hostChildHwnd, out var hostScreenRect) &&
                hostScreenRect.Width > 8 &&
                hostScreenRect.Height > 8)
            {
                PromoteVideoWindowForCapture(hwnd, hostTopWindow, hostScreenRect);
                _promotedOwnerTopHwnd = hostTopWindow;
                _isVideoWindowPromotedForCapture = true;
            }
        }

        bool focused = await ForceForegroundWindowVerifiedAsync(hwnd, (uint)scrcpyPid);
        FlushWindowMessageQueue(hwnd);
        await Task.Delay(35);

        if (!TryGetWindowCenterScreenPoint(hwnd, out var centerPt))
        {
            await RollbackFailedActivationAsync(hwnd, isNoVideoMode);
            return false;
        }

        if (usesUhidMouse)
        {
            NativeMethods.SetCursorPos(centerPt.X, centerPt.Y);
            FlushWindowMessageQueue(hwnd);
            await Task.Delay(16);

            for (int attempt = 0; attempt < 3 && !IsOsCursorHiddenOrNull(); attempt++)
            {
                if (attempt > 0)
                {
                    focused = await ForceForegroundWindowVerifiedAsync(hwnd, (uint)scrcpyPid);
                    NativeMethods.SetCursorPos(centerPt.X, centerPt.Y);
                    await Task.Delay(16);
                }

                await PostClientActivationClickAsync(hwnd);
                FlushWindowMessageQueue(hwnd);

                for (int wait = 0; wait < 8 && !IsOsCursorHiddenOrNull(); wait++)
                {
                    await Task.Delay(15);
                }
            }

            if (isNoVideoMode && NativeMethods.WindowFromPoint(centerPt) != hwnd)
            {
                ConfigureInvisibleShieldWindow(hwnd, passThrough: false);
                focused = await ForceForegroundWindowVerifiedAsync(hwnd, (uint)scrcpyPid);
            }

            if (!IsOsCursorHiddenOrNull())
            {
                await RollbackFailedActivationAsync(hwnd, isNoVideoMode);
                IsAndroidControlActive = false;
                return false;
            }

            _lastActivationUtc = DateTime.UtcNow;
            _observedCursorHiddenSinceActivation = true;
            IsAndroidControlActive = true;
            _captureGuardTimer.Start();
            return true;
        }

        _lastActivationUtc = DateTime.UtcNow;
        _observedCursorHiddenSinceActivation = false;
        IsAndroidControlActive = focused;
        if (IsAndroidControlActive)
        {
            _captureGuardTimer.Start();
        }
        else if (isNoVideoMode)
        {
            ConfigureInvisibleShieldWindow(hwnd, passThrough: true);
        }

        return IsAndroidControlActive;
    }

    private async Task RollbackFailedActivationAsync(IntPtr hwnd, bool isNoVideoMode)
    {
        if (isNoVideoMode)
        {
            ConfigureInvisibleShieldWindow(hwnd, passThrough: true);
        }
        else if (_isVideoWindowPromotedForCapture)
        {
            IntPtr fallbackOwner = _promotedOwnerTopHwnd;
            NativeMethods.SetWindowLongPtr(hwnd, NativeConstants.GWLP_HWNDPARENT, IntPtr.Zero);
            if (fallbackOwner != IntPtr.Zero && NativeMethods.IsWindow(fallbackOwner))
            {
                await ForceForegroundWindowVerifiedAsync(fallbackOwner);
            }
            RestorePromotedVideoWindowToHost(hwnd);
        }
        NativeMethods.ClipCursor(IntPtr.Zero);
    }

    private async Task ReleaseControlToPcInternalAsync(IntPtr hwnd, bool isNoVideoMode, bool hideWindowOnRelease)
    {
        _captureGuardTimer.Stop();
        NativeMethods.ClipCursor(IntPtr.Zero);

        if (NativeMethods.IsWindow(hwnd))
        {
            IntPtr returnToPcHwnd = ResolveSafePcReturnWindow(hwnd);

            if (isNoVideoMode)
            {
                ConfigureInvisibleShieldWindow(hwnd, passThrough: true);
                await ForceForegroundWindowVerifiedAsync(returnToPcHwnd);
                FlushWindowMessageQueue(hwnd);
                await Task.Delay(40);
                NativeMethods.ClipCursor(IntPtr.Zero);

                if (_hasSavedPcCursor)
                {
                    NativeMethods.SetCursorPos(_savedPcCursorPos.X, _savedPcCursorPos.Y);
                }
            }
            else
            {
                IntPtr targetReturn = (_promotedOwnerTopHwnd != IntPtr.Zero &&
                                       NativeMethods.IsWindow(_promotedOwnerTopHwnd) &&
                                       NativeMethods.IsWindowVisible(_promotedOwnerTopHwnd))
                    ? _promotedOwnerTopHwnd
                    : returnToPcHwnd;

                if (_isVideoWindowPromotedForCapture)
                {
                    NativeMethods.SetWindowLongPtr(hwnd, NativeConstants.GWLP_HWNDPARENT, IntPtr.Zero);
                }

                await ForceForegroundWindowVerifiedAsync(targetReturn);
                FlushWindowMessageQueue(hwnd);

                await Task.Delay(55);
                NativeMethods.ClipCursor(IntPtr.Zero);

                if (_isVideoWindowPromotedForCapture)
                {
                    RestorePromotedVideoWindowToHost(hwnd);
                }

                if (_hasSavedPcCursor)
                {
                    NativeMethods.SetCursorPos(_savedPcCursorPos.X, _savedPcCursorPos.Y);
                }

                for (int refreshAttempt = 0; refreshAttempt < 8; refreshAttempt++)
                {
                    await NudgeHardwareMouseToRefreshCursorAsync();
                    FlushWindowMessageQueue(hwnd);
                    if (!IsOsCursorHiddenOrNull())
                    {
                        break;
                    }
                    await Task.Delay(20);
                }
            }
        }
        else
        {
            _isVideoWindowPromotedForCapture = false;
            _promotedOwnerTopHwnd = IntPtr.Zero;
        }

        IsAndroidControlActive = false;
    }

    private static void PromoteVideoWindowForCapture(IntPtr scrcpyHwnd, IntPtr ownerTopHwnd, RECT screenRect)
    {
        NativeMethods.SetParent(scrcpyHwnd, IntPtr.Zero);

        long style = NativeMethods.GetWindowLongPtr(scrcpyHwnd, NativeConstants.GWL_STYLE).ToInt64();
        style &= ~(NativeConstants.WS_CHILD | NativeConstants.WS_CAPTION | NativeConstants.WS_THICKFRAME |
                   NativeConstants.WS_MINIMIZEBOX | NativeConstants.WS_MAXIMIZEBOX | NativeConstants.WS_SYSMENU);
        style |= NativeConstants.WS_POPUP | NativeConstants.WS_VISIBLE;
        NativeMethods.SetWindowLongPtr(scrcpyHwnd, NativeConstants.GWL_STYLE, new IntPtr(style));

        long exStyle = NativeMethods.GetWindowLongPtr(scrcpyHwnd, NativeConstants.GWL_EXSTYLE).ToInt64();
        exStyle &= ~(NativeConstants.WS_EX_APPWINDOW | NativeConstants.WS_EX_LAYERED |
                     NativeConstants.WS_EX_TRANSPARENT | NativeConstants.WS_EX_TOPMOST);
        exStyle |= NativeConstants.WS_EX_TOOLWINDOW;
        NativeMethods.SetWindowLongPtr(scrcpyHwnd, NativeConstants.GWL_EXSTYLE, new IntPtr(exStyle));

        if (ownerTopHwnd != IntPtr.Zero && NativeMethods.IsWindow(ownerTopHwnd))
        {
            NativeMethods.SetWindowLongPtr(scrcpyHwnd, NativeConstants.GWLP_HWNDPARENT, ownerTopHwnd);
        }

        NativeMethods.SetWindowPos(
            scrcpyHwnd,
            IntPtr.Zero,
            screenRect.Left,
            screenRect.Top,
            Math.Max(1, screenRect.Width),
            Math.Max(1, screenRect.Height),
            NativeConstants.SWP_FRAMECHANGED | NativeConstants.SWP_SHOWWINDOW);
    }

    private void RestorePromotedVideoWindowToHost(IntPtr scrcpyHwnd)
    {
        _isVideoWindowPromotedForCapture = false;
        _promotedOwnerTopHwnd = IntPtr.Zero;

        if (scrcpyHwnd != IntPtr.Zero && NativeMethods.IsWindow(scrcpyHwnd))
        {
            NativeMethods.SetWindowLongPtr(scrcpyHwnd, NativeConstants.GWLP_HWNDPARENT, IntPtr.Zero);
            RestoreVideoHostAfterCapture?.Invoke(scrcpyHwnd);
        }
    }

    private async void OnCaptureGuardTick(object? sender, EventArgs e)
    {
        if (!IsAndroidControlActive || (!_activeSessionIsNoVideo && !_activeSessionUsesUhidMouse))
        {
            return;
        }

        if ((DateTime.UtcNow - _lastActivationUtc).TotalMilliseconds < 260)
        {
            return;
        }

        IntPtr hwnd = _cachedScrcpyHwnd;
        if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd))
        {
            ResetControlState();
            return;
        }

        bool cursorHidden = IsOsCursorHiddenOrNull();
        if (cursorHidden)
        {
            _observedCursorHiddenSinceActivation = true;
        }

        bool lostForeground = NativeMethods.GetForegroundWindow() != hwnd;
        bool userReleasedMouseViaAlt = _activeSessionUsesUhidMouse && _observedCursorHiddenSinceActivation && !cursorHidden;

        if (lostForeground || userReleasedMouseViaAlt)
        {
            if (!await _toggleLock.WaitAsync(0))
            {
                return;
            }

            try
            {
                if (IsAndroidControlActive)
                {
                    await ReleaseControlToPcInternalAsync(hwnd, isNoVideoMode: _activeSessionIsNoVideo, hideWindowOnRelease: true);
                }
            }
            finally
            {
                _toggleLock.Release();
            }
            return;
        }

        if (_activeSessionIsNoVideo &&
            _activeSessionUsesUhidMouse &&
            NativeMethods.GetCursorPos(out var curPt) &&
            NativeMethods.WindowFromPoint(curPt) != hwnd)
        {
            NativeMethods.SetWindowPos(
                hwnd,
                NativeConstants.HWND_TOPMOST,
                0,
                0,
                0,
                0,
                NativeConstants.SWP_NOMOVE | NativeConstants.SWP_NOSIZE | NativeConstants.SWP_NOACTIVATE | NativeConstants.SWP_SHOWWINDOW);
        }
    }

    private IntPtr ResolveSafePcReturnWindow(IntPtr scrcpyHwnd)
    {
        if (_previousPcForegroundHwnd != IntPtr.Zero &&
            _previousPcForegroundHwnd != scrcpyHwnd &&
            NativeMethods.IsWindow(_previousPcForegroundHwnd) &&
            NativeMethods.IsWindowVisible(_previousPcForegroundHwnd))
        {
            return _previousPcForegroundHwnd;
        }

        if (_ownerHwnd != IntPtr.Zero &&
            _ownerHwnd != scrcpyHwnd &&
            NativeMethods.IsWindow(_ownerHwnd) &&
            NativeMethods.IsWindowVisible(_ownerHwnd))
        {
            return _ownerHwnd;
        }

        IntPtr shellTray = NativeMethods.FindWindowW("Shell_TrayWnd", null);
        return shellTray != IntPtr.Zero ? shellTray : NativeMethods.GetDesktopWindow();
    }

    private static void ConfigureInvisibleShieldWindow(IntPtr hwnd, bool passThrough)
    {
        long style = NativeMethods.GetWindowLongPtr(hwnd, NativeConstants.GWL_STYLE).ToInt64();
        style &= ~(NativeConstants.WS_CAPTION | NativeConstants.WS_THICKFRAME |
                   NativeConstants.WS_MINIMIZEBOX | NativeConstants.WS_MAXIMIZEBOX | NativeConstants.WS_SYSMENU);
        style |= NativeConstants.WS_POPUP | NativeConstants.WS_VISIBLE;
        NativeMethods.SetWindowLongPtr(hwnd, NativeConstants.GWL_STYLE, new IntPtr(style));

        long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeConstants.GWL_EXSTYLE).ToInt64();
        exStyle &= ~NativeConstants.WS_EX_APPWINDOW;
        exStyle |= NativeConstants.WS_EX_TOOLWINDOW | NativeConstants.WS_EX_LAYERED;

        if (passThrough)
        {
            exStyle |= NativeConstants.WS_EX_TRANSPARENT;
            exStyle &= ~NativeConstants.WS_EX_TOPMOST;
        }
        else
        {
            exStyle &= ~NativeConstants.WS_EX_TRANSPARENT;
            exStyle |= NativeConstants.WS_EX_TOPMOST;
        }

        NativeMethods.SetWindowLongPtr(hwnd, NativeConstants.GWL_EXSTYLE, new IntPtr(exStyle));
        NativeMethods.SetLayeredWindowAttributes(hwnd, 0, passThrough ? (byte)0 : (byte)1, NativeConstants.LWA_ALPHA);

        int screenW = Math.Max(640, NativeMethods.GetSystemMetrics(NativeConstants.SM_CXSCREEN));
        int screenH = Math.Max(480, NativeMethods.GetSystemMetrics(NativeConstants.SM_CYSCREEN));

        NativeMethods.SetWindowPos(
            hwnd,
            passThrough ? NativeConstants.HWND_NOTOPMOST : NativeConstants.HWND_TOPMOST,
            0,
            0,
            screenW,
            screenH,
            NativeConstants.SWP_NOACTIVATE | NativeConstants.SWP_FRAMECHANGED | NativeConstants.SWP_SHOWWINDOW);
    }

    private static bool IsOsCursorHiddenOrNull()
    {
        var ci = new CURSORINFO { cbSize = Marshal.SizeOf<CURSORINFO>() };
        if (NativeMethods.GetCursorInfo(ref ci))
        {
            return (ci.flags & NativeConstants.CURSOR_SHOWING) == 0 || ci.hCursor == IntPtr.Zero;
        }
        return false;
    }

    private static void FlushWindowMessageQueue(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero && NativeMethods.IsWindow(hwnd))
        {
            NativeMethods.SendMessageTimeoutW(
                hwnd,
                NativeConstants.WM_NULL,
                IntPtr.Zero,
                IntPtr.Zero,
                NativeConstants.SMTO_NORMAL,
                1000,
                out _);
        }
    }

    private static async Task<bool> ForceForegroundWindowVerifiedAsync(IntPtr targetHwnd, uint? allowProcessId = null)
    {
        if (targetHwnd == IntPtr.Zero || !NativeMethods.IsWindow(targetHwnd))
        {
            return false;
        }

        if (NativeMethods.GetForegroundWindow() == targetHwnd)
        {
            return true;
        }

        if (allowProcessId.HasValue && allowProcessId.Value > 0)
        {
            NativeMethods.AllowSetForegroundWindow(unchecked((int)allowProcessId.Value));
        }

        for (int attempt = 0; attempt < 7; attempt++)
        {
            Win32WindowHelper.SendHarmlessForegroundUnlockKeyUp();
            Win32WindowHelper.AttachAndFocusWindow(targetHwnd);

            if (NativeMethods.GetForegroundWindow() == targetHwnd)
            {
                return true;
            }

            await Task.Delay(18);
        }

        return NativeMethods.GetForegroundWindow() == targetHwnd;
    }

    public IntPtr FindScrcpyWindowHandle(int processId)
    {
        if (_cachedScrcpyHwnd != IntPtr.Zero &&
            _cachedScrcpyPid == processId &&
            NativeMethods.IsWindow(_cachedScrcpyHwnd))
        {
            NativeMethods.GetWindowThreadProcessId(_cachedScrcpyHwnd, out uint ownerPid);
            if (ownerPid == (uint)processId)
            {
                return _cachedScrcpyHwnd;
            }
        }

        IntPtr bestMatch = IntPtr.Zero;
        IntPtr fallbackMatch = IntPtr.Zero;

        bool MatchWindow(IntPtr hwnd)
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid != (uint)processId)
            {
                return true;
            }

            string className = Win32WindowHelper.GetClassNameSafe(hwnd);
            if (className.Contains("IME", StringComparison.OrdinalIgnoreCase) ||
                className.Contains("MSCTFIME", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (className.Equals("SDL_app", StringComparison.OrdinalIgnoreCase))
            {
                bestMatch = hwnd;
                return false;
            }

            if (NativeMethods.GetWindow(hwnd, NativeConstants.GW_OWNER) == IntPtr.Zero && fallbackMatch == IntPtr.Zero)
            {
                fallbackMatch = hwnd;
            }

            return true;
        }

        NativeMethods.EnumWindows((hwnd, _) => MatchWindow(hwnd), IntPtr.Zero);

        if (bestMatch == IntPtr.Zero && _ownerHwnd != IntPtr.Zero)
        {
            NativeMethods.EnumChildWindows(_ownerHwnd, (hwnd, _) => MatchWindow(hwnd), IntPtr.Zero);
        }

        IntPtr resolved = bestMatch != IntPtr.Zero ? bestMatch : fallbackMatch;
        if (resolved != IntPtr.Zero)
        {
            _cachedScrcpyHwnd = resolved;
            _cachedScrcpyPid = processId;
        }

        return resolved;
    }

    public static void ForceForegroundWindow(IntPtr hwnd) => Win32WindowHelper.ForceForegroundWindow(hwnd);

    public static void ApplyImmersiveDarkTitleBar(IntPtr hwnd, bool isDark, bool roundedCorners = true) =>
        Win32WindowHelper.ApplyImmersiveDarkTitleBar(hwnd, isDark, roundedCorners);

    public static string FormatHotkeyText(uint modifiers, uint virtualKey) =>
        Win32WindowHelper.FormatHotkeyText(modifiers, virtualKey);

    private static bool TryGetWindowCenterScreenPoint(IntPtr hwnd, out POINT center)
    {
        center = default;

        if (NativeMethods.GetClientRect(hwnd, out var clientRect) &&
            clientRect.Width > 4 &&
            clientRect.Height > 4)
        {
            var pt = new POINT
            {
                X = clientRect.Width / 2,
                Y = clientRect.Height / 2
            };

            if (NativeMethods.ClientToScreen(hwnd, ref pt))
            {
                center = pt;
                return true;
            }
        }

        if (NativeMethods.GetWindowRect(hwnd, out var winRect))
        {
            center = new POINT
            {
                X = winRect.Left + (winRect.Width / 2),
                Y = winRect.Top + (winRect.Height / 2)
            };
            return true;
        }

        return false;
    }

    private static async Task PostClientActivationClickAsync(IntPtr hwnd)
    {
        int clientX = 320;
        int clientY = 240;
        if (NativeMethods.GetClientRect(hwnd, out var cr) && cr.Width > 4 && cr.Height > 4)
        {
            clientX = cr.Width / 2;
            clientY = cr.Height / 2;
        }

        var lParam = new IntPtr(((clientY & 0xFFFF) << 16) | (clientX & 0xFFFF));
        NativeMethods.PostMessageW(hwnd, NativeConstants.WM_MOUSEMOVE, IntPtr.Zero, lParam);
        NativeMethods.PostMessageW(hwnd, NativeConstants.WM_LBUTTONDOWN, NativeConstants.MK_LBUTTON, lParam);
        await Task.Delay(16);
        NativeMethods.PostMessageW(hwnd, NativeConstants.WM_LBUTTONUP, IntPtr.Zero, lParam);
    }

    private static async Task NudgeHardwareMouseToRefreshCursorAsync()
    {
        if (!NativeMethods.GetCursorPos(out var pt))
        {
            return;
        }

        int vx = NativeMethods.GetSystemMetrics(NativeConstants.SM_XVIRTUALSCREEN);
        int vy = NativeMethods.GetSystemMetrics(NativeConstants.SM_YVIRTUALSCREEN);
        int vw = Math.Max(1, NativeMethods.GetSystemMetrics(NativeConstants.SM_CXVIRTUALSCREEN));
        int vh = Math.Max(1, NativeMethods.GetSystemMetrics(NativeConstants.SM_CYVIRTUALSCREEN));

        static int ToAbs(int coord, int origin, int extent) =>
            (int)Math.Round(((coord - origin) * 65535.0) / Math.Max(1, extent - 1));

        const uint absFlags = NativeConstants.MOUSEEVENTF_MOVE |
                              NativeConstants.MOUSEEVENTF_ABSOLUTE |
                              NativeConstants.MOUSEEVENTF_VIRTUALDESK;

        var nudge = new INPUT
        {
            type = NativeConstants.INPUT_MOUSE,
            U = new InputUnion
            {
                mi = new MOUSEINPUT
                {
                    dx = ToAbs(pt.X + 3, vx, vw),
                    dy = ToAbs(pt.Y, vy, vh),
                    dwFlags = absFlags
                }
            }
        };

        var restore = new INPUT
        {
            type = NativeConstants.INPUT_MOUSE,
            U = new InputUnion
            {
                mi = new MOUSEINPUT
                {
                    dx = ToAbs(pt.X, vx, vw),
                    dy = ToAbs(pt.Y, vy, vh),
                    dwFlags = absFlags
                }
            }
        };

        int size = Marshal.SizeOf<INPUT>();
        NativeMethods.SendInput(1, [nudge], size);
        await Task.Delay(12);
        NativeMethods.SendInput(1, [restore], size);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke();
        }

        return IntPtr.Zero;
    }

    public void Dispose()
    {
        _captureGuardTimer.Stop();
        NativeMethods.ClipCursor(IntPtr.Zero);
        UnregisterGlobalHotkey();
        if (_hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource = null;
        }
        _toggleLock.Dispose();
    }
}
