using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using ScrcpyDeck.Interop;

namespace ScrcpyDeck.UI.Controls;

/// <summary>
/// Hosts the native SDL3 Direct3D/OpenGL window of scrcpy directly inside ScrcpyDeck's WPF visual tree
/// as a borderless WS_CHILD viewport — zero external window or taskbar entry ever appears, and hovering
/// the cursor over the Android view seamlessly routes both mouse and keyboard input to Android.
/// </summary>
public sealed class NativeVideoHost : HwndHost
{
    private IntPtr _hostHwnd;
    private IntPtr _attachedScrcpyHwnd;
    private int _hostPixelWidth = 1;
    private int _hostPixelHeight = 1;
    private Rect _lastBoundingBox;
    private bool _hasBoundingBox;
    private FrameworkElement? _clipViewportElement;
    private bool _hoverAutoFocusEnabled = true;
    private bool _wasCursorOverVideo;
    private DateTime _hoverEnteredUtc = DateTime.MinValue;
    private readonly DispatcherTimer _boundsGuardTimer;
    private readonly DispatcherTimer _hoverFocusTimer;

    public IntPtr HostHwnd => _hostHwnd;
    public IntPtr AttachedScrcpyHwnd => _attachedScrcpyHwnd;
    public bool HasAttachedWindow => _attachedScrcpyHwnd != IntPtr.Zero && NativeMethods.IsWindow(_attachedScrcpyHwnd);

    public bool HoverAutoFocusEnabled
    {
        get => _hoverAutoFocusEnabled;
        set
        {
            _hoverAutoFocusEnabled = value;
            if (!value)
            {
                _wasCursorOverVideo = false;
                _hoverFocusTimer.Stop();
            }
            else if (HasAttachedWindow && !_hoverFocusTimer.IsEnabled)
            {
                _hoverFocusTimer.Start();
            }
        }
    }

    public FrameworkElement? ClipViewportElement
    {
        get => _clipViewportElement;
        set
        {
            _clipViewportElement = value;
            UpdateViewportClipRegion();
        }
    }

    public NativeVideoHost()
    {
        _boundsGuardTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(220)
        };
        _boundsGuardTimer.Tick += (_, _) => EnsureChildFillsHost();

