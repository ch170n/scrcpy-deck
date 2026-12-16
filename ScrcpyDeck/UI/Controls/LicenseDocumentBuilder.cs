using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using ScrcpyDeck.Services;

namespace ScrcpyDeck.UI.Controls;

/// <summary>
/// Renders bundled open-source notices (Markdown) and verbatim license texts into a native
/// Windows 11 Fluent WPF FlowDocument — with real headings, bold labels, structured tables,
/// bulleted/numbered lists, and subtle dividers instead of raw Markdown syntax or monospace code.
/// </summary>
public static partial class LicenseDocumentBuilder
{
    private static readonly double[] FourColumnWeights = [1.35, 0.60, 2.20, 1.30];

    public static FlowDocument BuildLicensesDocument()
    {
        var doc = new FlowDocument
        {
            PagePadding = new Thickness(0, 2, 14, 14),
            TextAlignment = TextAlignment.Left,
            FontSize = 12.5,
            LineHeight = 19.5,
            IsOptimalParagraphEnabled = false,
            IsHyphenationEnabled = false
        };

        if (Application.Current?.TryFindResource("Win11SansFont") is FontFamily sansFont)
        {
            doc.FontFamily = sansFont;
        }
        doc.SetResourceReference(TextElement.ForegroundProperty, "TextSecondaryBrush");

        IReadOnlyList<LicenseDocumentSection> sections = BundledEngineService.GetLicenseDocumentSections();
        for (int i = 0; i < sections.Count; i++)
        {
            LicenseDocumentSection section = sections[i];
            if (i > 0)
            {
                doc.Blocks.Add(CreateHorizontalDivider(topMargin: 16, bottomMargin: 14));
                doc.Blocks.Add(CreateSectionBanner(section.Heading));
            }

            if (section.IsMarkdown)
            {
                AppendMarkdownBlocks(doc, section.Content, skipFirstTopLevelHeading: i == 0);
            }
            else
            {
                AppendPlainLicenseBlocks(doc, section.Content);
            }
        }

        return doc;
    }

    /// <summary>
    /// Converts Markdown notice content into clean human-readable plain text with no raw
    /// Markdown tokens (headings, bold markers, backticks, link brackets, or pipe tables).
    /// </summary>
    public static string ConvertMarkdownToPlainText(string markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        string[] lines = NormalizeNewlines(markdown).Split('\n');
        var sb = new StringBuilder(markdown.Length);

        for (int i = 0; i < lines.Length; i++)
        {
            string trimmed = lines[i].Trim();

            if (trimmed.Length == 0)
            {
                sb.AppendLine();
                continue;
            }

            if (IsHorizontalRule(trimmed))
            {
                continue;
            }

            if (IsTableRow(trimmed))
            {
                if (IsTableSeparatorRow(trimmed))
                {
                    continue;
                }

                string[] cells = SplitTableRow(trimmed);
                for (int c = 0; c < cells.Length; c++)
                {
                    cells[c] = StripInlineMarkdown(cells[c]);
                }
                sb.AppendLine(string.Join("  •  ", cells));
                continue;
            }

            if (TryParseHeading(trimmed, out _, out string headingText))
            {
                sb.AppendLine(StripInlineMarkdown(headingText));
                continue;
            }

            if (trimmed.StartsWith("- ", StringComparison.Ordinal))
            {
                string indent = lines[i].StartsWith("   ", StringComparison.Ordinal) ? "    " : "  ";
                sb.AppendLine($"{indent}• {StripInlineMarkdown(trimmed[2..])}");
                continue;
            }

            sb.AppendLine(StripInlineMarkdown(trimmed));
        }

        return sb.ToString().Trim();
    }

