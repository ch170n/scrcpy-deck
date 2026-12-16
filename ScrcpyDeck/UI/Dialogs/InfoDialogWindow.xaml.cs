using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using ScrcpyDeck.Interop;
using ScrcpyDeck.Models;

namespace ScrcpyDeck.UI.Dialogs;

public partial class InfoDialogWindow : Window
{
    private readonly Action? _secondaryAction;

    public InfoDialogWindow(
        string title,
        string heading,
        string body,
        AppThemeMode theme,
        string? secondaryActionText = null,
        Action? secondaryAction = null,
        bool useMonospaceDocumentLayout = false,
        FlowDocument? richDocument = null)
    {
        InitializeComponent();
        Title = title;
        HeadingText.Text = heading;
        _secondaryAction = secondaryAction;

        if (!string.IsNullOrWhiteSpace(secondaryActionText) && secondaryAction is not null)
        {
            SecondaryActionButton.Content = secondaryActionText;
            SecondaryActionButton.Visibility = Visibility.Visible;
        }

        if (richDocument is not null)
        {
            SizeToContent = SizeToContent.Manual;
            Width = 740;
            Height = 580;
            MinWidth = 540;
            MinHeight = 380;
            MaxHeight = double.PositiveInfinity;
            BodyText.Visibility = Visibility.Collapsed;
            RichDocumentViewer.Visibility = Visibility.Visible;
            RichDocumentViewer.Document = richDocument;
        }
        else
        {
            BodyText.Text = body;
            if (useMonospaceDocumentLayout)
            {
                SizeToContent = SizeToContent.Manual;
                Width = 680;
                Height = 560;
                MinWidth = 500;
                MinHeight = 360;
                MaxHeight = double.PositiveInfinity;
                BodyText.MaxHeight = double.PositiveInfinity;
                BodyText.FontFamily = new FontFamily("Cascadia Mono, Consolas, Courier New");
                BodyText.FontSize = 11.5;
                BodyText.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto;
            }
        }

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            Win32WindowHelper.ApplyImmersiveDarkTitleBar(hwnd, theme == AppThemeMode.Dark);
        };
    }

    public static void ShowInfo(
        Window? owner,
        string title,
        string heading,
        string body,
        AppThemeMode theme,
        string? secondaryActionText = null,
        Action? secondaryAction = null,
        bool useMonospaceDocumentLayout = false)
    {
        var dlg = new InfoDialogWindow(
            title,
            heading,
            body,
            theme,
            secondaryActionText,
            secondaryAction,
            useMonospaceDocumentLayout);
        WindowPlacementHelper.PositionCenteredOnReferenceOrScreen(dlg, owner);
        dlg.Show();
    }

    public static void ShowRichDocument(
        Window? owner,
        string title,
        string heading,
        FlowDocument document,
        AppThemeMode theme,
        string? secondaryActionText = null,
        Action? secondaryAction = null)
    {
        var dlg = new InfoDialogWindow(
            title,
            heading,
            string.Empty,
            theme,
            secondaryActionText,
            secondaryAction,
            useMonospaceDocumentLayout: false,
            richDocument: document);
        WindowPlacementHelper.PositionCenteredOnReferenceOrScreen(dlg, owner);
        dlg.Show();
    }

    private void OnSecondaryActionClicked(object sender, RoutedEventArgs e)
    {
        _secondaryAction?.Invoke();
    }

    private void OnOkClicked(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
