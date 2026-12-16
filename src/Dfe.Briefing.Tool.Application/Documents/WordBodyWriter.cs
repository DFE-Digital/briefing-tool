using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Dfe.Briefing.Tool.Domain.Enums;
using Dfe.Briefing.Tool.Domain.ValueObjects.Documents;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Dfe.Briefing.Tool.Application.Documents;

/// <summary>
/// Writes the document's body from the HTML the page shows, block by block, as the page lays it out, starting with its
/// title, such as "Brief Buddy summary of" the school or trust.
/// </summary>
/// <remarks>
/// Pages are portrait. A table that can't be read on a portrait page (see <see cref="WordTableLayout"/>) starts a landscape
/// section of its own, taking the headings just before it so they stay with it, and the content after it starts a
/// portrait section again. In Word a section's page layout is held at its end: in the last paragraph of each section
/// but the last, and in the body's own section properties for the last.
/// </remarks>
internal sealed class WordBodyWriter(MainDocumentPart main, NumberingDefinitionsPart numbering, string footerId, BriefingDocumentKind kind)
{
    // The further context's paragraphs are set in under its numbered section headings, as on the page.
    private const string FurtherContextIndent = "300";

    private readonly Body body = main.Document?.Body ?? throw new InvalidOperationException("The document has no body to write to.");
    private readonly bool isFurtherContext = kind == BriefingDocumentKind.FurtherContext;

    private bool isLandscape;
    private int sectionStart;
    private int furtherContextSection;

    public void Write(BriefingDocument document)
    {
        var html = new HtmlParser().ParseDocument($"<body>{document.Html}</body>");

        // The document's title takes the place of a summary's own # title, the school's or trust's name alone, so the
        // name isn't shown twice; further context has no title of its own.
        if (html.Body!.FirstElementChild is { LocalName: "h1" } ownTitle)
            ownTitle.Remove();

        AddParagraph(Style(WordStyles.Heading(1)), [WordInlineContent.Text(document.Title)]);
        WriteBlocks(html.Body.ChildNodes);

        body.AppendChild(Section(isLandscape));
    }

    private void WriteBlocks(IEnumerable<INode> nodes)
    {
        var text = new List<INode>();
        foreach (var node in nodes)
        {
            if (node is IElement element && IsBlock(element))
            {
                AddTextParagraph(text);
                WriteBlock(element);
            }
            else
            {
                text.Add(node);
            }
        }

        AddTextParagraph(text);
    }

    private static bool IsBlock(IElement element)
        => element.LocalName is "h1" or "h2" or "h3" or "h4" or "p" or "ul" or "ol" or "table";

    private void WriteBlock(IElement element)
    {
        switch (element.LocalName)
        {
            case "p":
                AddParagraph(ContentProperties(), Inline(element.ChildNodes));
                break;
            case "ul":
            case "ol":
                WriteList(element, level: 0);
                break;
            case "table":
                WriteTable(element);
                break;
            default:
                WriteHeading(element);
                break;
        }
    }

    // Text outside any block element, as a paragraph of its own.
    private void AddTextParagraph(List<INode> nodes)
    {
        if (nodes.Count == 0)
            return;

        AddParagraph(ContentProperties(), Inline(nodes));
        nodes.Clear();
    }

    private void WriteHeading(IElement heading)
    {
        var level = heading.LocalName[1] - '0';
        var content = Inline(heading.ChildNodes);
        if (!isFurtherContext)
        {
            AddParagraph(Style(WordStyles.Heading(level)), content);
            return;
        }

        // The further context's headings are all the size of its panel's heading, and its sections (h3) are numbered,
        // as the page numbers them: the numbers aren't in its text.
        if (level == 3 && content.Count > 0)
            content.Insert(0, WordInlineContent.Text($"{++furtherContextSection}. "));

        AddParagraph(Style(WordStyles.Heading(Math.Max(level, 3))), content);
    }

    private void WriteList(IElement list, int level)
    {
        var listId = list.LocalName == "ol" ? WordNumbering.AddNumberedList(numbering, level) : WordNumbering.BulletListId;
        foreach (var item in list.Children.Where(child => child.LocalName == "li"))
            WriteListItem(item, listId, level);
    }

    // The item's text is one bulleted or numbered paragraph; a further paragraph in it is set in under that, and a
    // list in it is nested a level deeper.
    private void WriteListItem(IElement item, int listId, int level)
    {
        var text = new List<INode>();
        var isFirst = true;
        foreach (var node in item.ChildNodes)
        {
            if (node is IElement element && IsBlock(element))
            {
                isFirst = AddListText(text, listId, level, isFirst);
                isFirst = WriteListBlock(element, listId, level, isFirst);
            }
            else
            {
                text.Add(node);
            }
        }

        AddListText(text, listId, level, isFirst);
    }

    private bool WriteListBlock(IElement element, int listId, int level, bool isFirst)
    {
        switch (element.LocalName)
        {
            case "ul":
            case "ol":
                WriteList(element, Math.Min(level + 1, WordNumbering.DeepestLevel));
                return isFirst;
            case "p":
                return AddListText([.. element.ChildNodes], listId, level, isFirst);
            default:
                WriteBlock(element);
                return isFirst;
        }
    }

