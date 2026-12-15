using Dfe.Briefing.Tool.Domain.ValueObjects;
using Dfe.Briefing.Tool.Infrastructure.Documents;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Xunit;

namespace Dfe.Briefing.Tool.Infrastructure.Tests.Documents;

public sealed class BriefingDocumentServiceTests
{
    private static readonly DateOnly GeneratedOn = new(2026, 12, 15);

    private readonly BriefingDocumentService _service = new();

    private static List<Paragraph> Paragraphs(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var word = WordprocessingDocument.Open(stream, isEditable: false);
        return [.. (word.MainDocumentPart?.Document?.Body ?? throw new InvalidOperationException("The document has no body.")).Descendants<Paragraph>()
            .Where(paragraph => paragraph.InnerText.Length > 0)
            .Select(paragraph => (Paragraph)paragraph.CloneNode(true))];
    }

    [Fact]
    public void ASummary_IsAWordDocumentTitledWithTheSchoolsOrTrustsName()
    {
        var download = _service.Create("Test Academy", BriefingDocumentKind.Summary, "<h1>Test Academy</h1><p>Rated good.</p>", GeneratedOn);

        Assert.Equal(BriefingDocumentService.WordContentType, download.ContentType);
        Assert.Equal("Brief Buddy summary - Test Academy - 2026-12-15.docx", download.FileName);
        Assert.Equal(["Brief Buddy summary of Test Academy", "Rated good."], Paragraphs(download.Content).Select(paragraph => paragraph.InnerText));
    }

    [Fact]
    public void FurtherContext_IsAWordDocumentTitledAsFurtherContext()
    {
        var download = _service.Create("Test Academy", BriefingDocumentKind.FurtherContext,
            "<h2>More background information</h2><p>In the news.</p>", GeneratedOn);

        Assert.Equal("Brief Buddy further context - Test Academy - 2026-12-15.docx", download.FileName);
        Assert.Equal("Brief Buddy further context for Test Academy", Paragraphs(download.Content)[0].InnerText);
    }

    [Theory]
    [InlineData("St Mary's C/E: \"Primary\"", "St Mary's C-E- -Primary-")]
    [InlineData("A\\B*C?D<E>F|G", "A-B-C-D-E-F-G")]
    [InlineData("  Test Academy  ", "Test Academy")]
    public void NamesTheFile_WithoutCharactersAFileNameCantHold(string subjectName, string fileName)
        => Assert.Equal($"Brief Buddy summary - {fileName} - 2026-12-15.docx",
            _service.Create(subjectName, BriefingDocumentKind.Summary, "<p>Rated good.</p>", GeneratedOn).FileName);
}
