using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;
using ScrcpyDeck.UI.Controls;

namespace ScrcpyDeck.UI.Windows;

public partial class AndroidDisplayWindow : Window
{
    private const int FullscreenHotkeyId = 0x5346; // "SF" - ScrcpyDeck Fullscreen

    private HwndSource? _hwndSource;
    private IntPtr _hwnd;
    private bool _f11HotkeyRegistered;

    private AppThemeMode _theme;
    private bool _isFullscreen;
    private bool _returnToDockedOnExitFullscreen;
    private bool _allowCloseWithoutDock;

    private WindowStyle _savedWindowStyle = WindowStyle.SingleBorderWindow;
    private ResizeMode _savedResizeMode = ResizeMode.CanResize;
    private WindowState _savedWindowState = WindowState.Normal;
    private Rect _savedBounds = new(120, 80, 520, 700);
    private bool _savedTopmost;

    private FullscreenHudWindow? _hudWindow;
    private readonly DispatcherTimer _hudHoverTimer;
    private DateTime _hudAutoHideDeadlineUtc = DateTime.MinValue;
    private Rect _activeMonitorBoundsPx;
    private Rect _activeMonitorBoundsDip;

    public NativeVideoHost VideoHost => DetachedVideoHost;
    public bool IsFullscreen => _isFullscreen;
    public IntPtr WindowHandle => _hwnd;
    public Func<bool>? ShouldUseDefaultF11Hotkey { get; set; }

    public event Action? BackRequested;
    public event Action? HomeRequested;
    public event Action? AppSwitchRequested;
    public event Action<bool>? DockRequested;
    public event Action<bool>? FullscreenStateChanged;

