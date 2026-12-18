using Dfe.Briefing.Tool.Application.Builders;
using GovUK.Dfe.AI.Agents.ValueObjects;
using Xunit;

namespace Dfe.Briefing.Tool.Application.Tests.Builders;

public sealed class RecastTrustOverviewLinkTests
{
    private const string Link = """<a href="https://recast.example.org/trust/TR99001">RECAST Trust overview link</a>""";

    private static readonly ContextResult Recast = RecastWith(new Uri("https://recast.example.org/trust/TR99001"));

    private const string LiveCases =
        "## RECAST cases\n\n### Live cases\n\n- Case created 3 March 2025\n  - Overall risk rating: Amber-Green\n\n";

    private const string Nti = "### Notice to Improve (NTI) action\n\nNo live NTI action at this trust.\n\n## RISE\n\nText.";

    private static ContextResult RecastWith(Uri? link)
        => new("[Evidence 1]\ncase_risk_rating: Amber-Green", HasEvidence: true) { Sources = [new EvidenceSource(1, "Example Learning Trust", link)] };

    [Fact]
    public void Add_WithALiveCase_PutsTheLinkAtTheEndOfTheLiveCases()
    {
        var briefing = RecastTrustOverviewLink.Add($"# Example Trust\n\n{LiveCases}{Nti}", Recast);

        Assert.Equal(
            $"# Example Trust\n\n## RECAST cases\n\n### Live cases\n\n- Case created 3 March 2025\n  - Overall risk rating: Amber-Green\n\n{Link}\n\n{Nti}",
            briefing);
    }

    [Fact]
    public void Add_WithNoLiveCases_LeavesTheBriefingAsItIs()
    {
        var original = $"# Example Trust\n\n## RECAST cases\n\n### Live cases\n\nThere are currently no live RECAST cases at this trust.\n\n{Nti}";

        Assert.Equal(original, RecastTrustOverviewLink.Add(original, Recast));
    }

    [Fact]
    public void Add_WithoutALiveCasesHeading_PutsTheLinkAfterTheSectionsOwnText()
    {
        var briefing = RecastTrustOverviewLink.Add($"## RECAST cases\n\n- Case created 3 March 2025\n\n{Nti}", Recast);

        Assert.Equal($"## RECAST cases\n\n- Case created 3 March 2025\n\n{Link}\n\n{Nti}", briefing);
    }

    [Fact]
    public void Add_AtTheEndOfTheBriefing_PutsTheLinkLast()
    {
        var briefing = RecastTrustOverviewLink.Add("## RECAST cases\n\n### Live cases\n\n- Case created 3 March 2025\n", Recast);

        Assert.Equal($"## RECAST cases\n\n### Live cases\n\n- Case created 3 March 2025\n\n{Link}", briefing);
    }

    [Fact]
    public void Add_WithNoRecastSection_LeavesTheBriefingAsItIs()
    {
        const string original = "# Example Trust\n\n## Trust overview\n\nText.";

        Assert.Equal(original, RecastTrustOverviewLink.Add(original, Recast));
    }

    [Fact]
    public void Add_WhenTheRecordsGiveNoWebAddress_LeavesTheBriefingAsItIs()
    {
        var original = $"{LiveCases}{Nti}";

        Assert.Equal(original, RecastTrustOverviewLink.Add(original, RecastWith(null)));
        Assert.Equal(original, RecastTrustOverviewLink.Add(original, RecastWith(new Uri("ftp://recast.example.org/trust"))));
        Assert.Equal(original, RecastTrustOverviewLink.Add(original, new ContextResult("No concerns were found.", HasEvidence: false)));
    }

    [Fact]
    public void Add_EncodesTheAddress()
    {
        var briefing = RecastTrustOverviewLink.Add(LiveCases, RecastWith(new Uri("https://recast.example.org/trust?id=1&tab=\"a\"")));

        Assert.Contains("""<a href="https://recast.example.org/trust?id=1&amp;tab=%22a%22">RECAST Trust overview link</a>""", briefing, StringComparison.Ordinal);
    }
}