    /// <returns>Whether the item still needs its bulleted or numbered paragraph.</returns>
    private bool AddListText(List<INode> nodes, int listId, int level, bool isFirst)
    {
        var content = Inline(nodes);
        nodes.Clear();
        if (content.Count == 0)
            return isFirst;

        var properties = new ParagraphProperties { ParagraphStyleId = new ParagraphStyleId { Val = WordStyles.ListParagraph } };
        if (isFirst)
            properties.AppendChild(new NumberingProperties(new NumberingLevelReference { Val = level }, new NumberingId { Val = listId }));
        else
            properties.AppendChild(new Indentation { Left = WordNumbering.Indent(level).ToString() });

        AddParagraph(properties, content);
        return false;
    }

    private void WriteTable(IElement table)
    {
        var rows = table.QuerySelectorAll("tr")
            .Select(row => (Row: row, Cells: row.Children.Where(cell => cell.LocalName is "th" or "td").ToList()))
            .Where(row => row.Cells.Count > 0)
            .ToList();
        if (rows.Count == 0)
            return;

        var plan = WordTableLayout.Plan(
            [.. rows.Select(row => (IReadOnlyList<string>)[.. row.Cells.Select(cell => cell.TextContent)])]);
        UseOrientation(plan.IsLandscape);

        var tableRows = rows.Select(row => new WordTableRow(
            [.. row.Cells.Select(cell => (IReadOnlyList<OpenXmlElement>)Inline(cell.ChildNodes, isBold: cell.LocalName == "th"))],
            IsHeader: row.Row.ParentElement?.LocalName == "thead" || row.Cells.All(cell => cell.LocalName == "th")));

        AddTable(WordTables.Create([.. tableRows], plan.ColumnWidths, plan.FontSize));
    }

    // Two tables side by side would join into one in Word, and the page leaves space under each: an empty paragraph
    // after it does both, and can end its section.
    private void AddTable(Table table)
    {
        body.AppendChild(table);
        body.AppendChild(new Paragraph { ParagraphProperties = Spacer() });
    }

    private void AddParagraph(ParagraphProperties? properties, IEnumerable<OpenXmlElement> content)
    {
        var runs = content.ToList();
        if (runs.Count == 0)
            return;

        UseOrientation(landscape: false);

        var paragraph = new Paragraph();
        if (properties is not null)
            paragraph.ParagraphProperties = properties;
        paragraph.Append(runs);
        body.AppendChild(paragraph);
    }

    private ParagraphProperties? ContentProperties()
        => isFurtherContext ? new ParagraphProperties { Indentation = new Indentation { Left = FurtherContextIndent } } : null;

    private static ParagraphProperties Style(string styleId) => new() { ParagraphStyleId = new ParagraphStyleId { Val = styleId } };

    // An empty paragraph with no space under it: after a table, or to end a section.
    private static ParagraphProperties Spacer() => new() { SpacingBetweenLines = new SpacingBetweenLines { After = "0" } };

    private List<OpenXmlElement> Inline(IEnumerable<INode> nodes, bool isBold = false)
        => WordInlineContent.From(main, nodes, isBold);

    /// <summary>
    /// Ends the current section when the next block needs the other orientation. A table going on landscape pages takes
    /// the headings just before it, so they aren't left at the foot of the portrait page.
    /// </summary>
    private void UseOrientation(bool landscape)
    {
        if (landscape == isLandscape)
            return;

        var headings = landscape ? TakeTrailingHeadings() : [];
        if (body.ChildElements.Count > sectionStart)
            EndSection();

        isLandscape = landscape;
        body.Append(headings);
    }

    private List<Paragraph> TakeTrailingHeadings()
    {
        var headings = new List<Paragraph>();
        while (body.ChildElements.Count > sectionStart && body.LastChild is Paragraph paragraph && IsHeading(paragraph))
        {
            paragraph.Remove();
            headings.Insert(0, paragraph);
        }

        return headings;
    }

    private static bool IsHeading(Paragraph paragraph)
        => paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value?.StartsWith(WordStyles.HeadingPrefix, StringComparison.Ordinal) is true;

    // The section's layout goes in its last paragraph: the empty one after a table, or else a new empty one.
    private void EndSection()
    {
        if (body.LastChild is not Paragraph { ParagraphProperties: { } properties } last
            || last.Elements<Run>().Any() || properties.Elements<SectionProperties>().Any())
        {
            properties = Spacer();
            body.AppendChild(new Paragraph { ParagraphProperties = properties });
        }

        properties.AppendChild(Section(isLandscape));
        sectionStart = body.ChildElements.Count;
    }

    private SectionProperties Section(bool landscape)
        => new(
            new FooterReference { Type = HeaderFooterValues.Default, Id = footerId },
            new SectionType { Val = SectionMarkValues.NextPage },
            landscape
                ? new PageSize { Width = 16838U, Height = 11906U, Orient = PageOrientationValues.Landscape }
                : new PageSize { Width = 11906U, Height = 16838U, Orient = PageOrientationValues.Portrait },
            new PageMargin { Top = 1440, Right = 1440U, Bottom = 1440, Left = 1440U, Header = 720U, Footer = 720U, Gutter = 0U });
}
