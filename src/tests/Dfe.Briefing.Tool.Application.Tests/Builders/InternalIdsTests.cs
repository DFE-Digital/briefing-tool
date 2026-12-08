using Dfe.Briefing.Tool.Application.Builders;
using Xunit;

namespace Dfe.Briefing.Tool.Application.Tests.Builders;

public sealed class InternalIdsTests
{
    [Theory]
    [InlineData("[Evidence 1]\ncase_id: 10\ncase_risk_rating: Red", "[Evidence 1]\ncase_risk_rating: Red")]
    [InlineData("[Evidence 1]\nsupport_project_id: 7\r\nestablishment_urn: 900001", "[Evidence 1]\nestablishment_urn: 900001")]
    [InlineData("[Evidence 1]\nid: a1b2c3\ntrust_name: Test Trust", "[Evidence 1]\ntrust_name: Test Trust")]
    [InlineData("[Evidence 1]\ntrust_name: Test Trust\nCase_ID: 10", "[Evidence 1]\ntrust_name: Test Trust\n")]
    public void Remove_TakesOutEachInternalIdLine(string records, string expected)
        => Assert.Equal(expected, InternalIds.Remove(records));

    [Theory]
    [InlineData("[Evidence 1]\nestablishment_urn: 900001\ntrust_reference_number: TR09001")]
    [InlineData("[Evidence 1]\npaid_amount: 100\nvalid: true\nidaci_score: 0.2")]
    [InlineData("[Evidence 1]\nsummary: Case id: 10 was closed")]
    [InlineData("[Evidence 1]\nrise: {\"case_id\": 10, \"rag\": \"Red\"}")]
    public void Remove_LeavesTheUrnTrnAndEveryOtherField(string records)
        => Assert.Equal(records, InternalIds.Remove(records));
}
