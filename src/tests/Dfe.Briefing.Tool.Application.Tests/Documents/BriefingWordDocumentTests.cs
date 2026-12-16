using Dfe.Briefing.Tool.Application.Documents;
using Dfe.Briefing.Tool.Domain.Enums;
using Dfe.Briefing.Tool.Domain.ValueObjects.Documents;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using DocumentFormat.OpenXml.Wordprocessing;
using Markdig;
using Xunit;

namespace Dfe.Briefing.Tool.Application.Tests.Documents;

public sealed class BriefingWordDocumentTests
{
    private const string NarrowTable = """
        | Inspection | Judgement |
        | --- | --- |
        | March 2023 | Good |
        """;

    // A trust's academies: seven columns, whose text wraps to fit a portrait page.
    private const string AcademiesTable = """
        | Academy | URN | Type | Phase | Local authority | Ofsted judgement | Date joined |
        | --- | --- | --- | --- | --- | --- | --- |
        | Northfield Community Primary Academy | 100001 | Academy converter | Primary | Exampleshire | Requires improvement | 1 September 2019 |
        """;

    // A table the page scrolls both ways: many academies, each with many measures.
    private static string TallAndWideTable(int rows, int columns)
    {
        var lines = new List<string>
        {
            $"| Academy | {string.Join(" | ", Enumerable.Range(1, columns - 1).Select(column => $"Expected standard area {column}"))} |",
            $"|{string.Concat(Enumerable.Repeat(" --- |", columns))}",
        };
        lines.AddRange(Enumerable.Range(1, rows).Select(row =>
            $"| Academy number {row} | {string.Join(" | ", Enumerable.Range(1, columns - 1).Select(column => $"R{row}C{column}"))} |"));

        return string.Join('\n', lines);
    }

    // Eleven columns, each needing room for "standard": too many for a portrait page even in 9pt text.
    private static readonly string LandscapeTable = TallAndWideTable(rows: 2, columns: 11);

    private static Table LastTable(WordprocessingDocument word) => Body(word).Elements<Table>().Last();

    private static int TableWidth(Table table)
        => table.Elements<TableGrid>().Single().Elements<GridColumn>().Sum(column => int.Parse(column.Width!.Value!));

    private static List<string?> FontSizes(Table table)
        => [.. table.Descendants<Run>().Select(run => run.RunProperties?.FontSize?.Val?.Value).Distinct()];

    private const string SummaryTitle = "Brief Buddy summary of Test Academy";
    private const string FurtherContextTitle = "Brief Buddy further context for Test Academy";

    private static byte[] Create(string markdown, BriefingDocumentKind kind = BriefingDocumentKind.Summary)
        => BriefingWordDocument.Create(new BriefingDocument(kind == BriefingDocumentKind.FurtherContext ? FurtherContextTitle : SummaryTitle,
            Markdown.ToHtml(markdown, MarkdownPipeline), kind));

    // Pipe tables, as the web app's Markdown has them.
    private static readonly MarkdownPipeline MarkdownPipeline = new MarkdownPipelineBuilder().UsePipeTables().Build();

    private static T Read<T>(byte[] document, Func<WordprocessingDocument, T> read)
    {
        using var stream = new MemoryStream(document);
        using var word = WordprocessingDocument.Open(stream, isEditable: false);
        return read(word);
    }

    private static Body Body(WordprocessingDocument word) => word.MainDocumentPart?.Document?.Body ?? throw new InvalidOperationException("The document has no body.");

    private static string StyleOf(Paragraph paragraph) => paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value ?? string.Empty;

    private static Paragraph ParagraphWithText(WordprocessingDocument word, string text)
        => Body(word).Descendants<Paragraph>().First(paragraph => paragraph.InnerText.Contains(text, StringComparison.Ordinal));

    /// <summary>Each section's orientation, and the text of the body's elements in it, in order.</summary>
    private static List<(bool IsLandscape, List<string> Text)> Sections(WordprocessingDocument word)
    {
        var sections = new List<(bool, List<string>)>();
        var text = new List<string>();
        foreach (var element in Body(word).ChildElements)
        {
            var section = element as SectionProperties ?? element.GetFirstChild<ParagraphProperties>()?.GetFirstChild<SectionProperties>();
            if (element is not SectionProperties)
                text.Add(element.InnerText);

            if (section is null)
                continue;

            sections.Add((section.GetFirstChild<PageSize>()!.Orient?.Value == PageOrientationValues.Landscape, text));
            text = [];
        }

        return sections;
    }

    [Fact]
    public void IsAValidWordDocument()
    {
        var document = Create($"# Test Academy\n\nRated **Good**.\n\n- One\n  - Nested\n\n1. First\n\n{NarrowTable}\n\n{AcademiesTable}\n\n{LandscapeTable}\n\nAfter.");

        var errors = Read(document, word => new OpenXmlValidator(FileFormatVersions.Office2019).Validate(word).ToList());

        Assert.Empty(errors.Select(error => $"{error.Path?.XPath}: {error.Description}"));
    }

