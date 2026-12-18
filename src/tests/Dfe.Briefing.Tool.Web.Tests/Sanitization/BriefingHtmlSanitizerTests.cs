using Dfe.Briefing.Tool.Application.Services;
using Dfe.Briefing.Tool.Domain.Enums;
using Dfe.Briefing.Tool.Web.Sanitization;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Xunit;

namespace Dfe.Briefing.Tool.Web.Tests.Sanitization;

public sealed class BriefingHtmlSanitizerTests
{
    [Theory]
    [InlineData("reference")]
    [InlineData("web-reference")]
    public void KeepsTheReferenceListsIds(string referenceIdPrefix)
        => Assert.Contains($"""<li id="{referenceIdPrefix}-1">""", BriefingHtmlSanitizer.Sanitize("Rated good [Evidence A].", referenceIdPrefix));

    private const string RecastLink = "[RECAST Trust overview link](https://recast.example.org/trust/TR99001)";

    [Fact]
    public void ShowsTheRecastTrustOverviewLinkAsALink()
    {
        var html = BriefingHtmlSanitizer.Sanitize($"## RECAST cases\n\n- Amber-Green [Evidence A]\n\n{RecastLink}");

        Assert.Contains("""<a href="https://recast.example.org/trust/TR99001">RECAST Trust overview link</a>""", html, StringComparison.Ordinal);
    }

    // The download is made from the HTML the page shows (Summary's OnPostDownloadAsync), so the link is in it too.
    [Fact]
    public void TheWordDownloadHasTheRecastTrustOverviewLink()
    {
        var html = BriefingHtmlSanitizer.Sanitize($"## RECAST cases\n\n- Amber-Green [Evidence A]\n\n{RecastLink}") ?? string.Empty;

        var download = new BriefingDocumentService().Create("Example Learning Trust", BriefingDocumentKind.Summary, html, new DateOnly(2026, 12, 18));

        using var stream = new MemoryStream(download.Content);
        using var word = WordprocessingDocument.Open(stream, isEditable: false);
        var main = word.MainDocumentPart!;
        var link = Assert.Single(main.Document!.Body!.Descendants<Hyperlink>(), hyperlink => hyperlink.InnerText == "RECAST Trust overview link");
        Assert.Equal(new Uri("https://recast.example.org/trust/TR99001"), main.HyperlinkRelationships.Single(relationship => relationship.Id == link.Id).Uri);
    }

    [Theory]
    [InlineData("main-content")]
    [InlineData("reference-1-extra")]
    [InlineData("other-reference-1")]
    public void RemovesAnyOtherId(string id)
    {
        var html = BriefingHtmlSanitizer.Sanitize($"""<p id="{id}">Rated good.</p>""");

        Assert.Contains("Rated good.", html);
        Assert.DoesNotContain("id=", html);
    }
}
