using System.Text.Json.Nodes;
using Dfe.Briefing.Tool.ReleaseGate.Checks;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;
using Xunit;
using static Dfe.Briefing.Tool.ReleaseGate.Tests.Checks.CheckTestData;

namespace Dfe.Briefing.Tool.ReleaseGate.Tests.Checks;

public sealed class TestBriefingTests
{
    private const string OverviewAddress = "https://recast.example.org/trust/TR99001";

    private static TestRecord Recast(string? overview = OverviewAddress)
        => new("recast", "recast_concerns_index", JsonNode.Parse(
            $$"""{ "trust_reference_number": "TR99001", "trust_name": "Example Learning Trust", "case_risk_rating": "Amber-Green"{{(overview is null ? string.Empty : $", \"trust_overview_URL\": \"{overview}\"")}} }""")!.AsObject());

    [Fact]
    public void A_records_web_address_is_its_link_and_not_in_its_text_as_the_search_gives_it()
    {
        var recast = TestBriefing.From([Trust(), Recast()])!.Records.RecastConcerns;

        Assert.DoesNotContain(OverviewAddress, recast.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("trust_overview_URL", recast.Text, StringComparison.Ordinal);
        Assert.Contains("case_risk_rating: Amber-Green", recast.Text, StringComparison.Ordinal);
        var source = Assert.Single(recast.Sources);
        Assert.Equal(1, source.Number);
        Assert.Equal(new Uri(OverviewAddress), source.Link);
    }

    [Fact]
    public void A_record_with_no_web_address_has_no_source()
    {
        var recast = TestBriefing.From([Trust(), Recast(overview: null)])!.Records.RecastConcerns;

        Assert.True(recast.HasEvidence);
        Assert.Empty(recast.Sources);
    }

    [Fact]
    public void A_value_that_isnt_a_whole_web_address_stays_in_the_text()
    {
        var recast = TestBriefing.From([Trust(), Recast(overview: "see https://recast.example.org")])!.Records.RecastConcerns;

        Assert.Contains("see https://recast.example.org", recast.Text, StringComparison.Ordinal);
        Assert.Empty(recast.Sources);
    }

    [Fact]
    public void Taking_the_link_out_leaves_the_case_records_unchanged()
    {
        var record = Recast();

        TestBriefing.From([Trust(), record]);

        Assert.Equal(OverviewAddress, record.Fields["trust_overview_URL"]!.GetValue<string>());
    }
}