    private static void AppendMarkdownBlocks(FlowDocument doc, string markdown, bool skipFirstTopLevelHeading)
    {
        string[] lines = NormalizeNewlines(markdown).Split('\n');
        bool skippedTopHeading = false;
        int i = 0;

        while (i < lines.Length)
        {
            string raw = lines[i];
            string trimmed = raw.Trim();

            if (trimmed.Length == 0)
            {
                i++;
                continue;
            }

            if (IsHorizontalRule(trimmed))
            {
                doc.Blocks.Add(CreateHorizontalDivider(topMargin: 10, bottomMargin: 10));
                i++;
                continue;
            }

            if (TryParseHeading(trimmed, out int level, out string headingText))
            {
                i++;
                if (level == 1 && skipFirstTopLevelHeading && !skippedTopHeading)
                {
                    skippedTopHeading = true;
                    continue;
                }

                doc.Blocks.Add(CreateHeadingParagraph(headingText, level));
                continue;
            }

            if (IsTableRow(trimmed) && i + 1 < lines.Length && IsTableSeparatorRow(lines[i + 1].Trim()))
            {
                var tableLines = new List<string> { trimmed };
                i += 2; // skip header and separator
                while (i < lines.Length && IsTableRow(lines[i].Trim()))
                {
                    tableLines.Add(lines[i].Trim());
                    i++;
                }

                doc.Blocks.Add(CreateMarkdownTable(tableLines));
                continue;
            }

            if (IsBulletLine(raw, out _, out _))
            {
                var bulletList = new List
                {
                    MarkerStyle = TextMarkerStyle.Disc,
                    MarkerOffset = 8,
                    Padding = new Thickness(18, 0, 0, 0),
                    Margin = new Thickness(0, 2, 0, 8)
                };

                while (i < lines.Length && IsBulletLine(lines[i], out _, out string itemText))
                {
                    var itemPara = new Paragraph { Margin = new Thickness(0, 0, 0, 3) };
                    AppendFormattedInlines(itemPara.Inlines, itemText);
                    bulletList.ListItems.Add(new ListItem(itemPara));
                    i++;
                }

                doc.Blocks.Add(bulletList);
                continue;
            }

            if (IsNumberedLine(trimmed, out _))
            {
                var numberedList = new List
                {
                    MarkerStyle = TextMarkerStyle.Decimal,
                    MarkerOffset = 8,
                    Padding = new Thickness(20, 0, 0, 0),
                    Margin = new Thickness(0, 2, 0, 8)
                };

                while (i < lines.Length)
                {
                    string curRaw = lines[i];
                    string curTrimmed = curRaw.Trim();

                    if (IsNumberedLine(curTrimmed, out string numText))
                    {
                        var itemPara = new Paragraph { Margin = new Thickness(0, 0, 0, 4) };
                        AppendFormattedInlines(itemPara.Inlines, numText);
                        var listItem = new ListItem(itemPara);
                        i++;

                        // Attach nested sub-bullets directly inside this numbered list item
                        if (i < lines.Length && IsIndentedBulletLine(lines[i]))
                        {
                            var subList = new List
                            {
                                MarkerStyle = TextMarkerStyle.Circle,
                                MarkerOffset = 8,
                                Padding = new Thickness(18, 0, 0, 0),
                                Margin = new Thickness(0, 2, 0, 4)
                            };
                            while (i < lines.Length && IsIndentedBulletLine(lines[i]))
                            {
                                string subText = lines[i].Trim()[2..].Trim();
                                var subPara = new Paragraph { Margin = new Thickness(0, 0, 0, 3) };
                                AppendFormattedInlines(subPara.Inlines, subText);
                                subList.ListItems.Add(new ListItem(subPara));
                                i++;
                            }
                            listItem.Blocks.Add(subList);
                        }

                        numberedList.ListItems.Add(listItem);
                    }
                    else
                    {
                        break;
                    }
                }

                doc.Blocks.Add(numberedList);
                continue;
            }

            // Regular prose paragraph: join consecutive non-special lines
            var paraBuf = new StringBuilder();
            while (i < lines.Length)
            {
                string cur = lines[i];
                string curTrimmed = cur.Trim();
                if (curTrimmed.Length == 0 ||
                    IsHorizontalRule(curTrimmed) ||
                    TryParseHeading(curTrimmed, out _, out _) ||
                    IsTableRow(curTrimmed) ||
                    IsBulletLine(cur, out _, out _) ||
                    IsNumberedLine(curTrimmed, out _))
                {
                    break;
                }

                if (paraBuf.Length > 0)
                {
                    paraBuf.Append(' ');
                }
                paraBuf.Append(curTrimmed);
                i++;
            }

            if (paraBuf.Length > 0)
            {
                var p = new Paragraph { Margin = new Thickness(0, 0, 0, 8) };
                AppendFormattedInlines(p.Inlines, paraBuf.ToString());
                doc.Blocks.Add(p);
            }
        }
    }

