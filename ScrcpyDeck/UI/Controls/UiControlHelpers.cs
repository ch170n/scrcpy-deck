using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows.Controls;
using System.Windows.Input;
using ScrcpyDeck.Interop;

namespace ScrcpyDeck.UI.Controls;

/// <summary>
/// Shared UI selection, hotkey capture, integer parsing, and network identity helpers
/// used across MainWindow and modal/modeless settings dialogs.
/// </summary>
internal static class UiControlHelpers
{
    public static void SelectComboByTag(ComboBox combo, string? tagValue, int fallbackIndex = 0)
    {
        string target = (tagValue ?? string.Empty).Trim();
        for (int i = 0; i < combo.Items.Count; i++)
        {
            if (combo.Items[i] is ComboBoxItem item &&
                string.Equals(item.Tag as string ?? string.Empty, target, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedIndex = i;
                return;
            }
        }

        if (combo.Items.Count > 0)
        {
            combo.SelectedIndex = Math.Clamp(fallbackIndex, 0, combo.Items.Count - 1);
        }
    }

    public static string GetSelectedTag(ComboBox combo, string fallback = "") =>
        combo.SelectedItem is ComboBoxItem item
            ? (item.Tag as string ?? fallback)
            : fallback;

    public static int ParseNonNegativeInt(string? text) =>
        int.TryParse(text?.Trim(), out int value) && value > 0 ? value : 0;

    public static bool TryCaptureHotkey(
        KeyEventArgs e,
        out bool canceled,
        out bool missingModifier,
        out uint modifiers,
        out uint virtualKey)
    {
        canceled = false;
        missingModifier = false;
        modifiers = 0;
        virtualKey = 0;

        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            canceled = true;
            return false;
        }

        if (key is Key.LeftCtrl or Key.RightCtrl or
            Key.LeftAlt or Key.RightAlt or
            Key.LeftShift or Key.RightShift or
            Key.LWin or Key.RWin)
        {
            return false;
        }

        modifiers = Win32WindowHelper.ToWin32Modifiers(Keyboard.Modifiers);
        bool isFunctionKey = key >= Key.F1 && key <= Key.F24;
        if (modifiers == 0 && !isFunctionKey)
        {
            missingModifier = true;
            return false;
        }

        virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        return virtualKey != 0;
    }

    public static string? DetectPrimaryLocalIpv4()
    {
        try
        {
            foreach (NetworkInterface nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up ||
                    nic.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                IPInterfaceProperties props = nic.GetIPProperties();
                if (!props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
                {
                    continue;
                }

                UnicastIPAddressInformation? ipv4 = props.UnicastAddresses
                    .FirstOrDefault(u => u.Address.AddressFamily == AddressFamily.InterNetwork);
                if (ipv4 is not null)
                {
                    return ipv4.Address.ToString();
                }
            }
        }
        catch
        {
            // Ignored when network interface enumeration is restricted
        }

        return null;
    }
}
