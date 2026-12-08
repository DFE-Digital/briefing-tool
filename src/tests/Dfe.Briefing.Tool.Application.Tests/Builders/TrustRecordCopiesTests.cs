using Dfe.Briefing.Tool.Application.Builders;
using GovUK.Dfe.AI.Agents.ValueObjects;
using Xunit;

namespace Dfe.Briefing.Tool.Application.Tests.Builders;

public sealed class TrustRecordCopiesTests
{
    private static readonly ContextResult Academies = new(
        "[Evidence 2]\nestablishment_urn: 900001\nestablishment_name: Oak Academy\n" +
        "attendance_latest: {\"pct_overall_absence\":\"5.1%\"}\n" +
        "socio_economic_latest: {\"fsm_pct\":\"20.5%\",\"ehcp_needs_pupil_count\":{\"All pupils\":12}}", HasEvidence: true);

    [Fact]
    public void Remove_TakesOutAFieldWhoseEveryValueIsInItsAcademysOwnRecord()
    {
        var trust = Trust(
            "establishment_attendance: {\"Oak Academy (900001)\":{\"attendance_latest\":{\"pct_overall_absence\":\"5.1%\"}}}\n" +
            "establishment_socio_economic: {\"Oak Academy (900001)\":{\"socio_economic_latest\":{\"fsm_pct\":\"20.5%\",\"ehcp_needs_pupil_count\":{\"All pupils\":12}}}}\n" +
            "trust_attendance_totals: {\"pct_overall_absence\":\"6.2%\"}");

        var result = TrustRecordCopies.Remove(trust, Academies);

        Assert.Equal("[Evidence 1]\ntrust_name: Example Trust\ntrust_attendance_totals: {\"pct_overall_absence\":\"6.2%\"}", result.Text);
    }

    [Theory]
    [InlineData("establishment_attendance: {\"Oak Academy (900001)\":{\"attendance_latest\":{\"pct_overall_absence\":\"9.9%\"}}}")]
    [InlineData("establishment_attendance: {\"Elm Academy (900002)\":{\"attendance_latest\":{\"pct_overall_absence\":\"5.1%\"}}}")]
    [InlineData("establishment_attendance: {\"Oak Academy (900001)\":{\"attendance_latest\":{\"pct_overall_absence\":\"5.1%\"}},\"trust_total\":\"6.2%\"}")]
    [InlineData("establishment_attendance: not json")]
    public void Remove_KeepsAFieldWithAnythingItsAcademiesOwnRecordsDontGive(string field)
    {
        var trust = Trust(field);

        var result = TrustRecordCopies.Remove(trust, Academies);

        Assert.Same(trust, result);
    }

    [Fact]
    public void Remove_KeepsFieldsItDoesntKnowAreCopies_EvenWhenTheirValuesMatch()
    {
        var trust = Trust("establishments_details: {\"Oak Academy (900001)\":{\"pct_overall_absence\":\"5.1%\"}}");

        Assert.Same(trust, TrustRecordCopies.Remove(trust, Academies));
    }

    [Fact]
    public void Remove_WithNoAcademyRecords_KeepsTheTrustRecordAsItIs()
    {
        var trust = Trust("establishment_attendance: {\"Oak Academy (900001)\":{\"attendance_latest\":{\"pct_overall_absence\":\"5.1%\"}}}");

        Assert.Same(trust, TrustRecordCopies.Remove(trust, new ContextResult("No academies were found.", HasEvidence: false)));
    }

    private static ContextResult Trust(string fields)
        => new($"[Evidence 1]\ntrust_name: Example Trust\n{fields}", HasEvidence: true);
}
