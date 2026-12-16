using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ScrcpyDeck.Validation;

namespace ScrcpyDeck.UI.Controls;

/// <summary>
/// Enforces strict live character filtering (typing, Spacebar, IME, and paste)
/// on numeric and IPv4:Port WPF text fields, and provides ComboBox localization refresh.
/// </summary>
public static class InputFilterHelper
{
    public static void AttachDigitsOnlyFilter(TextBox textBox, int? maxLength = null)
    {
        ArgumentNullException.ThrowIfNull(textBox);

        InputMethod.SetIsInputMethodEnabled(textBox, false);
        if (maxLength is int limit && limit > 0)
        {
            textBox.MaxLength = limit;
        }

        textBox.PreviewKeyDown += OnBlockSpaceKeyDown;
        textBox.PreviewTextInput += (_, e) =>
        {
            if (!EndpointValidator.IsAsciiDigitsOnly(e.Text))
            {
                e.Handled = true;
            }
        };

        DataObject.AddPastingHandler(textBox, (_, e) =>
        {
            if (e.DataObject.GetDataPresent(DataFormats.UnicodeText))
            {
                string? pasted = e.DataObject.GetData(DataFormats.UnicodeText) as string;
                if (!string.IsNullOrEmpty(pasted) && EndpointValidator.IsAsciiDigitsOnly(pasted))
                {
                    return;
                }
            }

            e.CancelCommand();
        });
    }

    public static void AttachIpPortFilter(TextBox textBox, int maxLength = 21)
    {
        ArgumentNullException.ThrowIfNull(textBox);

        InputMethod.SetIsInputMethodEnabled(textBox, false);
        if (maxLength > 0)
        {
            textBox.MaxLength = maxLength;
        }

        textBox.PreviewKeyDown += OnBlockSpaceKeyDown;
        textBox.PreviewTextInput += (_, e) =>
        {
            string candidate = GetSimulatedResultText(textBox, e.Text);
            if (!EndpointValidator.IsValidPartialIpPort(candidate))
            {
                e.Handled = true;
            }
        };

        DataObject.AddPastingHandler(textBox, (_, e) =>
        {
            if (e.DataObject.GetDataPresent(DataFormats.UnicodeText))
            {
                string? pasted = e.DataObject.GetData(DataFormats.UnicodeText) as string;
                if (!string.IsNullOrEmpty(pasted))
                {
                    string candidate = GetSimulatedResultText(textBox, pasted);
                    if (EndpointValidator.IsValidPartialIpPort(candidate))
                    {
                        return;
                    }
                }
            }

            e.CancelCommand();
        });
    }

    public static void RefreshComboSelectionDisplay(ComboBox comboBox)
    {
        if (comboBox.IsEditable)
        {
            return;
        }

        int selectedIndex = comboBox.SelectedIndex;
        if (selectedIndex < 0)
        {
            return;
        }

        comboBox.SelectedIndex = -1;
        comboBox.SelectedIndex = selectedIndex;
    }

    private static void OnBlockSpaceKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Space)
        {
            e.Handled = true;
        }
    }

    private static string GetSimulatedResultText(TextBox textBox, string insertedText)
    {
        string current = textBox.Text ?? string.Empty;
        int start = Math.Clamp(textBox.SelectionStart, 0, current.Length);
        int length = Math.Clamp(textBox.SelectionLength, 0, current.Length - start);

        return string.Concat(
            current.AsSpan(0, start),
            insertedText,
            current.AsSpan(start + length));
    }
}
