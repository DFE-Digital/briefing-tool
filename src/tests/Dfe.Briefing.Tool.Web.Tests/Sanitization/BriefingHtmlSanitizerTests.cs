using Dfe.Briefing.Tool.Web.Sanitization;
using Xunit;

namespace Dfe.Briefing.Tool.Web.Tests.Sanitization;

public sealed class BriefingHtmlSanitizerTests
{
    [Theory]
    [InlineData("reference")]
    [InlineData("web-reference")]
    public void KeepsTheReferenceListsIds(string referenceIdPrefix)
        => Assert.Contains($"""<li id="{referenceIdPrefix}-1">""", BriefingHtmlSanitizer.Sanitize("Rated good [Evidence A].", referenceIdPrefix));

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
