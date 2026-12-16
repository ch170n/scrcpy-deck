using System.Windows;
using System.Windows.Input;

namespace ScrcpyDeck.UI.Windows;

public partial class FullscreenHudWindow : Window
{
    public event Action? BackRequested;
    public event Action? HomeRequested;
    public event Action? AppSwitchRequested;
    public event Action? DockRequested;
    public event Action? ExitFullscreenRequested;

    public FullscreenHudWindow()
    {
        InitializeComponent();
    }

    public void UpdateHeader(string label, bool showSeparateDockButton)
    {
        HudDeviceLabel.Text = string.IsNullOrWhiteSpace(label) ? LocalizationManager.Get("Str_Hud_DefaultLabel") : label;
        DockFromFullscreenButton.Visibility = showSeparateDockButton ? Visibility.Visible : Visibility.Collapsed;
    }

    public void PositionAtMonitorTopCenter(Rect monitorBoundsDip)
    {
        UpdateLayout();
        var width = ActualWidth > 0 ? ActualWidth : DesiredSize.Width;
        if (width <= 0)
        {
            width = 520;
        }

        Left = monitorBoundsDip.Left + Math.Max(0, (monitorBoundsDip.Width - width) / 2.0);
        Top = monitorBoundsDip.Top;
    }

    private void OnBackClicked(object sender, RoutedEventArgs e) => BackRequested?.Invoke();
    private void OnHomeClicked(object sender, RoutedEventArgs e) => HomeRequested?.Invoke();
    private void OnAppsClicked(object sender, RoutedEventArgs e) => AppSwitchRequested?.Invoke();
    private void OnDockClicked(object sender, RoutedEventArgs e) => DockRequested?.Invoke();
    private void OnExitFullscreenClicked(object sender, RoutedEventArgs e) => ExitFullscreenRequested?.Invoke();

    private void OnHudPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.F11 or Key.Escape)
        {
            e.Handled = true;
            ExitFullscreenRequested?.Invoke();
        }
    }
}
