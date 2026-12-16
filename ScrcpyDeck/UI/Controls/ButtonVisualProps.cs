using System.Windows;
using System.Windows.Media;

namespace ScrcpyDeck.UI.Controls;

/// <summary>
/// Attached visual-state properties shared across unified WPF button ControlTemplates
/// so button style variants extend a base style instead of duplicating XAML templates.
/// </summary>
public static class ButtonVisualProps
{
    public static readonly DependencyProperty HoverBackgroundProperty =
        DependencyProperty.RegisterAttached(
            "HoverBackground",
            typeof(Brush),
            typeof(ButtonVisualProps),
            new PropertyMetadata(null));

    public static readonly DependencyProperty PressedBackgroundProperty =
        DependencyProperty.RegisterAttached(
            "PressedBackground",
            typeof(Brush),
            typeof(ButtonVisualProps),
            new PropertyMetadata(null));

    public static readonly DependencyProperty HoverBorderBrushProperty =
        DependencyProperty.RegisterAttached(
            "HoverBorderBrush",
            typeof(Brush),
            typeof(ButtonVisualProps),
            new PropertyMetadata(null));

    public static readonly DependencyProperty HoverForegroundProperty =
        DependencyProperty.RegisterAttached(
            "HoverForeground",
            typeof(Brush),
            typeof(ButtonVisualProps),
            new PropertyMetadata(null));

    public static readonly DependencyProperty PressedOpacityProperty =
        DependencyProperty.RegisterAttached(
            "PressedOpacity",
            typeof(double),
            typeof(ButtonVisualProps),
            new PropertyMetadata(0.78));

    public static Brush? GetHoverBackground(DependencyObject obj) => (Brush?)obj.GetValue(HoverBackgroundProperty);
    public static void SetHoverBackground(DependencyObject obj, Brush? value) => obj.SetValue(HoverBackgroundProperty, value);

    public static Brush? GetPressedBackground(DependencyObject obj) => (Brush?)obj.GetValue(PressedBackgroundProperty);
    public static void SetPressedBackground(DependencyObject obj, Brush? value) => obj.SetValue(PressedBackgroundProperty, value);

    public static Brush? GetHoverBorderBrush(DependencyObject obj) => (Brush?)obj.GetValue(HoverBorderBrushProperty);
    public static void SetHoverBorderBrush(DependencyObject obj, Brush? value) => obj.SetValue(HoverBorderBrushProperty, value);

    public static Brush? GetHoverForeground(DependencyObject obj) => (Brush?)obj.GetValue(HoverForegroundProperty);
    public static void SetHoverForeground(DependencyObject obj, Brush? value) => obj.SetValue(HoverForegroundProperty, value);

    public static double GetPressedOpacity(DependencyObject obj) => (double)obj.GetValue(PressedOpacityProperty);
    public static void SetPressedOpacity(DependencyObject obj, double value) => obj.SetValue(PressedOpacityProperty, value);
}
