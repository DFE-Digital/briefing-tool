using System.Text.RegularExpressions;
using System.Linq;

namespace Dfe.Briefing.Tool.Application.Documents;

/// <summary>How a table is laid out: on which pages, its columns' widths, and the size of its text.</summary>
/// <param name="IsLandscape">Whether the table goes on landscape pages.</param>
/// <param name="ColumnWidths">Each column's width, in twentieths of a point (twips), together as wide as the page's text.</param>
/// <param name="FontSize">The size of the table's text in half-points, or null for the document's own text size.</param>
internal sealed record WordTablePlan(bool IsLandscape, int[] ColumnWidths, string? FontSize);

/// <summary>
/// Lays a table out on a portrait page whenever it can be read there, so the document keeps to portrait pages: a column
/// can be narrowed until its longest word fills a line, its text wrapping onto more lines, and the text set a little
/// smaller. Only a table that still wouldn't fit goes on landscape pages, set smaller again if it must be. Widths are in
/// twentieths of a point (twips), as Word measures them.
/// </summary>
internal static partial class WordTableLayout
{
    /// <summary>The width of the text on an A4 portrait page: 21cm less two 2.54cm margins.</summary>
    public const int PortraitWidth = 9026;

    /// <summary>The width of the text on an A4 landscape page: 29.7cm less two 2.54cm margins.</summary>
    public const int LandscapeWidth = 13958;

    /// <summary>The space after each cell's text (its right margin), as the page leaves it.</summary>
    public const int CellPadding = 200;

    // A character of 11pt Arial, on the generous side, so a word measured to fit a column does.
    private const int CharacterWidth = 110;

    // Text sizes in half-points: the document's own, and those tried, largest first, before the next kind of page.
    private const int TextHalfPoints = 22;
    private static readonly int[] PortraitSizes = [22, 20, 18];
    private static readonly int[] LandscapeSizes = [22, 20, 18, 16];

    // A column is given room for its text up to this length on one line; longer text wraps.
    private const int LineCharacters = 30;

    // No column is narrower than this, unless all its text is shorter, so short words aren't one to a line.
    private const int MinimumCharacters = 8;

    // A longer word, such as a web address, may break across lines rather than widen its column further.
    private const int LongestWordCharacters = 20;

    private sealed record Column(int Characters, int MinimumCharacters);

    public static WordTablePlan Plan(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var columns = Measure(rows);
        return TryFit(columns, PortraitWidth, PortraitSizes, isLandscape: false)
               ?? TryFit(columns, LandscapeWidth, LandscapeSizes, isLandscape: true)
               ?? Layout(columns, LandscapeWidth, LandscapeSizes[^1], isLandscape: true);
    }

    // The first text size at which every column is at least as wide as its minimum.
    private static WordTablePlan? TryFit(IReadOnlyList<Column> columns, int pageWidth, int[] sizes, bool isLandscape)
    {
        foreach (var size in from size in sizes
                             where columns.Sum(column => Width(column.MinimumCharacters, size)) <= pageWidth
                             select size)
        {
            return Layout(columns, pageWidth, size, isLandscape);
        }

        return null;
    }

    /// <summary>
    /// Columns as wide as their text, when that fits, filling the page; otherwise each at its minimum, with the room
    /// left shared out to the columns with more text; otherwise at their minimums in proportion.
    /// </summary>
    private static WordTablePlan Layout(IReadOnlyList<Column> columns, int pageWidth, int size, bool isLandscape)
    {
        var widths = columns.Select(column => Width(column.Characters, size)).ToArray();
        var minimums = columns.Select(column => Width(column.MinimumCharacters, size)).ToArray();

        int[] layout;
        if (widths.Sum() <= pageWidth)
            layout = Scale(widths, pageWidth);
        else if (minimums.Sum() <= pageWidth)
            layout = Share(minimums, widths, pageWidth);
        else
            layout = Scale(minimums, pageWidth);

        return new WordTablePlan(isLandscape, layout, size == TextHalfPoints ? null : size.ToString());
    }

    private static int[] Scale(int[] widths, int pageWidth)
    {
        var total = widths.Sum();
        if (total == 0)
            return widths;

        var scaled = widths.Select(width => (int)((long)width * pageWidth / total)).ToArray();
        scaled[^1] += pageWidth - scaled.Sum();
        return scaled;
    }

    private static int[] Share(int[] minimums, int[] widths, int pageWidth)
    {
        var room = pageWidth - minimums.Sum();
        var wanted = widths.Zip(minimums, (width, minimum) => width - minimum).ToArray();
        var totalWanted = wanted.Sum();

        var shared = minimums.Select((minimum, column) => minimum + (int)((long)room * wanted[column] / totalWanted)).ToArray();
        shared[^1] += pageWidth - shared.Sum();
        return shared;
    }

    private static int Width(int characters, int size) => (characters * CharacterWidth * size / TextHalfPoints) + CellPadding;

    private static List<Column> Measure(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var count = rows.Count == 0 ? 0 : rows.Max(row => row.Count);
        var columns = Enumerable.Range(0, count).Select(_ => new Column(0, 0)).ToList();
        foreach (var row in rows)
        {
            for (var index = 0; index < row.Count; index++)
                columns[index] = Widest(columns[index], Measure(row[index]));
        }

        return columns;
    }

    private static Column Measure(string text)
    {
        var words = WhiteSpace().Split(text.Trim());
        var length = string.Join(' ', words).Length;
        var longestWord = words.Max(word => word.Length);

        return new Column(
            Math.Min(length, LineCharacters),
            Math.Max(Math.Min(longestWord, LongestWordCharacters), Math.Min(length, MinimumCharacters)));
    }

    private static Column Widest(Column column, Column cell)
        => new(Math.Max(column.Characters, cell.Characters), Math.Max(column.MinimumCharacters, cell.MinimumCharacters));

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