    public AndroidDisplayWindow(AppThemeMode theme)
    {
        InitializeComponent();
        _theme = theme;

        _hudHoverTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(110)
        };
        _hudHoverTimer.Tick += OnHudHoverTick;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            _hwndSource = HwndSource.FromHwnd(_hwnd);
            _hwndSource?.AddHook(WndProc);
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(_hwnd, _theme == AppThemeMode.Dark, roundedCorners: !_isFullscreen);
        };
    }

    public void ApplyTheme(AppThemeMode theme)
    {
        _theme = theme;
        if (_hwnd != IntPtr.Zero)
        {
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(_hwnd, _theme == AppThemeMode.Dark, roundedCorners: !_isFullscreen);
        }
    }

    public void SetStageStatus(string statusText, bool hasActiveVideo)
    {
        StageStatusText.Text = statusText;
        Title = hasActiveVideo ? $"ScrcpyDeck — {statusText}" : LocalizationManager.Get("Str_DetachedDisplay_WindowTitle");
        PlaceholderText.Visibility = hasActiveVideo ? Visibility.Collapsed : Visibility.Visible;
        DetachedVideoHost.Visibility = hasActiveVideo ? Visibility.Visible : Visibility.Hidden;
        _hudWindow?.UpdateHeader(statusText, showSeparateDockButton: !_returnToDockedOnExitFullscreen);
    }

    public void EnterFullscreen(bool returnToDockedOnExit, IntPtr preferredMonitorReferenceHwnd = default)
    {
        if (_isFullscreen)
        {
            _returnToDockedOnExitFullscreen = returnToDockedOnExit;
            _hudWindow?.UpdateHeader(StageStatusText.Text, showSeparateDockButton: !_returnToDockedOnExitFullscreen);
            ShowFullscreenHudTemporarily(2600);
            return;
        }

        _returnToDockedOnExitFullscreen = returnToDockedOnExit;

        _savedWindowStyle = WindowStyle;
        _savedResizeMode = ResizeMode;
        _savedWindowState = WindowState;
        _savedTopmost = Topmost;
        if (WindowState == WindowState.Normal)
        {
            _savedBounds = new Rect(Left, Top, Width, Height);
        }
        else if (!RestoreBounds.IsEmpty)
        {
            _savedBounds = RestoreBounds;
        }

        IntPtr monitorRefHwnd = preferredMonitorReferenceHwnd != IntPtr.Zero
            ? preferredMonitorReferenceHwnd
            : new WindowInteropHelper(this).EnsureHandle();

        _activeMonitorBoundsPx = Win32WindowHelper.GetMonitorBoundsPixels(monitorRefHwnd);

        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget is not null)
        {
            var fromDevice = source.CompositionTarget.TransformFromDevice;
            var tl = fromDevice.Transform(_activeMonitorBoundsPx.TopLeft);
            var br = fromDevice.Transform(_activeMonitorBoundsPx.BottomRight);
            _activeMonitorBoundsDip = new Rect(tl, br);
        }
        else
        {
            _activeMonitorBoundsDip = _activeMonitorBoundsPx;
        }

        _isFullscreen = true;
        NormalToolbarBorder.Visibility = Visibility.Collapsed;

        WindowState = WindowState.Normal;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        Left = _activeMonitorBoundsDip.Left;
        Top = _activeMonitorBoundsDip.Top;
        Width = _activeMonitorBoundsDip.Width;
        Height = _activeMonitorBoundsDip.Height;

        if (_hwnd != IntPtr.Zero)
        {
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(_hwnd, isDark: true, roundedCorners: false);
        }

        EnsureFullscreenHudCreated();
        ShowFullscreenHudTemporarily(2800);
        _hudHoverTimer.Start();

        Activate();
        RegisterForegroundF11Hotkey();
        FullscreenStateChanged?.Invoke(true);
    }

    public void ExitFullscreen(bool forceStayDetached = false)
    {
        if (!_isFullscreen)
        {
            return;
        }

        _hudHoverTimer.Stop();
        HideFullscreenHud();
        _isFullscreen = false;

        bool shouldDockAfterExit = _returnToDockedOnExitFullscreen && !forceStayDetached;
        _returnToDockedOnExitFullscreen = false;

        if (shouldDockAfterExit)
        {
            FullscreenStateChanged?.Invoke(false);
            DockRequested?.Invoke(false);
            return;
        }

        WindowStyle = _savedWindowStyle;
        ResizeMode = _savedResizeMode;
        Topmost = _savedTopmost;
        NormalToolbarBorder.Visibility = Visibility.Visible;

        Left = _savedBounds.Left;
        Top = _savedBounds.Top;
        Width = Math.Max(MinWidth, _savedBounds.Width);
        Height = Math.Max(MinHeight, _savedBounds.Height);
        WindowState = _savedWindowState == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;

        if (_hwnd != IntPtr.Zero)
        {
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(_hwnd, _theme == AppThemeMode.Dark, roundedCorners: true);
        }

        FullscreenStateChanged?.Invoke(false);
    }

    public void CloseWithoutDocking()
    {
        _allowCloseWithoutDock = true;
        _hudHoverTimer.Stop();
        CloseFullscreenHud();
        UnregisterForegroundF11Hotkey();
        Close();
    }

    private void EnsureFullscreenHudCreated()
    {
        if (_hudWindow is not null)
        {
            _hudWindow.UpdateHeader(StageStatusText.Text, showSeparateDockButton: !_returnToDockedOnExitFullscreen);
            return;
        }

        _hudWindow = new FullscreenHudWindow { Owner = this };
        _hudWindow.BackRequested += () => BackRequested?.Invoke();
        _hudWindow.HomeRequested += () => HomeRequested?.Invoke();
        _hudWindow.AppSwitchRequested += () => AppSwitchRequested?.Invoke();
        _hudWindow.DockRequested += () =>
        {
            _returnToDockedOnExitFullscreen = true;
            ExitFullscreen(forceStayDetached: false);
        };
        _hudWindow.ExitFullscreenRequested += () => ExitFullscreen(forceStayDetached: false);
        _hudWindow.UpdateHeader(StageStatusText.Text, showSeparateDockButton: !_returnToDockedOnExitFullscreen);
    }

    private void ShowFullscreenHudTemporarily(int holdMs)
    {
        if (!_isFullscreen || _hudWindow is null)
        {
            return;
        }

        _hudAutoHideDeadlineUtc = DateTime.UtcNow.AddMilliseconds(holdMs);
        if (!_hudWindow.IsVisible)
        {
            _hudWindow.Show();
        }
        _hudWindow.PositionAtMonitorTopCenter(_activeMonitorBoundsDip);
    }

    private void HideFullscreenHud()
    {
        if (_hudWindow is { IsVisible: true })
        {
            _hudWindow.Hide();
        }
    }

    private void CloseFullscreenHud()
    {
        if (_hudWindow is not null)
        {
            try
            {
                _hudWindow.Close();
            }
            catch
            {
                // Ignored during shutdown
            }
            _hudWindow = null;
        }
    }

    private void OnHudHoverTick(object? sender, EventArgs e)
    {
        if (!_isFullscreen || _hudWindow is null)
        {
            return;
        }

        IntPtr fg = NativeMethods.GetForegroundWindow();
        IntPtr hudHwnd = new WindowInteropHelper(_hudWindow).Handle;
        if (fg != _hwnd && fg != hudHwnd)
        {
            HideFullscreenHud();
            return;
        }

        if (!NativeMethods.GetCursorPos(out var pt))
        {
            return;
        }

        bool cursorNearTopEdge =
            pt.X >= _activeMonitorBoundsPx.Left &&
            pt.X <= _activeMonitorBoundsPx.Right &&
            pt.Y >= _activeMonitorBoundsPx.Top &&
            pt.Y <= _activeMonitorBoundsPx.Top + 12;

        bool cursorInsideHud = _hudWindow.IsVisible &&
                               hudHwnd != IntPtr.Zero &&
                               NativeMethods.GetWindowRect(hudHwnd, out var hudRect) &&
                               pt.X >= hudRect.Left && pt.X <= hudRect.Right &&
                               pt.Y >= hudRect.Top && pt.Y <= hudRect.Bottom;

        if (cursorNearTopEdge || cursorInsideHud)
        {
            ShowFullscreenHudTemporarily(1400);
        }
        else if (_hudWindow.IsVisible && DateTime.UtcNow >= _hudAutoHideDeadlineUtc)
        {
            HideFullscreenHud();
        }
    }

    private void RegisterForegroundF11Hotkey()
    {
        if (_hwnd == IntPtr.Zero || _f11HotkeyRegistered)
        {
            return;
        }

        if (ShouldUseDefaultF11Hotkey is not null && !ShouldUseDefaultF11Hotkey())
        {
            return;
        }

        _f11HotkeyRegistered = NativeMethods.RegisterHotKey(_hwnd, FullscreenHotkeyId, NativeConstants.MOD_NOREPEAT, NativeConstants.VK_F11);
    }

    public void RefreshF11HotkeyRegistration()
    {
        bool shouldUse = ShouldUseDefaultF11Hotkey is null || ShouldUseDefaultF11Hotkey();
        if (!shouldUse)
        {
            UnregisterForegroundF11Hotkey();
        }
        else if (IsActive)
        {
            RegisterForegroundF11Hotkey();
        }
    }

    private void UnregisterForegroundF11Hotkey()
    {
        if (_hwnd != IntPtr.Zero && _f11HotkeyRegistered)
        {
            NativeMethods.UnregisterHotKey(_hwnd, FullscreenHotkeyId);
            _f11HotkeyRegistered = false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeConstants.WM_HOTKEY && wParam.ToInt32() == FullscreenHotkeyId)
        {
            handled = true;
            if (_isFullscreen)
            {
                ExitFullscreen(forceStayDetached: false);
            }
            else
            {
                EnterFullscreen(returnToDockedOnExit: false, preferredMonitorReferenceHwnd: _hwnd);
            }
        }

        return IntPtr.Zero;
    }

    private void OnWindowActivated(object? sender, EventArgs e) => RegisterForegroundF11Hotkey();

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (_hudWindow is not null)
        {
            IntPtr hudHwnd = new WindowInteropHelper(_hudWindow).Handle;
            if (hudHwnd != IntPtr.Zero && NativeMethods.GetForegroundWindow() == hudHwnd)
            {
                return;
            }
        }

        UnregisterForegroundF11Hotkey();
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11 && (ShouldUseDefaultF11Hotkey is null || ShouldUseDefaultF11Hotkey()))
        {
            e.Handled = true;
            if (_isFullscreen)
            {
                ExitFullscreen(forceStayDetached: false);
            }
            else
            {
                EnterFullscreen(returnToDockedOnExit: false, preferredMonitorReferenceHwnd: _hwnd);
            }
        }
        else if (e.Key == Key.Escape && _isFullscreen)
        {
            e.Handled = true;
            ExitFullscreen(forceStayDetached: false);
        }
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        _hudHoverTimer.Stop();
        CloseFullscreenHud();
        UnregisterForegroundF11Hotkey();

        if (_hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource = null;
        }

        if (!_allowCloseWithoutDock)
        {
            _isFullscreen = false;
            DockRequested?.Invoke(true);
        }
    }

    private void OnToggleTopmostClicked(object sender, RoutedEventArgs e)
    {
        Topmost = !Topmost;
        UpdatePinVisual();
    }

    private void UpdatePinVisual()
    {
        if (Topmost)
        {
            PinTopmostButton.Foreground = (Brush)FindResource("AccentBrush");
            PinTopmostButton.ToolTip = LocalizationManager.Tr("Unpin Always on Top (active)", "Lepas sematan Selalu di Atas (aktif)");
        }
        else
        {
            PinTopmostButton.ClearValue(ForegroundProperty);
            PinTopmostButton.SetResourceReference(ToolTipProperty, "Str_DetachedDisplay_PinTip");
        }
    }

    private void OnBackClicked(object sender, RoutedEventArgs e) => BackRequested?.Invoke();
    private void OnHomeClicked(object sender, RoutedEventArgs e) => HomeRequested?.Invoke();
    private void OnAppSwitchClicked(object sender, RoutedEventArgs e) => AppSwitchRequested?.Invoke();

    private void OnFullscreenClicked(object sender, RoutedEventArgs e) =>
        EnterFullscreen(returnToDockedOnExit: false, preferredMonitorReferenceHwnd: _hwnd);

    private void OnDockClicked(object sender, RoutedEventArgs e) => DockRequested?.Invoke(false);
}
