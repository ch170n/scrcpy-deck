using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace ScrcpyDeck.Interop;

/// <summary>
/// Shared Win32 window, monitor, DWM, focus, and hotkey formatting utilities
/// used across UI controls, dialogs, and interop services.
/// </summary>
public static class Win32WindowHelper
{
    public static void ApplyImmersiveDarkTitleBar(IntPtr hwnd, bool isDark, bool roundedCorners = true)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        try
        {
            int useDark = isDark ? 1 : 0;
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeConstants.DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDark, sizeof(int));

            int roundPref = roundedCorners ? NativeConstants.DWMWCP_ROUND : NativeConstants.DWMWCP_DONOTROUND;
            NativeMethods.DwmSetWindowAttribute(hwnd, NativeConstants.DWMWA_WINDOW_CORNER_PREFERENCE, ref roundPref, sizeof(int));
        }
        catch
        {
            // Older Windows 10 builds may not expose DWM corner or dark title bar attributes
        }
    }

    public static void ApplyNativeMenuTheme(bool isDark)
    {
        try
        {
            // PreferredAppMode: 1 = AllowDark, 2 = ForceDark, 3 = ForceLight
            NativeMethods.SetPreferredAppMode(isDark ? 2 : 3);
            NativeMethods.FlushMenuThemes();
        }
        catch
        {
            // Unavailable on older Windows 10 releases prior to 1903
        }
    }

    public static Rect GetMonitorBoundsPixels(IntPtr referenceHwnd)
    {
        if (referenceHwnd != IntPtr.Zero)
        {
            IntPtr hMon = NativeMethods.MonitorFromWindow(referenceHwnd, NativeConstants.MONITOR_DEFAULTTONEAREST);
            if (hMon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (NativeMethods.GetMonitorInfoW(hMon, ref mi))
                {
                    return new Rect(
                        mi.rcMonitor.Left,
                        mi.rcMonitor.Top,
                        Math.Max(1, mi.rcMonitor.Width),
                        Math.Max(1, mi.rcMonitor.Height));
                }
            }
        }

        int screenW = Math.Max(640, NativeMethods.GetSystemMetrics(NativeConstants.SM_CXSCREEN));
        int screenH = Math.Max(480, NativeMethods.GetSystemMetrics(NativeConstants.SM_CYSCREEN));
        return new Rect(0, 0, screenW, screenH);
    }

    public static void SendHarmlessForegroundUnlockKeyUp()
    {
        var unlockInput = new INPUT
        {
            type = NativeConstants.INPUT_KEYBOARD,
            U = new InputUnion
            {
                ki = new KEYBDINPUT
                {
                    wVk = NativeConstants.VK_UNLOCK_NOOP,
                    dwFlags = NativeConstants.KEYEVENTF_KEYUP
                }
            }
        };
        NativeMethods.SendInput(1, [unlockInput], Marshal.SizeOf<INPUT>());
    }

    public static void ForceForegroundWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        try
        {
            NativeMethods.SetForegroundWindow(hwnd);
        }
        catch
        {
            // Ignored
        }
    }

    public static void FlashWindowForAttention(IntPtr hwnd, uint flashCount = 3)
    {
        try
        {
            NativeMethods.MessageBeep(NativeConstants.MB_ICONEXCLAMATION);
            if (hwnd == IntPtr.Zero)
            {
                return;
            }

            var info = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf<FLASHWINFO>(),
                hwnd = hwnd,
                dwFlags = NativeConstants.FLASHW_ALL,
                uCount = flashCount,
                dwTimeout = 65
            };
            NativeMethods.FlashWindowEx(ref info);
        }
        catch
        {
            // Ignored on restricted desktop sessions
        }
    }

    public static void AttachAndFocusWindow(IntPtr targetForegroundHwnd, IntPtr? childFocusHwnd = null)
    {
        var foregroundHwnd = NativeMethods.GetForegroundWindow();
        var focusTarget = childFocusHwnd ?? targetForegroundHwnd;

        if (foregroundHwnd == targetForegroundHwnd && childFocusHwnd is null)
        {
            NativeMethods.SetFocus(focusTarget);
            return;
        }

        uint foregroundThread = foregroundHwnd != IntPtr.Zero
            ? NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out _)
            : 0;
        uint currentThread = NativeMethods.GetCurrentThreadId();
        uint targetThread = NativeMethods.GetWindowThreadProcessId(focusTarget, out _);

        bool attachedCurrent = false;
        bool attachedTarget = false;

        try
        {
            if (foregroundThread != 0 && foregroundThread != currentThread)
            {
                attachedCurrent = NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);
            }

            if (targetThread != 0 && targetThread != currentThread)
            {
                uint attachPeer = foregroundThread != 0 && foregroundThread != targetThread
                    ? foregroundThread
                    : currentThread;
                if (targetThread != attachPeer)
                {
                    attachedTarget = NativeMethods.AttachThreadInput(targetThread, attachPeer, true);
                }
            }

            NativeMethods.BringWindowToTop(targetForegroundHwnd);
            NativeMethods.SetForegroundWindow(targetForegroundHwnd);
            NativeMethods.SetFocus(focusTarget);
        }
        finally
        {
            if (attachedTarget)
            {
                uint attachPeer = foregroundThread != 0 && foregroundThread != targetThread
                    ? foregroundThread
                    : currentThread;
                NativeMethods.AttachThreadInput(targetThread, attachPeer, false);
            }

            if (attachedCurrent)
            {
                NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }

    public static string GetClassNameSafe(IntPtr hwnd)
    {
        var sb = new StringBuilder(128);
        int len = NativeMethods.GetClassNameW(hwnd, sb, sb.Capacity);
        return len > 0 ? sb.ToString(0, len) : string.Empty;
    }

    public static uint ToWin32Modifiers(ModifierKeys wpfMods)
    {
        uint mods = 0;
        if ((wpfMods & ModifierKeys.Control) != 0) mods |= NativeConstants.MOD_CONTROL;
        if ((wpfMods & ModifierKeys.Alt) != 0) mods |= NativeConstants.MOD_ALT;
        if ((wpfMods & ModifierKeys.Shift) != 0) mods |= NativeConstants.MOD_SHIFT;
        if ((wpfMods & ModifierKeys.Windows) != 0) mods |= NativeConstants.MOD_WIN;
        return mods;
    }

    public static string FormatHotkeyText(uint modifiers, uint virtualKey)
    {
        var parts = new List<string>(5);
        if ((modifiers & NativeConstants.MOD_CONTROL) != 0) parts.Add("Ctrl");
        if ((modifiers & NativeConstants.MOD_ALT) != 0) parts.Add("Alt");
        if ((modifiers & NativeConstants.MOD_SHIFT) != 0) parts.Add("Shift");
        if ((modifiers & NativeConstants.MOD_WIN) != 0) parts.Add("Win");

        var key = KeyInterop.KeyFromVirtualKey((int)virtualKey);
        string keyText = key switch
        {
            Key.None => $"0x{virtualKey:X2}",
            >= Key.D0 and <= Key.D9 => ((char)('0' + (key - Key.D0))).ToString(),
            Key.Oem3 => "`",
            Key.OemMinus => "-",
            Key.OemPlus => "=",
            Key.OemOpenBrackets => "[",
            Key.Oem6 => "]",
            Key.Oem5 => "\\",
            Key.Oem1 => ";",
            Key.OemQuotes => "'",
            Key.OemComma => ",",
            Key.OemPeriod => ".",
            Key.OemQuestion => "/",
            _ => key.ToString()
        };
        parts.Add(keyText);

        return string.Join(" + ", parts);
    }
}
