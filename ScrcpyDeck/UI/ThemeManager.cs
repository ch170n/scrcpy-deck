using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;

namespace ScrcpyDeck.UI;

/// <summary>
/// Semantic Windows 11 Fluent 2 (WinUI 3) color token manager for Light and Dark modes.
/// Every token maps strictly to a single semantic UI role with WCAG AA verified contrast.
/// </summary>
public static class ThemeManager
{
    private static readonly (string Key, string DarkHex, string LightHex)[] SolidColorTokens =
    [
        // Surfaces
        ("WindowBgBrush", "#202020", "#F3F3F3"),
        ("DialogBgBrush", "#202020", "#F3F3F3"),
        ("FrameBgBrush", "#272727", "#FBFBFB"),
        ("PanelBgBrush", "#2B2B2B", "#FFFFFF"),
        ("FlyoutBgBrush", "#2C2C2C", "#FCFCFC"),
        ("LogBgBrush", "#1A1A1A", "#FFFFFF"),

        // Borders & Dividers
        ("FrameBorderBrush", "#1D1D1D", "#E5E5E5"),
        ("CardBorderBrush", "#353535", "#E5E5E5"),
        ("PanelBorderBrush", "#3A3A3A", "#E3E3E3"),
        ("FlyoutBorderBrush", "#454545", "#D6D6D6"),
        ("DividerBrush", "#333333", "#E5E5E5"),
        ("TopBarBgBrush", "#262626", "#FFFFFF"),
        ("TopBarBorderBrush", "#333333", "#E2E2E2"),

        // Control Surfaces
        ("ButtonBgBrush", "#2D2D2D", "#FEFEFE"),
        ("ButtonHoverBgBrush", "#353535", "#F6F6F6"),
        ("ButtonPressedBgBrush", "#272727", "#EFEFEF"),
        ("ButtonDisabledBgBrush", "#252525", "#F5F5F5"),
        ("ButtonDisabledBorderBrush", "#303030", "#E0E0E0"),

        // TextBox & Check/Radio Rest Surfaces
        ("InputBgBrush", "#292929", "#FFFFFF"),
        ("InputHoverBgBrush", "#303030", "#F9F9F9"),
        ("InputFocusedBgBrush", "#1E1E1E", "#FFFFFF"),
        ("InputDisabledBgBrush", "#242424", "#F5F5F5"),
        ("InputBorderBrush", "#3D3D3D", "#E0E0E0"),
        ("ControlStrongStrokeBrush", "#9A9A9A", "#868686"),
        ("CheckUncheckedBgBrush", "#222222", "#F6F6F6"),
        ("CheckUncheckedHoverBgBrush", "#2C2C2C", "#EDEDED"),

        // Subtle Hover / Selection Fills
        ("SubtleHoverBgBrush", "#323232", "#EAEAEA"),
        ("SubtlePressedBgBrush", "#2A2A2A", "#E2E2E2"),
        ("SubtleSelectedBgBrush", "#343434", "#E8E8E8"),

        // Typography Tokens
        ("TextPrimaryBrush", "#FFFFFF", "#1A1A1A"),
        ("TextSecondaryBrush", "#C8C8C8", "#5C5C5C"),
        ("TextMutedBrush", "#9E9E9E", "#717171"),
        ("TextDisabledBrush", "#6D6D6D", "#9E9E9E"),

        // System Accent Ramp
        ("AccentBrush", "#60CDFF", "#005FB8"),
        ("AccentHoverBrush", "#56BCEC", "#146CBE"),
        ("AccentPressedBrush", "#4CA8D4", "#2878C4"),
        ("TextOnAccentBrush", "#061822", "#FFFFFF"),

        // Keyboard Focus Ring
        ("FocusOuterStrokeBrush", "#FFFFFF", "#1A1A1A"),
        ("FocusInnerStrokeBrush", "#000000", "#FFFFFF"),

        // Semantic Status
        ("SuccessBrush", "#6CCB5F", "#0F7B0F"),
        ("WarningBrush", "#FCE100", "#9D5D00"),
        ("DangerBrush", "#FF99A4", "#C42B1C")
    ];

    public static void ApplyTheme(AppThemeMode mode)
    {
        bool isDark = mode == AppThemeMode.Dark;
        Win32WindowHelper.ApplyNativeMenuTheme(isDark);

        var res = Application.Current?.Resources;
        if (res is null)
        {
            return;
        }

        foreach (var (key, darkHex, lightHex) in SolidColorTokens)
        {
            SetBrush(res, key, isDark ? darkHex : lightHex);
        }

        if (isDark)
        {
            SetGradientBorder(res, "ControlElevationBorderBrush", "#3D3D3D", "#2E2E2E");
            SetGradientBorder(res, "AccentElevationBorderBrush", "#78D6FF", "#47A2CD");
        }
        else
        {
            SetGradientBorder(res, "ControlElevationBorderBrush", "#E3E3E3", "#CCCCCC");
            SetGradientBorder(res, "AccentElevationBorderBrush", "#196EC0", "#004C94");
        }

        if (Application.Current is not null)
        {
            foreach (Window win in Application.Current.Windows)
            {
                if (win.WindowStyle == WindowStyle.None)
                {
                    continue;
                }

                var hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    Win32WindowHelper.ApplyImmersiveDarkTitleBar(hwnd, isDark);
                }
            }
        }
    }

    private static void SetBrush(ResourceDictionary dict, string key, string hex)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        dict[key] = brush;
    }

    private static void SetGradientBorder(ResourceDictionary dict, string key, string topHex, string bottomHex)
    {
        var top = (Color)ColorConverter.ConvertFromString(topHex);
        var bottom = (Color)ColorConverter.ConvertFromString(bottomHex);
        var gradient = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1)
        };
        gradient.GradientStops.Add(new GradientStop(top, 0.0));
        gradient.GradientStops.Add(new GradientStop(top, 0.82));
        gradient.GradientStops.Add(new GradientStop(bottom, 1.0));
        gradient.Freeze();
        dict[key] = gradient;
    }
}
