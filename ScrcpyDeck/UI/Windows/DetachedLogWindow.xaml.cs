using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;

namespace ScrcpyDeck.UI.Windows;

public partial class DetachedLogWindow : Window
{
    private IntPtr _hwnd;
    private AppThemeMode _theme;
    private IReadOnlyList<string> _latestLines = [];
    private bool _allowCloseWithoutDock;

    public event Action? ClearLogsRequested;
    public event Action<bool>? DockRequested;

    public DetachedLogWindow(AppThemeMode theme)
    {
        InitializeComponent();
        _theme = theme;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(_hwnd, _theme == AppThemeMode.Dark);
        };
    }

    public void ApplyTheme(AppThemeMode theme)
    {
        _theme = theme;
        if (_hwnd != IntPtr.Zero)
        {
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(_hwnd, _theme == AppThemeMode.Dark);
        }
    }

    public void UpdateLogs(IReadOnlyList<string> allLines)
    {
        _latestLines = allLines;
        RenderFiltered();
    }

    public void CloseWithoutDocking()
    {
        _allowCloseWithoutDock = true;
        Close();
    }

    private void RenderFiltered()
    {
        var filter = DetachedLogSearchBox.Visibility == Visibility.Visible
            ? DetachedLogSearchBox.Text.Trim()
            : string.Empty;

        var lines = string.IsNullOrEmpty(filter)
            ? _latestLines
            : _latestLines.Where(l => l.Contains(filter, StringComparison.OrdinalIgnoreCase));

        DetachedConsoleOutputBox.Text = string.Join(Environment.NewLine, lines);
        DetachedConsoleOutputBox.ScrollToEnd();
    }

    private void OnToggleSearchClicked(object sender, RoutedEventArgs e)
    {
        if (DetachedLogSearchBox.Visibility == Visibility.Visible)
        {
            DetachedLogSearchBox.Clear();
            DetachedLogSearchBox.Visibility = Visibility.Collapsed;
            RenderFiltered();
        }
        else
        {
            DetachedLogSearchBox.Visibility = Visibility.Visible;
            DetachedLogSearchBox.Focus();
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        RenderFiltered();
    }

    private void OnCopyClicked(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(DetachedConsoleOutputBox.Text))
            {
                Clipboard.SetText(DetachedConsoleOutputBox.Text);
            }
        }
        catch
        {
            // Ignored
        }
    }

    private void OnClearClicked(object sender, RoutedEventArgs e)
    {
        ClearLogsRequested?.Invoke();
    }

    private void OnDockClicked(object sender, RoutedEventArgs e)
    {
        DockRequested?.Invoke(false);
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_allowCloseWithoutDock)
        {
            DockRequested?.Invoke(true);
        }
    }
}