    private static void AppendPlainLicenseBlocks(FlowDocument doc, string verbatimText)
    {
        string normalized = NormalizeNewlines(verbatimText).Trim();
        string[] rawParagraphs = normalized.Split(["\n\n"], StringSplitOptions.RemoveEmptyEntries);

        foreach (string rawParagraph in rawParagraphs)
        {
            string[] rawLines = rawParagraph.Split('\n');
            var cleanedLines = new List<string>(rawLines.Length);
            bool preserveLineBreaks = false;

            foreach (string rawLine in rawLines)
            {
                string trimmed = rawLine.Trim();
                if (trimmed.Length == 0)
                {
                    continue;
                }

                // Preserve distinct lines for centered headings, short copyright blocks, or explicit sub-items
                int leadingSpaces = rawLine.Length - rawLine.TrimStart(' ').Length;
                if (leadingSpaces >= 10 && trimmed.Length <= 56)
                {
                    preserveLineBreaks = true;
                }

                cleanedLines.Add(trimmed);
            }

            if (cleanedLines.Count == 0)
            {
                continue;
            }

            bool isShortHeading = cleanedLines.Count <= 3 &&
                                  cleanedLines.All(l => l.Length <= 64) &&
                                  (cleanedLines[0].StartsWith("Apache License", StringComparison.OrdinalIgnoreCase) ||
                                   cleanedLines[0].StartsWith("GNU LESSER", StringComparison.OrdinalIgnoreCase) ||
                                   cleanedLines[0].StartsWith("TERMS AND CONDITIONS", StringComparison.OrdinalIgnoreCase) ||
                                   cleanedLines[0].StartsWith("APPENDIX:", StringComparison.OrdinalIgnoreCase) ||
                                   cleanedLines[0].StartsWith("END OF TERMS", StringComparison.OrdinalIgnoreCase) ||
                                   cleanedLines[0].Equals("Preamble", StringComparison.OrdinalIgnoreCase));

            var p = new Paragraph
            {
                Margin = isShortHeading ? new Thickness(0, 8, 0, 6) : new Thickness(0, 0, 0, 7),
                FontSize = isShortHeading ? 12.5 : 12,
                LineHeight = isShortHeading ? 19 : 18.5
            };

            if (isShortHeading)
            {
                p.FontWeight = FontWeights.SemiBold;
                p.SetResourceReference(TextElement.ForegroundProperty, "TextPrimaryBrush");
            }

            if (preserveLineBreaks || isShortHeading)
            {
                for (int k = 0; k < cleanedLines.Count; k++)
                {
                    if (k > 0)
                    {
                        p.Inlines.Add(new LineBreak());
                    }
                    AppendPlainTextWithUrls(p.Inlines, cleanedLines[k]);
                }
            }
            else
            {
                string joined = JoinWrappedProseLines(cleanedLines);
                AppendPlainTextWithUrls(p.Inlines, joined);
            }

            doc.Blocks.Add(p);
        }
    }

