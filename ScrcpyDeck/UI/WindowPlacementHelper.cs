using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using ScrcpyDeck.Interop;
using ScrcpyDeck.UI.Dialogs;

namespace ScrcpyDeck.UI;

/// <summary>
/// Helpers for positioning, focusing, and tracking independent popup windows without attaching Window.Owner,
/// allowing each popup to own a separate Windows taskbar button and minimize independently.
/// </summary>
public static class WindowPlacementHelper
{
    public static bool IsBlockingPopupWindow(Window window) =>
        window is PreferencesWindow or WirelessSetupWindow or ShortcutCustomizerWindow or InfoDialogWindow;

    public static List<Window> GetOpenBlockingPopups(IEnumerable<Window>? windows = null)
    {
        IEnumerable<Window>? source = windows ?? Application.Current?.Windows.OfType<Window>();
        if (source is null)
        {
            return [];
        }

        var result = new List<Window>();
        foreach (Window win in source)
        {
            if (IsBlockingPopupWindow(win) && win.IsVisible)
            {
                result.Add(win);
            }
        }

        return result;
    }

    public static void FocusAndFlashPopup(Window popup)
    {
        FocusExistingWindow(popup);
        var hwnd = new WindowInteropHelper(popup).Handle;
        Win32WindowHelper.FlashWindowForAttention(hwnd);
    }

    public static void PositionCenteredOnReferenceOrScreen(Window popup, Window? reference)
    {
        ArgumentNullException.ThrowIfNull(popup);

        if (reference is not { IsVisible: true } || reference.WindowState == WindowState.Minimized)
        {
            popup.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            return;
        }

        double refWidth = reference.ActualWidth > 0 ? reference.ActualWidth : reference.Width;
        double refHeight = reference.ActualHeight > 0 ? reference.ActualHeight : reference.Height;

        double popupWidth = !double.IsNaN(popup.Width) && popup.Width > 0 ? popup.Width : 520;
        double popupHeight = !double.IsNaN(popup.Height) && popup.Height > 0
            ? popup.Height
            : (!double.IsPositiveInfinity(popup.MaxHeight) && popup.MaxHeight > 0 ? Math.Min(360, popup.MaxHeight) : 340);

        double workLeft = SystemParameters.WorkArea.Left;
        double workTop = SystemParameters.WorkArea.Top;
        double workRight = SystemParameters.WorkArea.Right;
        double workBottom = SystemParameters.WorkArea.Bottom;

        double left = reference.Left + (refWidth - popupWidth) / 2.0;
        double top = reference.Top + (refHeight - popupHeight) / 2.0;

        left = Math.Clamp(left, workLeft, Math.Max(workLeft, workRight - popupWidth));
        top = Math.Clamp(top, workTop, Math.Max(workTop, workBottom - popupHeight));

        popup.WindowStartupLocation = WindowStartupLocation.Manual;
        popup.Left = left;
        popup.Top = top;
    }

    public static void FocusExistingWindow(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        if (!window.IsVisible)
        {
            window.Show();
        }

        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        var hwnd = new WindowInteropHelper(window).Handle;
        Win32WindowHelper.ForceForegroundWindow(hwnd);
        window.Activate();
        window.Focus();
    }
}