        _hoverFocusTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(50)
        };
        _hoverFocusTimer.Tick += OnHoverFocusTick;
    }

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        int style = (int)(NativeConstants.WS_CHILD | NativeConstants.WS_VISIBLE |
                          NativeConstants.WS_CLIPCHILDREN | NativeConstants.WS_CLIPSIBLINGS) |
                    NativeConstants.SS_NOTIFY;

        _hostHwnd = NativeMethods.CreateWindowExW(
            0,
            "Static",
            string.Empty,
            style,
            0,
            0,
            Math.Max(1, _hostPixelWidth),
            Math.Max(1, _hostPixelHeight),
            hwndParent.Handle,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        return new HandleRef(this, _hostHwnd);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        _boundsGuardTimer.Stop();
        _hoverFocusTimer.Stop();
        _wasCursorOverVideo = false;
        _attachedScrcpyHwnd = IntPtr.Zero;

        if (hwnd.Handle != IntPtr.Zero)
        {
            NativeMethods.DestroyWindow(hwnd.Handle);
        }
        _hostHwnd = IntPtr.Zero;
    }

    protected override void OnWindowPositionChanged(Rect rcBoundingBox)
    {
        base.OnWindowPositionChanged(rcBoundingBox);

        _lastBoundingBox = rcBoundingBox;
        _hasBoundingBox = true;
        _hostPixelWidth = Math.Max(1, (int)Math.Round(rcBoundingBox.Width));
        _hostPixelHeight = Math.Max(1, (int)Math.Round(rcBoundingBox.Height));

        SyncChildBounds(forceFrameChange: false);
        UpdateViewportClipRegion();
    }

    public void RefreshViewportClip() => UpdateViewportClipRegion();

    public bool AttachScrcpyWindow(IntPtr scrcpyHwnd)
    {
        if (_hostHwnd == IntPtr.Zero || scrcpyHwnd == IntPtr.Zero || !NativeMethods.IsWindow(scrcpyHwnd))
        {
            return false;
        }

        _attachedScrcpyHwnd = scrcpyHwnd;

        NativeMethods.SetWindowLongPtr(scrcpyHwnd, NativeConstants.GWLP_HWNDPARENT, IntPtr.Zero);
        NativeMethods.SetWindowRgn(scrcpyHwnd, IntPtr.Zero, bRedraw: false);

        ApplyEmbeddedChildStyles(scrcpyHwnd);
        NativeMethods.SetParent(scrcpyHwnd, _hostHwnd);

        if (NativeMethods.GetClientRect(_hostHwnd, out var rc))
        {
            _hostPixelWidth = Math.Max(1, rc.Width);
            _hostPixelHeight = Math.Max(1, rc.Height);
        }

        SyncChildBounds(forceFrameChange: true);
        UpdateViewportClipRegion();
        _wasCursorOverVideo = false;
        _boundsGuardTimer.Start();
        if (_hoverAutoFocusEnabled)
        {
            _hoverFocusTimer.Start();
        }
        else
        {
            _hoverFocusTimer.Stop();
        }
        return true;
    }

    public IntPtr DetachScrcpyWindow()
    {
        _boundsGuardTimer.Stop();
        _hoverFocusTimer.Stop();
        _wasCursorOverVideo = false;
        IntPtr detached = _attachedScrcpyHwnd;
        _attachedScrcpyHwnd = IntPtr.Zero;

        if (detached != IntPtr.Zero && NativeMethods.IsWindow(detached))
        {
            NativeMethods.SetWindowRgn(detached, IntPtr.Zero, bRedraw: false);
        }

        return detached;
    }

    private static void ApplyEmbeddedChildStyles(IntPtr scrcpyHwnd)
    {
        long style = NativeMethods.GetWindowLongPtr(scrcpyHwnd, NativeConstants.GWL_STYLE).ToInt64();
        style &= ~(NativeConstants.WS_POPUP | NativeConstants.WS_CAPTION | NativeConstants.WS_THICKFRAME |
                   NativeConstants.WS_MINIMIZEBOX | NativeConstants.WS_MAXIMIZEBOX | NativeConstants.WS_SYSMENU);
        style |= NativeConstants.WS_CHILD | NativeConstants.WS_VISIBLE | NativeConstants.WS_CLIPSIBLINGS;
        NativeMethods.SetWindowLongPtr(scrcpyHwnd, NativeConstants.GWL_STYLE, new IntPtr(style));

        long exStyle = NativeMethods.GetWindowLongPtr(scrcpyHwnd, NativeConstants.GWL_EXSTYLE).ToInt64();
        exStyle &= ~(NativeConstants.WS_EX_APPWINDOW | NativeConstants.WS_EX_TOOLWINDOW | NativeConstants.WS_EX_LAYERED);
        NativeMethods.SetWindowLongPtr(scrcpyHwnd, NativeConstants.GWL_EXSTYLE, new IntPtr(exStyle));
    }

    private void OnHoverFocusTick(object? sender, EventArgs e)
    {
        if (!_hoverAutoFocusEnabled || _attachedScrcpyHwnd == IntPtr.Zero || _hostHwnd == IntPtr.Zero)
        {
            _hoverFocusTimer.Stop();
            return;
        }

        if (!NativeMethods.IsWindow(_attachedScrcpyHwnd))
        {
            _attachedScrcpyHwnd = IntPtr.Zero;
            _boundsGuardTimer.Stop();
            _hoverFocusTimer.Stop();
            return;
        }

        IntPtr hostRootHwnd = NativeMethods.GetAncestor(_hostHwnd, NativeConstants.GA_ROOT);
        if (hostRootHwnd == IntPtr.Zero ||
            !NativeMethods.IsWindowVisible(hostRootHwnd) ||
            !NativeMethods.IsWindowEnabled(hostRootHwnd) ||
            Mouse.Captured is not null)
        {
            return;
        }

        if (!NativeMethods.GetCursorPos(out var cursorPt))
        {
            return;
        }

        IntPtr hitHwnd = NativeMethods.WindowFromPoint(cursorPt);
        bool isCursorOverVideo = hitHwnd == _attachedScrcpyHwnd || hitHwnd == _hostHwnd;

        if (isCursorOverVideo)
        {
            DateTime now = DateTime.UtcNow;
            if (!_wasCursorOverVideo)
            {
                _wasCursorOverVideo = true;
                _hoverEnteredUtc = now;
            }

            IntPtr currentFg = NativeMethods.GetForegroundWindow();
            if (currentFg == hostRootHwnd)
            {
                EnsureWin32FocusOnChild(_attachedScrcpyHwnd);
            }
            else if (!IsAnyMouseButtonDown() && (now - _hoverEnteredUtc).TotalMilliseconds >= 130)
            {
                Win32WindowHelper.SendHarmlessForegroundUnlockKeyUp();
                Win32WindowHelper.AttachAndFocusWindow(hostRootHwnd, _attachedScrcpyHwnd);
            }
        }
        else if (_wasCursorOverVideo)
        {
            _wasCursorOverVideo = false;
            if (!IsAnyMouseButtonDown() && NativeMethods.GetForegroundWindow() == hostRootHwnd)
            {
                ReleaseWin32FocusBackToHost(hostRootHwnd, _attachedScrcpyHwnd);
            }
        }
    }

    private static void EnsureWin32FocusOnChild(IntPtr scrcpyChildHwnd)
    {
        var guiInfo = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (NativeMethods.GetGUIThreadInfo(0, ref guiInfo) && guiInfo.hwndFocus == scrcpyChildHwnd)
        {
            return;
        }

        SetFocusAttached(scrcpyChildHwnd, scrcpyChildHwnd);
    }

    private static void ReleaseWin32FocusBackToHost(IntPtr hostRootHwnd, IntPtr scrcpyChildHwnd)
    {
        var guiInfo = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (NativeMethods.GetGUIThreadInfo(0, ref guiInfo) && guiInfo.hwndFocus != scrcpyChildHwnd)
        {
            return;
        }

        SetFocusAttached(hostRootHwnd, scrcpyChildHwnd);
    }

    private static void SetFocusAttached(IntPtr targetFocusHwnd, IntPtr threadOwnerHwnd)
    {
        uint currentThread = NativeMethods.GetCurrentThreadId();
        uint targetThread = NativeMethods.GetWindowThreadProcessId(threadOwnerHwnd, out _);
        bool attached = false;
        try
        {
            if (targetThread != 0 && currentThread != targetThread)
            {
                attached = NativeMethods.AttachThreadInput(currentThread, targetThread, true);
            }
            NativeMethods.SetFocus(targetFocusHwnd);
        }
        finally
        {
            if (attached)
            {
                NativeMethods.AttachThreadInput(currentThread, targetThread, false);
            }
        }
    }

    private static bool IsAnyMouseButtonDown() =>
        (NativeMethods.GetAsyncKeyState(NativeConstants.VK_LBUTTON) & 0x8000) != 0 ||
        (NativeMethods.GetAsyncKeyState(NativeConstants.VK_RBUTTON) & 0x8000) != 0 ||
        (NativeMethods.GetAsyncKeyState(NativeConstants.VK_MBUTTON) & 0x8000) != 0;

    private void UpdateViewportClipRegion()
    {
        if (_hostHwnd == IntPtr.Zero || !NativeMethods.IsWindow(_hostHwnd))
        {
            return;
        }

        if (_clipViewportElement is null || !_hasBoundingBox)
        {
            ApplyRegionToHostAndChild(IntPtr.Zero, clearOnly: true);
            return;
        }

        Window? parentWindow = Window.GetWindow(this);
        if (parentWindow is null || !parentWindow.IsVisible)
        {
            return;
        }

        PresentationSource? source = PresentationSource.FromVisual(parentWindow);
        if (source?.CompositionTarget is null ||
            _clipViewportElement.ActualWidth <= 0 ||
            _clipViewportElement.ActualHeight <= 0)
        {
            return;
        }

        try
        {
            Point topLeftDip = _clipViewportElement.TransformToAncestor(parentWindow).Transform(new Point(0, 0));
            Point bottomRightDip = _clipViewportElement.TransformToAncestor(parentWindow)
                .Transform(new Point(_clipViewportElement.ActualWidth, _clipViewportElement.ActualHeight));

            Matrix toDevice = source.CompositionTarget.TransformToDevice;
            Point clipTopLeft = toDevice.Transform(topLeftDip);
            Point clipBottomRight = toDevice.Transform(bottomRightDip);

            int hostW = Math.Max(1, _hostPixelWidth);
            int hostH = Math.Max(1, _hostPixelHeight);

            int left = Math.Max(0, (int)Math.Floor(clipTopLeft.X - _lastBoundingBox.Left));
            int top = Math.Max(0, (int)Math.Floor(clipTopLeft.Y - _lastBoundingBox.Top));
            int right = Math.Min(hostW, (int)Math.Ceiling(clipBottomRight.X - _lastBoundingBox.Left));
            int bottom = Math.Min(hostH, (int)Math.Ceiling(clipBottomRight.Y - _lastBoundingBox.Top));

            if (left <= 0 && top <= 0 && right >= hostW && bottom >= hostH)
            {
                ApplyRegionToHostAndChild(IntPtr.Zero, clearOnly: true);
            }
            else if (left >= right || top >= bottom)
            {
                ApplyRectRegionToHostAndChild(0, 0, 0, 0);
            }
            else
            {
                ApplyRectRegionToHostAndChild(left, top, right, bottom);
            }
        }
        catch
        {
            // Ignore transient visual tree disconnects during dock/detach transitions
        }
    }

    private void ApplyRegionToHostAndChild(IntPtr hrgn, bool clearOnly)
    {
        if (clearOnly)
        {
            NativeMethods.SetWindowRgn(_hostHwnd, IntPtr.Zero, bRedraw: true);
            if (_attachedScrcpyHwnd != IntPtr.Zero && NativeMethods.IsWindow(_attachedScrcpyHwnd))
            {
                NativeMethods.SetWindowRgn(_attachedScrcpyHwnd, IntPtr.Zero, bRedraw: true);
            }
        }
        else if (hrgn != IntPtr.Zero)
        {
            NativeMethods.SetWindowRgn(_hostHwnd, hrgn, bRedraw: true);
        }
    }

    private void ApplyRectRegionToHostAndChild(int left, int top, int right, int bottom)
    {
        ApplyRectRegion(_hostHwnd, left, top, right, bottom);
        if (_attachedScrcpyHwnd != IntPtr.Zero && NativeMethods.IsWindow(_attachedScrcpyHwnd))
        {
            ApplyRectRegion(_attachedScrcpyHwnd, left, top, right, bottom);
        }
    }

    private static void ApplyRectRegion(IntPtr hwnd, int left, int top, int right, int bottom)
    {
        IntPtr rgn = NativeMethods.CreateRectRgn(left, top, right, bottom);
        if (rgn != IntPtr.Zero && NativeMethods.SetWindowRgn(hwnd, rgn, bRedraw: true) == 0)
        {
            NativeMethods.DeleteObject(rgn);
        }
    }

    private void EnsureChildFillsHost()
    {
        if (_attachedScrcpyHwnd == IntPtr.Zero || _hostHwnd == IntPtr.Zero)
        {
            return;
        }

        if (!NativeMethods.IsWindow(_attachedScrcpyHwnd))
        {
            _attachedScrcpyHwnd = IntPtr.Zero;
            _boundsGuardTimer.Stop();
            _hoverFocusTimer.Stop();
            return;
        }

        if (NativeMethods.GetClientRect(_hostHwnd, out var hostRc))
        {
            int w = Math.Max(1, hostRc.Width);
            int h = Math.Max(1, hostRc.Height);
            _hostPixelWidth = w;
            _hostPixelHeight = h;

            long style = NativeMethods.GetWindowLongPtr(_attachedScrcpyHwnd, NativeConstants.GWL_STYLE).ToInt64();
            if ((style & NativeConstants.WS_CHILD) == 0 || (style & NativeConstants.WS_CAPTION) != 0)
            {
                ApplyEmbeddedChildStyles(_attachedScrcpyHwnd);
                NativeMethods.SetParent(_attachedScrcpyHwnd, _hostHwnd);
                SyncChildBounds(forceFrameChange: true);
                UpdateViewportClipRegion();
                return;
            }

            if (NativeMethods.GetWindowRect(_attachedScrcpyHwnd, out var childRc))
            {
                if (Math.Abs(childRc.Width - w) > 1 || Math.Abs(childRc.Height - h) > 1)
                {
                    SyncChildBounds(forceFrameChange: false);
                }
            }
        }
    }

    private void SyncChildBounds(bool forceFrameChange)
    {
        if (_attachedScrcpyHwnd == IntPtr.Zero || !NativeMethods.IsWindow(_attachedScrcpyHwnd))
        {
            return;
        }

        uint flags = NativeConstants.SWP_NOZORDER | NativeConstants.SWP_NOACTIVATE | NativeConstants.SWP_SHOWWINDOW;
        if (forceFrameChange)
        {
            flags |= NativeConstants.SWP_FRAMECHANGED;
        }

        NativeMethods.SetWindowPos(
            _attachedScrcpyHwnd,
            IntPtr.Zero,
            0,
            0,
            Math.Max(1, _hostPixelWidth),
            Math.Max(1, _hostPixelHeight),
            flags);
    }
}