    private static string JoinWrappedProseLines(List<string> lines)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i];
            if (i > 0)
            {
                bool startsNewItem = line.StartsWith("- ", StringComparison.Ordinal) ||
                                     line.StartsWith("* ", StringComparison.Ordinal) ||
                                     NumberedPrefixRegex().IsMatch(line) ||
                                     LetteredPrefixRegex().IsMatch(line);
                sb.Append(startsNewItem ? "\n" : " ");
            }
            sb.Append(line);
        }
        return sb.ToString();
    }

    private static Paragraph CreateSectionBanner(string heading)
    {
        var p = new Paragraph
        {
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 8)
        };
        p.SetResourceReference(TextElement.ForegroundProperty, "TextPrimaryBrush");
        p.Inlines.Add(new Run(heading));
        return p;
    }

    private static Paragraph CreateHeadingParagraph(string text, int level)
    {
        double size = level switch
        {
            1 => 15.5,
            2 => 14,
            _ => 13
        };
        Thickness margin = level switch
        {
            1 => new Thickness(0, 0, 0, 8),
            2 => new Thickness(0, 6, 0, 6),
            _ => new Thickness(0, 10, 0, 4)
        };

        var p = new Paragraph
        {
            FontSize = size,
            FontWeight = FontWeights.SemiBold,
            Margin = margin
        };
        p.SetResourceReference(TextElement.ForegroundProperty, "TextPrimaryBrush");
        AppendFormattedInlines(p.Inlines, text, isHeading: true);
        return p;
    }

    private static BlockUIContainer CreateHorizontalDivider(double topMargin, double bottomMargin)
    {
        var border = new Border
        {
            Height = 1,
            SnapsToDevicePixels = true
        };
        border.SetResourceReference(Border.BackgroundProperty, "DividerBrush");
        return new BlockUIContainer(border)
        {
            Margin = new Thickness(0, topMargin, 0, bottomMargin)
        };
    }

    private static Table CreateMarkdownTable(List<string> rows)
    {
        string[] headerCells = SplitTableRow(rows[0]);
        int colCount = Math.Max(1, headerCells.Length);

        var table = new Table
        {
            CellSpacing = 0,
            Margin = new Thickness(0, 4, 0, 10),
            BorderThickness = new Thickness(1)
        };
        table.SetResourceReference(Table.BorderBrushProperty, "CardBorderBrush");

        for (int c = 0; c < colCount; c++)
        {
            double weight = colCount == FourColumnWeights.Length ? FourColumnWeights[c] : 1.0;
            table.Columns.Add(new TableColumn { Width = new GridLength(weight, GridUnitType.Star) });
        }

        var rowGroup = new TableRowGroup();
        table.RowGroups.Add(rowGroup);

        // Header row
        var headerRow = new TableRow();
        headerRow.SetResourceReference(TableRow.BackgroundProperty, "FrameBgBrush");
        for (int c = 0; c < colCount; c++)
        {
            var para = new Paragraph
            {
                Margin = new Thickness(0),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                LineHeight = 17
            };
            para.SetResourceReference(TextElement.ForegroundProperty, "TextPrimaryBrush");
            AppendFormattedInlines(para.Inlines, headerCells[c], isHeading: true);

            var cell = new TableCell(para)
            {
                Padding = new Thickness(8, 7, 8, 7),
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            cell.SetResourceReference(TableCell.BorderBrushProperty, "CardBorderBrush");
            headerRow.Cells.Add(cell);
        }
        rowGroup.Rows.Add(headerRow);

        // Data rows
        for (int r = 1; r < rows.Count; r++)
        {
            string[] dataCells = SplitTableRow(rows[r]);
            var dataRow = new TableRow();
            bool isLastRow = r == rows.Count - 1;

            for (int c = 0; c < colCount; c++)
            {
                string cellText = c < dataCells.Length ? dataCells[c] : string.Empty;
                var para = new Paragraph
                {
                    Margin = new Thickness(0),
                    FontSize = 12,
                    LineHeight = 17.5
                };
                AppendFormattedInlines(para.Inlines, cellText);

                var cell = new TableCell(para)
                {
                    Padding = new Thickness(8, 6, 8, 6),
                    BorderThickness = isLastRow ? new Thickness(0) : new Thickness(0, 0, 0, 1)
                };
                if (!isLastRow)
                {
                    cell.SetResourceReference(TableCell.BorderBrushProperty, "DividerBrush");
                }
                dataRow.Cells.Add(cell);
            }

            rowGroup.Rows.Add(dataRow);
        }

        return table;
    }

    private static void AppendFormattedInlines(InlineCollection inlines, string text, bool isHeading = false)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        int lastIndex = 0;
        foreach (Match match in InlineTokenRegex().Matches(text))
        {
            if (match.Index > lastIndex)
            {
                inlines.Add(new Run(text[lastIndex..match.Index]));
            }

            if (match.Groups["bold"].Success)
            {
                string inner = StripWrappingBackticks(match.Groups["bold"].Value);
                var bold = new Bold(new Run(inner));
                bold.SetResourceReference(TextElement.ForegroundProperty, "TextPrimaryBrush");
                inlines.Add(bold);
            }
            else if (match.Groups["linkLabel"].Success)
            {
                string label = StripWrappingBackticks(match.Groups["linkLabel"].Value);
                string target = match.Groups["linkTarget"].Value.Trim();
                var run = new Run(label);
                if (target.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                    target.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                {
                    run.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
                }
                else if (!isHeading)
                {
                    run.FontWeight = FontWeights.Medium;
                    run.SetResourceReference(TextElement.ForegroundProperty, "TextPrimaryBrush");
                }
                inlines.Add(run);
            }
            else if (match.Groups["code"].Success)
            {
                string inner = UnwrapAngleBrackets(match.Groups["code"].Value);
                var run = new Run(inner);
                if (!isHeading)
                {
                    run.FontWeight = FontWeights.Medium;
                    run.SetResourceReference(TextElement.ForegroundProperty, "TextPrimaryBrush");
                }
                inlines.Add(run);
            }
            else if (match.Groups["angleUrl"].Success)
            {
                var run = new Run(match.Groups["angleUrl"].Value);
                run.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
                inlines.Add(run);
            }

            lastIndex = match.Index + match.Length;
        }

        if (lastIndex < text.Length)
        {
            inlines.Add(new Run(text[lastIndex..]));
        }
    }

    private static void AppendPlainTextWithUrls(InlineCollection inlines, string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        string[] segments = text.Split('\n');
        for (int s = 0; s < segments.Length; s++)
        {
            if (s > 0)
            {
                inlines.Add(new LineBreak());
            }

            string seg = segments[s];
            int lastIndex = 0;
            foreach (Match match in AngleUrlOrPlainUrlRegex().Matches(seg))
            {
                if (match.Index > lastIndex)
                {
                    inlines.Add(new Run(seg[lastIndex..match.Index]));
                }

                string cleanUrl = match.Groups["url"].Value;
                var run = new Run(cleanUrl);
                run.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
                inlines.Add(run);
                lastIndex = match.Index + match.Length;
            }

            if (lastIndex < seg.Length)
            {
                inlines.Add(new Run(seg[lastIndex..]));
            }
        }
    }

    private static string StripInlineMarkdown(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        return InlineTokenRegex().Replace(text, static match =>
        {
            if (match.Groups["bold"].Success) return StripWrappingBackticks(match.Groups["bold"].Value);
            if (match.Groups["linkLabel"].Success) return StripWrappingBackticks(match.Groups["linkLabel"].Value);
            if (match.Groups["code"].Success) return UnwrapAngleBrackets(match.Groups["code"].Value);
            if (match.Groups["angleUrl"].Success) return match.Groups["angleUrl"].Value;
            return match.Value;
        });
    }

    private static string StripWrappingBackticks(string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '`' && trimmed[^1] == '`')
        {
            return UnwrapAngleBrackets(trimmed[1..^1]);
        }
        return UnwrapAngleBrackets(trimmed);
    }

    private static string UnwrapAngleBrackets(string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length >= 2 && trimmed[0] == '<' && trimmed[^1] == '>')
        {
            return trimmed[1..^1];
        }
        return trimmed;
    }

    private static string NormalizeNewlines(string value) =>
        value.Replace("\f", "\n").Replace("\r\n", "\n").Replace('\r', '\n');

    private static bool IsHorizontalRule(string trimmed) =>
        trimmed.Length >= 3 && (trimmed.All(c => c == '-') || trimmed.All(c => c == '='));

    private static bool TryParseHeading(string trimmed, out int level, out string text)
    {
        level = 0;
        text = string.Empty;
        int hashes = 0;
        while (hashes < trimmed.Length && trimmed[hashes] == '#')
        {
            hashes++;
        }

        if (hashes is >= 1 and <= 6 && hashes < trimmed.Length && trimmed[hashes] == ' ')
        {
            level = hashes;
            text = trimmed[(hashes + 1)..].Trim();
            return true;
        }

        return false;
    }

    private static bool IsTableRow(string trimmed) =>
        trimmed.StartsWith('|') && trimmed.EndsWith('|') && trimmed.Length >= 3;

    private static bool IsTableSeparatorRow(string trimmed)
    {
        if (!IsTableRow(trimmed))
        {
            return false;
        }

        string[] cells = SplitTableRow(trimmed);
        return cells.Length > 0 && cells.All(c => c.Length >= 3 && c.All(ch => ch is '-' or ':' or ' '));
    }

    private static string[] SplitTableRow(string trimmed)
    {
        string inner = trimmed.Trim('|');
        string[] rawCells = inner.Split('|');
        for (int i = 0; i < rawCells.Length; i++)
        {
            rawCells[i] = rawCells[i].Trim();
        }
        return rawCells;
    }

    private static bool IsBulletLine(string rawLine, out bool isIndented, out string text)
    {
        isIndented = rawLine.StartsWith("  ", StringComparison.Ordinal) || rawLine.StartsWith('\t');
        string trimmed = rawLine.Trim();
        if (trimmed.StartsWith("- ", StringComparison.Ordinal))
        {
            text = trimmed[2..].Trim();
            return true;
        }

        text = string.Empty;
        return false;
    }

    private static bool IsIndentedBulletLine(string rawLine) =>
        IsBulletLine(rawLine, out bool isIndented, out _) && isIndented;

    private static bool IsNumberedLine(string trimmed, out string text)
    {
        Match match = NumberedListLineRegex().Match(trimmed);
        if (match.Success)
        {
            text = match.Groups["body"].Value.Trim();
            return true;
        }

        text = string.Empty;
        return false;
    }

    [GeneratedRegex(@"\*\*(?<bold>.+?)\*\*|\[(?<linkLabel>[^\]]+)\]\((?<linkTarget>[^)]+)\)|`(?<code>[^`]+)`|<(?<angleUrl>https?://[^>]+)>")]
    private static partial Regex InlineTokenRegex();

    [GeneratedRegex(@"<?(?<url>https?://[^\s>)]+)>?")]
    private static partial Regex AngleUrlOrPlainUrlRegex();

    [GeneratedRegex(@"^\d+\.\s+(?<body>.+)$")]
    private static partial Regex NumberedListLineRegex();

    [GeneratedRegex(@"^\d+\.\s+")]
    private static partial Regex NumberedPrefixRegex();

    [GeneratedRegex(@"^(?:\([a-z0-9]+\)|[a-z]\))\s+", RegexOptions.IgnoreCase)]
    private static partial Regex LetteredPrefixRegex();
}
