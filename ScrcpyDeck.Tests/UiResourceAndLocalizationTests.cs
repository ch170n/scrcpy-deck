using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using ScrcpyDeck.Models;
using ScrcpyDeck.Services;
using ScrcpyDeck.UI;
using ScrcpyDeck.UI.Controls;
using ScrcpyDeck.UI.Dialogs;
using ScrcpyDeck.UI.Localization;
using ScrcpyDeck.UI.Windows;

namespace ScrcpyDeck.Tests;

internal static class UiResourceAndLocalizationTests
{
    public static void Register(TestRunner runner)
    {
        runner.Run("LocalizationCatalog_NoParenthesesInShortcutCustomizerKeys", () =>
        {
            foreach (LocalizationCatalog.Entry entry in LocalizationCatalog.Entries)
            {
                if (entry.Key.StartsWith("Str_Sc_", StringComparison.Ordinal))
                {
                    TestRunner.AssertFalse(
                        entry.English.Contains('(') || entry.English.Contains(')'),
                        $"English key {entry.Key} must not contain parentheses");
                    TestRunner.AssertFalse(
                        entry.Indonesian.Contains('(') || entry.Indonesian.Contains(')'),
                        $"Indonesian key {entry.Key} must not contain parentheses");
                }
            }
        });

        runner.Run("WpfResources_ThemeAndFluentStylesLoadAndApplyTemplates", () =>
        {
            Application app = Application.Current ?? new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            var stylesUri = new Uri("pack://application:,,,/ScrcpyDeck;component/UI/Themes/FluentStyles.xaml", UriKind.Absolute);
            var stylesDict = new ResourceDictionary { Source = stylesUri };
            app.Resources.MergedDictionaries.Add(stylesDict);

            ThemeManager.ApplyTheme(AppThemeMode.Dark);
            TestRunner.AssertTrue(app.Resources["AccentBrush"] is not null, "Dark theme must populate AccentBrush");

            ThemeManager.ApplyTheme(AppThemeMode.Light);
            TestRunner.AssertTrue(app.Resources["WindowBgBrush"] is not null, "Light theme must populate WindowBgBrush");

            LocalizationManager.ApplyLanguage(AppLanguage.English);
            TestRunner.AssertEqual("Save", LocalizationManager.Get("Str_Common_Save"), "English localization loaded");

            LocalizationManager.ApplyLanguage(AppLanguage.Indonesian);
            TestRunner.AssertEqual("Simpan", LocalizationManager.Get("Str_Common_Save"), "Indonesian localization loaded");

            foreach (LocalizationCatalog.Entry entry in LocalizationCatalog.Entries)
            {
                TestRunner.AssertTrue(app.Resources[entry.Key] is string, $"Resource '{entry.Key}' missing in App resources");
            }

            string[] buttonStyleKeys =
            [
                "DeskButtonStyle",
                "AccentButtonStyle",
                "FlatIconButtonStyle",
                "DarkStageIconButtonStyle",
                "DarkStageCompactButtonStyle"
            ];

            foreach (string styleKey in buttonStyleKeys)
            {
                var style = app.Resources[styleKey] as Style;
                TestRunner.AssertTrue(style is not null, $"Missing button style '{styleKey}'");
                var btn = new Button { Style = style, Content = "Test" };
                btn.ApplyTemplate();
            }

            // Verify rich license FlowDocument renders structured blocks with zero raw Markdown syntax
            FlowDocument licenseDoc = LicenseDocumentBuilder.BuildLicensesDocument();
            TestRunner.AssertTrue(licenseDoc.Blocks.OfType<Table>().Any(), "Licenses FlowDocument should render component table as WPF Table");
            TestRunner.AssertTrue(licenseDoc.Blocks.OfType<List>().Any(), "Licenses FlowDocument should render bullet/numbered items as WPF List");

            string renderedText = new TextRange(licenseDoc.ContentStart, licenseDoc.ContentEnd).Text;
            int apacheStart = renderedText.IndexOf("Apache License 2.0 (ScrcpyDeck", StringComparison.Ordinal);
            TestRunner.AssertTrue(apacheStart > 0, "Apache section banner must appear after notices");
            string renderedNoticesOnly = renderedText[..apacheStart];

            TestRunner.AssertContains(renderedNoticesOnly, "Bundled Runtime Components", "Section heading rendered cleanly");
            TestRunner.AssertContains(renderedText, "Apache License", "Full Apache-2.0 text present");
            TestRunner.AssertContains(renderedText, "GNU LESSER GENERAL PUBLIC LICENSE", "Full LGPL-2.1 text present");
            TestRunner.AssertFalse(renderedNoticesOnly.Contains("**", StringComparison.Ordinal), "No raw Markdown bold markers");
            TestRunner.AssertFalse(renderedNoticesOnly.Contains('`'), "No raw Markdown backticks in notices");
            TestRunner.AssertFalse(renderedNoticesOnly.Contains("## ", StringComparison.Ordinal), "No raw Markdown heading hashes");
            TestRunner.AssertFalse(renderedNoticesOnly.Contains("| --- |", StringComparison.Ordinal), "No raw Markdown table separators");
            TestRunner.AssertFalse(renderedText.Contains("========", StringComparison.Ordinal), "No raw ASCII divider bars");
            TestRunner.AssertFalse(renderedNoticesOnly.Contains("](", StringComparison.Ordinal), "No raw Markdown link brackets");

            string plainNoticesOnly = LicenseDocumentBuilder.ConvertMarkdownToPlainText(
                BundledEngineService.GetLicenseDocumentSections()[0].Content);
            TestRunner.AssertFalse(plainNoticesOnly.Contains("**", StringComparison.Ordinal), "Plain text fallback strips Markdown bold");
            TestRunner.AssertFalse(plainNoticesOnly.Contains('`'), "Plain text fallback strips backticks");
            TestRunner.AssertFalse(plainNoticesOnly.Contains("| --- |", StringComparison.Ordinal), "Plain text fallback strips table separator");

            // Verify blocking popup detection tracks open InfoDialogWindow (including rich FlowDocument mode) and ignores non-popup windows
            var infoPopup = new InfoDialogWindow("Test Popup", "Heading", string.Empty, AppThemeMode.Light, richDocument: licenseDoc)
            {
                ShowInTaskbar = false,
                Left = -32000,
                Top = -32000
            };
            var nonPopupWindow = new Window
            {
                ShowInTaskbar = false,
                Left = -32000,
                Top = -32000
            };
            try
            {
                TestRunner.AssertTrue(WindowPlacementHelper.IsBlockingPopupWindow(infoPopup), "InfoDialogWindow must block main close");
                TestRunner.AssertFalse(WindowPlacementHelper.IsBlockingPopupWindow(nonPopupWindow), "Plain Window is not a blocking popup");

                infoPopup.Show();
                List<Window> openPopups = WindowPlacementHelper.GetOpenBlockingPopups([infoPopup, nonPopupWindow]);
                TestRunner.AssertEqual(1, openPopups.Count, "Exactly 1 open blocking popup detected");
                TestRunner.AssertTrue(ReferenceEquals(infoPopup, openPopups[0]), "Detected popup matches InfoDialogWindow");

                infoPopup.WindowState = WindowState.Minimized;
                List<Window> minimizedPopups = WindowPlacementHelper.GetOpenBlockingPopups([infoPopup, nonPopupWindow]);
                TestRunner.AssertEqual(1, minimizedPopups.Count, "Minimized popup still blocks main close");

                infoPopup.Close();
                List<Window> afterClose = WindowPlacementHelper.GetOpenBlockingPopups([infoPopup, nonPopupWindow]);
                TestRunner.AssertEqual(0, afterClose.Count, "Closed popup no longer blocks main close");
            }
            finally
            {
                if (infoPopup.IsLoaded) infoPopup.Close();
                if (nonPopupWindow.IsLoaded) nonPopupWindow.Close();
            }
        });
    }
}