    [Fact]
    public void ASummary_StartsWithItsTitle_InPlaceOfItsOwnNameHeading()
    {
        var document = Create("# Test Academy\n\nRated good.");

        Read(document, word =>
        {
            var body = Body(word);
            Assert.Empty(body.Elements<Table>());

            var paragraphs = body.Elements<Paragraph>().Where(paragraph => paragraph.InnerText.Length > 0).ToList();
            Assert.Equal([SummaryTitle, "Rated good."], paragraphs.Select(paragraph => paragraph.InnerText));
            Assert.Equal("Heading1", StyleOf(paragraphs[0]));
            Assert.DoesNotContain("generated by AI", body.InnerText);
            return true;
        });
    }

    [Fact]
    public void FurtherContext_StartsWithItsTitle()
    {
        var document = Create("## More background information\n\nIn the news.", BriefingDocumentKind.FurtherContext);

        Read(document, word =>
        {
            var first = Body(word).Elements<Paragraph>().First();
            Assert.Equal(FurtherContextTitle, first.InnerText);
            Assert.Equal("Heading1", StyleOf(first));
            return true;
        });
    }

    [Theory]
    [InlineData("# Heading", "Heading1")]
    [InlineData("## Heading", "Heading2")]
    [InlineData("### Heading", "Heading3")]
    [InlineData("#### Heading", "Heading4")]
    public void UsesWordsHeadingStyles(string markdown, string style)
        => Assert.Equal(style, Read(Create($"Rated good.\n\n{markdown}"), word => StyleOf(ParagraphWithText(word, "Heading"))));

    [Fact]
    public void KeepsBulletsAndNumbers_NestingListsInLists()
    {
        var document = Create("- Bullet\n  - Nested bullet\n\n1. First\n2. Second\n\nText\n\n1. Again");

        Read(document, word =>
        {
            int? ListId(string text) => ParagraphWithText(word, text).ParagraphProperties?.NumberingProperties?.NumberingId?.Val?.Value;
            int? Level(string text) => ParagraphWithText(word, text).ParagraphProperties?.NumberingProperties?.NumberingLevelReference?.Val?.Value;

            Assert.Equal(0, Level("Bullet"));
            Assert.Equal(1, Level("Nested bullet"));
            Assert.Equal(ListId("Bullet"), ListId("Nested bullet"));
            Assert.Equal(ListId("First"), ListId("Second"));

            // Each numbered list counts from 1.
            Assert.NotNull(ListId("Again"));
            Assert.NotEqual(ListId("First"), ListId("Again"));
            Assert.NotEqual(ListId("Bullet"), ListId("First"));
            return true;
        });
    }

    [Fact]
    public void KeepsLinksToWebPages()
    {
        var document = Create("See [the school's website](https://test.example/about).");

        Read(document, word =>
        {
            var link = Body(word).Descendants<Hyperlink>().Single();
            Assert.Equal("the school's website", link.InnerText);
            Assert.Equal(new Uri("https://test.example/about"),
                (word.MainDocumentPart ?? throw new InvalidOperationException("The document has no main part.")).HyperlinkRelationships.Single(relationship => relationship.Id == link.Id).Uri);
            return true;
        });
    }

    [Fact]
    public void KeepsATablesRowsAndCells_WithAHeaderRowRepeatedOnEachPage()
    {
        var document = Create(NarrowTable);

        Read(document, word =>
        {
            var table = Body(word).Elements<Table>().Last();
            var rows = table.Elements<TableRow>().ToList();
            Assert.Equal(["Inspection", "Judgement"], rows[0].Elements<TableCell>().Select(cell => cell.InnerText));
            Assert.Equal(["March 2023", "Good"], rows[1].Elements<TableCell>().Select(cell => cell.InnerText));

            Assert.NotNull(rows[0].TableRowProperties?.GetFirstChild<TableHeader>());
            Assert.Null(rows[1].TableRowProperties?.GetFirstChild<TableHeader>());
            Assert.All(rows[0].Descendants<Run>(), run => Assert.NotNull(run.RunProperties?.Bold));
            return true;
        });
    }

    [Fact]
    public void ANarrowTable_StaysOnAPortraitPage()
    {
        var sections = Read(Create($"## Inspections\n\n{NarrowTable}\n\nAfter."), Sections);

        var section = Assert.Single(sections);
        Assert.False(section.IsLandscape);
    }

    [Fact]
    public void ATableThatFitsAPortraitPageWithItsTextWrapped_StaysPortrait_AtTheTextsOwnSize()
    {
        var document = Create($"# Test Academy\n\n## Academies\n\n{AcademiesTable}\n\nAfter.");

        Read(document, word =>
        {
            Assert.False(Assert.Single(Sections(word)).IsLandscape);

            // A4 portrait, 21cm, less two 2.54cm margins, in twentieths of a point.
            Assert.Equal(9026, TableWidth(LastTable(word)));
            Assert.Equal([null], FontSizes(LastTable(word)));
            return true;
        });
    }

