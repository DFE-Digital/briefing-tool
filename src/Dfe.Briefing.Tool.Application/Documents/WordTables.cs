using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Dfe.Briefing.Tool.Application.Documents;

/// <summary>A table row: the content of each of its cells, and whether it's a header row.</summary>
internal sealed record WordTableRow(IReadOnlyList<IReadOnlyList<OpenXmlElement>> Cells, bool IsHeader);

/// <summary>
/// A Word table drawn as the page draws the briefing's tables: across the page, with no lines between columns, a heavy
/// black line under the header row and a grey line under each row. The header row repeats at the top of each page the
/// table runs onto, and no row is split across pages.
/// </summary>
internal static class WordTables
{
    private const uint HeaderBorderSize = 16; // 2pt, in eighths of a point
    private const uint RowBorderSize = 6;     // 0.75pt
    private const string CellMarginTopBottom = "100";

    /// <param name="rows">The table's rows, all of them: a long table runs on over as many pages as it needs.</param>
    /// <param name="columnWidths">Each column's width, in twentieths of a point.</param>
    /// <param name="fontSize">The size to set the table's text in, in half-points; null for the text's own size.</param>
    public static Table Create(IReadOnlyList<WordTableRow> rows, IReadOnlyList<int> columnWidths, string? fontSize = null)
    {
        var table = new Table(
            new TableProperties(
                new TableWidth { Width = columnWidths.Sum().ToString(), Type = TableWidthUnitValues.Dxa },
                new TableLayout { Type = TableLayoutValues.Fixed },
                new TableCellMarginDefault(
                    new TopMargin { Width = CellMarginTopBottom, Type = TableWidthUnitValues.Dxa },
                    new TableCellLeftMargin { Width = 0, Type = TableWidthValues.Dxa },
                    new BottomMargin { Width = CellMarginTopBottom, Type = TableWidthUnitValues.Dxa },
                    new TableCellRightMargin { Width = WordTableLayout.CellPadding, Type = TableWidthValues.Dxa })),
            new TableGrid(columnWidths.Select(width => new GridColumn { Width = width.ToString() })));

        foreach (var row in rows)
            table.AppendChild(Row(row, columnWidths));

        if (fontSize is not null)
            SetFontSize(table, fontSize);

        return table;
    }

    // Each run, links' included. A run here has at most a style and bold, which the size goes after.
    private static void SetFontSize(Table table, string fontSize)
    {
        foreach (var run in table.Descendants<Run>())
        {
            var properties = run.RunProperties ?? run.PrependChild(new RunProperties());
            properties.Append(new FontSize { Val = fontSize }, new FontSizeComplexScript { Val = fontSize });
        }
    }

    private static TableRow Row(WordTableRow row, IReadOnlyList<int> columnWidths)
    {
        var properties = new TableRowProperties();
        properties.AppendChild(new CantSplit());
        if (row.IsHeader)
            properties.AppendChild(new TableHeader());

        var tableRow = new TableRow { TableRowProperties = properties };

        // A row with fewer cells than the table's widest is filled out with empty ones, as Word expects.
        for (var column = 0; column < columnWidths.Count; column++)
        {
            var content = column < row.Cells.Count ? row.Cells[column] : [];
            tableRow.AppendChild(Cell(content, columnWidths[column], row.IsHeader));
        }

        return tableRow;
    }

    private static TableCell Cell(IReadOnlyList<OpenXmlElement> content, int width, bool isHeader)
    {
        var bottomBorder = isHeader
            ? new BottomBorder { Val = BorderValues.Single, Size = HeaderBorderSize, Space = 0U, Color = WordStyles.TextColour }
            : new BottomBorder { Val = BorderValues.Single, Size = RowBorderSize, Space = 0U, Color = WordStyles.BorderColour };

        var paragraph = new Paragraph { ParagraphProperties = new ParagraphProperties { ParagraphStyleId = new ParagraphStyleId { Val = WordStyles.TableText } } };
        paragraph.Append(content);

        return new TableCell(
            new TableCellProperties(
                new TableCellWidth { Width = width.ToString(), Type = TableWidthUnitValues.Dxa },
                new TableCellBorders { BottomBorder = bottomBorder },
                new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Top }),
            paragraph);
    }
}