    [Fact]
    public void ATableThatFitsAPortraitPageInSmallerText_StaysPortrait_SetALittleSmaller()
    {
        var document = Create($"# Test Academy\n\n{TallAndWideTable(rows: 2, columns: 9)}\n\nAfter.");

        Read(document, word =>
        {
            Assert.False(Assert.Single(Sections(word)).IsLandscape);
            Assert.Equal(["20"], FontSizes(LastTable(word)));
            return true;
        });
    }

    [Fact]
    public void ATableThatCantBeReadOnAPortraitPage_GoesOnALandscapePageWithItsHeading_AndThePagesAfterItArePortrait()
    {
        var sections = Read(Create($"Before.\n\n## Academies\n\n{LandscapeTable}\n\nAfter."), Sections);

        Assert.Equal([false, true, false], sections.Select(section => section.IsLandscape));
        Assert.Contains("Before.", sections[0].Text);
        Assert.Equal("Academies", sections[1].Text[0]);
        Assert.Contains(sections[1].Text, text => text.StartsWith("AcademyExpected", StringComparison.Ordinal));
        Assert.Contains("After.", sections[2].Text);
    }

    [Fact]
    public void LandscapeTablesTogether_ShareTheirLandscapePages()
    {
        var sections = Read(Create($"# Test Academy\n\nBefore.\n\n{LandscapeTable}\n\n{LandscapeTable}\n\nAfter."), Sections);

        Assert.Equal([false, true, false], sections.Select(section => section.IsLandscape));
        Assert.Equal(2, sections[1].Text.Count(text => text.StartsWith("AcademyExpected", StringComparison.Ordinal)));
    }

    [Fact]
    public void ALandscapeTable_IsAsWideAsALandscapePage_AtTheTextsOwnSize()
    {
        Read(Create(LandscapeTable), word =>
        {
            // A4 landscape, 29.7cm, less two 2.54cm margins, in twentieths of a point.
            Assert.Equal(13958, TableWidth(LastTable(word)));
            Assert.Equal([null], FontSizes(LastTable(word)));
            return true;
        });
    }

    [Fact]
    public void FurtherContext_NumbersItsSections_AsThePageDoes()
    {
        var document = Create("## More background information\n\n### Website\n\nFound it.\n\n### News and media coverage\n\nIn the news.",
            BriefingDocumentKind.FurtherContext);

        Read(document, word =>
        {
            Assert.Equal("1. Website", ParagraphWithText(word, "Website").InnerText);
            Assert.Equal("2. News and media coverage", ParagraphWithText(word, "News and media").InnerText);
            Assert.Equal("Heading3", StyleOf(ParagraphWithText(word, "More background information")));
            return true;
        });
    }

    [Fact]
    public void WithNoContent_IsStillAValidDocument()
    {
        var errors = Read(Create(string.Empty), word => new OpenXmlValidator(FileFormatVersions.Office2019).Validate(word).ToList());

        Assert.Empty(errors);
    }

    [Fact]
    public void ATallTable_KeepsEveryRow_WithItsHeaderRepeatedOnEachPage()
    {
        var document = Create(TallAndWideTable(rows: 120, columns: 3));

        Read(document, word =>
        {
            var rows = Body(word).Elements<Table>().Last().Elements<TableRow>().ToList();
            Assert.Equal(121, rows.Count);
            Assert.StartsWith("Academy number 120", rows[^1].InnerText, StringComparison.Ordinal);
            Assert.Single(rows, row => row.TableRowProperties?.GetFirstChild<TableHeader>() is not null);
            return true;
        });
    }

    [Fact]
    public void ATableTooWideForALandscapePage_KeepsEveryColumn_SetSmallerOnLandscapePages()
    {
        var document = Create($"# Test Academy\n\nBefore.\n\n{TallAndWideTable(rows: 40, columns: 14)}\n\nAfter.");

        Read(document, word =>
        {
            var table = Body(word).Elements<Table>().Last();
            var rows = table.Elements<TableRow>().ToList();
            Assert.Equal(41, rows.Count);
            Assert.All(rows, row => Assert.Equal(14, row.Elements<TableCell>().Count()));
            Assert.Equal("R40C13", rows[^1].Elements<TableCell>().Last().InnerText);

            // Smaller, but no smaller than 8pt (16 half-points).
            var sizes = table.Descendants<Run>().Select(run => int.Parse(run.RunProperties!.FontSize!.Val!.Value!)).Distinct().ToList();
            Assert.All(sizes, size => Assert.InRange(size, 16, 21));

            Assert.Equal([false, true, false], Sections(word).Select(section => section.IsLandscape));
            return true;
        });
    }

    [Fact]
    public void ATableThatFitsItsPage_KeepsTheTextsOwnSize()
    {
        var document = Create($"{NarrowTable}\n\n{AcademiesTable}");

        Read(document, word =>
        {
            Assert.All(Body(word).Elements<Table>().SelectMany(table => table.Descendants<Run>()),
                run => Assert.Null(run.RunProperties?.FontSize));
            return true;
        });
    }
}
