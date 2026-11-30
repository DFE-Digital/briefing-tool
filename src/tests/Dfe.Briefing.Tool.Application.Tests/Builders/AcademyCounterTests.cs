using Dfe.Briefing.Tool.Application.Builders;
using Xunit;

namespace Dfe.Briefing.Tool.Application.Tests.Builders;

public sealed class AcademyCounterTests
{
    private static string Academy(int evidence, string urn, string phase, string localAuthority, string inspections)
        => $"--- establishment_index Evidence {evidence} ---\nestablishment_name: Academy {urn}\nestablishment_urn: {urn}\n" +
           $"phase_of_education: {phase}\nlocal_authority_name: {localAuthority}\nofsted_all_inspections: {inspections}\n\n";

    private static string Judged(string date, string judgement) => $"[{{\"inspection_date\": \"{date}\", \"overall_effectiveness\": \"{judgement}\"}}]";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("No academies were found for this trust.")]
    public void Count_WithNoAcademyRecords_ReturnsNull(string? records)
        => Assert.Null(AcademyCounter.Count(records));

    [Fact]
    public void Count_KeepsANameOnlyRecordApart_WhenTwoAcademiesShareThatName()
    {
        var records =
            "--- establishment_index Evidence 1 ---\nestablishment_name: St Mary's\nestablishment_urn: 900001\nphase_of_education: Primary\n\n" +
            "--- establishment_index Evidence 2 ---\nestablishment_name: St Mary's\nestablishment_urn: 900002\nphase_of_education: Secondary\n\n" +
            "--- establishment_index Evidence 3 ---\nestablishment_name: St Mary's\nphase_of_education: Primary\n\n";

        Assert.StartsWith("academies_counted: 3\n", AcademyCounter.Count(records), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Good", "Requires improvement", "Requires improvement")]   // different grades: the most serious
    [InlineData("Requires improvement", "Good", "Requires improvement")]   // whichever record comes first
    [InlineData(null, "Good", "Good")]                                     // a record without a grade doesn't hide one
    public void Count_ReconcilesRecordsSharingTheLatestInspectionDate(string? first, string? second, string counted)
    {
        static string Inspection(string? grade) => grade is null
            ? "[{\"inspection_date\": \"2024-02-20\"}]"
            : Judged("2024-02-20", grade);
        var records =
            Academy(1, "900001", "Primary", "Exampleshire", Inspection(first)) +
            Academy(2, "900001", "Primary", "Exampleshire", Inspection(second));

        Assert.Contains($"by_latest_ofsted_inspection: {counted} 1\n", AcademyCounter.Count(records), StringComparison.Ordinal);
    }

    [Fact]
    public void Count_CountsByPhaseJudgementAndLocalAuthority()
    {
        var records =
            Academy(1, "900001", "Primary", "Exampleshire", Judged("2023-03-14", "Good")) +
            Academy(2, "900002", "Secondary", "Otherton", Judged("2022-11-28", "Inadequate")) +
            Academy(3, "900003", "Primary", "Exampleshire", Judged("2021-05-01", "Requires improvement")) +
            Academy(4, "900004", "Primary", "Exampleshire", Judged("2019-01-10", "Outstanding"));

        Assert.Equal(
            "academies_counted: 4\n" +
            "by_phase: Primary 3, Secondary 1\n" +
            "by_latest_ofsted_inspection: Inadequate 1, Requires improvement 1, Good 1, Outstanding 1\n" +
            "by_local_authority: Exampleshire 3, Otherton 1",
            AcademyCounter.Count(records));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // the same records in reverse: the counts don't depend on the order the search gives them in
    public void Count_CountsAnAcademyWithSeveralRecordsOnce_TakingEachFieldFromItsNewestRecord_AndItsLatestInspectionFromAll(bool reversed)
    {
        // Academy 900001 has three records: an older dated one; one with its name but no URN (and no date, so the
        // oldest), giving its latest inspection; and the newest, giving its phase but not its local authority.
        string[] academyRecords =
        [
            "[Evidence 1]\nestablishment_name: Academy 900001\nestablishment_urn: 900001\nphase_of_education: Primary\n" +
            "local_authority_name: Oldshire\nlast_changed_date: 2023-01-10\nofsted_all_inspections: " + Judged("2018-02-01", "Requires improvement") + "\n\n",
            "[Evidence 2]\nestablishment_name: academy 900001\nlocal_authority_name: Undatedshire\nofsted_all_inspections: " + Judged("2023-03-14", "Good") + "\n\n",
            "[Evidence 3]\nestablishment_urn: 900001\nphase_of_education: All-through\nlast_changed_date: 15-10-2026\n\n",
            Academy(4, "900002", "Secondary", "Exampleshire", Judged("2022-11-28", "Good")),
        ];
        var records = string.Concat(reversed ? academyRecords.Reverse() : academyRecords);

        Assert.Equal(
            "academies_counted: 2\n" +
            "by_phase: All-through 1, Secondary 1\n" +
            "by_latest_ofsted_inspection: Good 2\n" +
            "by_local_authority: Exampleshire 1, Oldshire 1",
            AcademyCounter.Count(records));
    }

    [Fact]
    public void Count_GivesNotJudged_WhenTheLatestInspectionHasNoOverallJudgement_AndNotAvailable_WhenThereIsNoInspection()
    {
        var records =
            Academy(1, "900001", "Primary", "Exampleshire",
                "[{\"inspection_date\": \"2025-01-20\"}, {\"inspection_date\": \"2022-01-01\", \"overall_effectiveness\": \"Good\"}]") +
            Academy(2, "900002", "Primary", "Exampleshire", "[]") +
            Academy(3, "900003", "Primary", "Exampleshire", "{}") +
            Academy(4, "900004", "Primary", "Exampleshire", Judged("2023-01-01", "Good"));

        Assert.Contains("by_latest_ofsted_inspection: Good 1, Not judged 1, Not available 2\n",
            AcademyCounter.Count(records), StringComparison.Ordinal);
    }

    [Fact]
    public void Count_GivesNotAvailable_ForAMissingPhaseOrLocalAuthority_AndPutsItLast()
    {
        var records =
            "[Evidence 1]\nestablishment_urn: 900001\n\n" +
            Academy(2, "900002", "Secondary", "Otherton", Judged("2023-01-01", "Good"));

        var counts = AcademyCounter.Count(records);

        Assert.Contains("by_phase: Secondary 1, Not available 1\n", counts, StringComparison.Ordinal);
        Assert.EndsWith("by_local_authority: Otherton 1, Not available 1", counts, StringComparison.Ordinal);
    }

    [Fact]
    public void Count_PutsJudgementWordingItDoesntKnowAfterTheJudgements_AndBeforeNotJudged()
    {
        var records =
            Academy(1, "900001", "Primary", "Exampleshire", "[{\"inspection_date\": \"2025-01-20\"}]") +
            Academy(2, "900002", "Primary", "Exampleshire", Judged("2023-01-01", "Serious weaknesses")) +
            Academy(3, "900003", "Primary", "Exampleshire", Judged("2023-01-01", "Good"));

        Assert.Contains("by_latest_ofsted_inspection: Good 1, Serious weaknesses 1, Not judged 1\n",
            AcademyCounter.Count(records), StringComparison.Ordinal);
    }

    private static string ReportCard(string date, params (string Area, string Grade)[] areas)
        => $"[{{\"inspection_date\": \"{date}\", " + string.Join(", ", areas.Select(area => $"\"{area.Area}\": \"{area.Grade}\"")) + "}]";

    [Fact]
    public void Count_KeepsGradedInspectionsReportCardsAndUngradedInspectionsApart()
    {
        var records =
            Academy(1, "900001", "Primary", "Exampleshire", Judged("2023-03-14", "Requires improvement")) +
            Academy(2, "900002", "Primary", "Exampleshire",
                ReportCard("2025-12-02", ("inclusion", "Expected standard"), ("achievement", "Needs attention"), ("leadership_and_governance", "Expected standard"))) +
            Academy(3, "900003", "Primary", "Exampleshire", "[{\"inspection_date\": \"2025-03-10\", \"leadership_and_management\": \"Good\"}]") +
            Academy(4, "900004", "Secondary", "Exampleshire",
                ReportCard("2026-01-20", ("inclusion", "Urgent improvement"), ("curriculum_and_teaching", "Needs attention")));

        var counts = AcademyCounter.Count(records);

        Assert.Contains("by_latest_ofsted_inspection: Requires improvement 1, Report card 2, Not judged 1\n", counts, StringComparison.Ordinal);
        // Each academy once under each grade any of its areas has.
        Assert.Contains("report_card_academies_with_an_area_graded: Urgent improvement 1, Needs attention 2, Expected standard 1\n", counts, StringComparison.Ordinal);
    }

    [Fact]
    public void Count_UsesTheLatestInspection_WhicheverSystemItWasUnder_WithEveryRecordsAreaGradesWhenTheyShareItsDate()
    {
        var records =
            "[Evidence 1]\nestablishment_urn: 900001\nofsted_all_inspections: [" +
            "{\"inspection_date\": \"2026-02-03\", \"inclusion\": \"Strong standard\"}, " +
            "{\"inspection_date\": \"2021-06-01\", \"overall_effectiveness\": \"Inadequate\"}]\n\n" +
            "[Evidence 2]\nestablishment_urn: 900002\nofsted_all_inspections: [" +
            "{\"inspection_date\": \"2023-05-01\", \"overall_effectiveness\": \"Outstanding\"}]\n\n" +
            "[Evidence 3]\nestablishment_urn: 900002\nofsted_all_inspections: [" +
            "{\"inspection_date\": \"2019-05-01\", \"achievement\": \"Exceptional\"}]\n\n" +
            // Three records of academy 900003's latest inspection: a report card in any makes it one, with all their grades.
            "[Evidence 4]\nestablishment_urn: 900003\nofsted_all_inspections: [{\"inspection_date\": \"2025-12-02\", \"overall_effectiveness\": \"Good\"}]\n\n" +
            "[Evidence 5]\nestablishment_urn: 900003\nofsted_all_inspections: [{\"inspection_date\": \"2025-12-02\", \"achievement\": \"Needs attention\"}]\n\n" +
            "[Evidence 6]\nestablishment_urn: 900003\nofsted_all_inspections: [{\"inspection_date\": \"2025-12-02\", \"inclusion\": \"Strong standard\"}]";

        var counts = AcademyCounter.Count(records);

        Assert.Contains("by_latest_ofsted_inspection: Outstanding 1, Report card 2\n", counts, StringComparison.Ordinal);
        Assert.Contains("report_card_academies_with_an_area_graded: Needs attention 1, Strong standard 2\n", counts, StringComparison.Ordinal);
    }

    [Fact]
    public void Count_FindsReportCardGradesWhateverTheirFieldsAreCalled_NestedOrInAnyCase()
    {
        var records = Academy(1, "900001", "Primary", "Exampleshire",
            "[{\"inspection_date\": \"2026-02-03\", \"report_card\": {\"areas\": [{\"area\": \"Inclusion\", \"grade\": \"Strong Standard\"}]}, " +
            "\"overall_effectiveness\": \"Exceptional\"}]");

        var counts = AcademyCounter.Count(records);

        // A report card grade, even where an overall grade would be, makes it a report card - never an overall grade.
        Assert.Contains("by_latest_ofsted_inspection: Report card 1\n", counts, StringComparison.Ordinal);
        Assert.Contains("report_card_academies_with_an_area_graded: Strong Standard 1, Exceptional 1\n", counts, StringComparison.Ordinal);
    }

    // The index's own shape: inspections keyed by publication date, each with its grades under "inspection_details".
    private static string ByPublicationDate(params (string Published, string Details)[] inspections)
        => "{" + string.Join(",", inspections.Select(inspection =>
            $"\"{inspection.Published}\":{{\"inspection_details\":{{{inspection.Details}}}}}")) + "}";

    [Fact]
    public void Count_ReadsInspectionsKeyedByPublicationDate_WithTheirDetailsNested()
    {
        var records =
            Academy(1, "900001", "Secondary", "Exampleshire", ByPublicationDate(
                ("2012-03-29", "\"inspection_start_date\":\"2012-03-07\",\"ofsted_system\":\"old\",\"overall_effectiveness\":\"Good\",\"quality_of_education\":\"No Judgement\""),
                ("2026-03-25", "\"inspection_start_date\":\"2026-01-27\",\"ofsted_system\":\"report_cards\",\"achievement\":\"Expected standard\"," +
                               "\"post_16_provision_where_applicable\":\"Strong standard\",\"early_years_where_applicable\":\"Not applicable\",\"safeguarding_standards\":\"Met\""))) +
            Academy(2, "900002", "Secondary", "Exampleshire", ByPublicationDate(
                ("2023-12-18", "\"inspection_start_date\":\"2023-11-21\",\"ofsted_system\":\"old\",\"overall_effectiveness\":\"Good\""))) +
            // A later inspection with no overall grade, such as a monitoring visit, is the latest.
            Academy(3, "900003", "Secondary", "Exampleshire", ByPublicationDate(
                ("2019-05-01", "\"inspection_start_date\":\"2019-04-02\",\"ofsted_system\":\"old\",\"overall_effectiveness\":\"Inadequate\""),
                ("2024-12-02", "\"inspection_start_date\":\"2024-11-05\",\"ofsted_system\":\"old\",\"overall_effectiveness\":\"No Judgement\""))) +
            // A report card marked only by its system, with no area grade given.
            Academy(4, "900004", "Primary", "Exampleshire", ByPublicationDate(
                ("2026-02-10", "\"inspection_start_date\":\"2026-01-13\",\"ofsted_system\":\"report_cards\",\"safeguarding_standards\":\"Met\""))) +
            Academy(5, "900005", "Primary", "Exampleshire", "{}");

        var counts = AcademyCounter.Count(records);

        Assert.Contains("by_latest_ofsted_inspection: Good 1, Report card 2, Not judged 1, Not available 1\n", counts, StringComparison.Ordinal);
        Assert.Contains("report_card_academies_with_an_area_graded: Expected standard 1, Strong standard 1\n", counts, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"inspection_date": "2023-01-01", "overall_effectiveness": "Good"}""")]   // one inspection, not keyed by date
    [InlineData("\"Good\"")]
    public void Count_LeavesOutTheInspectionCounts_WhenAnAcademysInspectionsCantBeRead(string unreadable)
    {
        var records =
            Academy(1, "900001", "Primary", "Exampleshire", Judged("2023-01-01", "Good")) +
            Academy(2, "900002", "Primary", "Exampleshire", unreadable);

        Assert.Equal(
            "academies_counted: 2\n" +
            "by_phase: Primary 2\n" +
            "by_local_authority: Exampleshire 2",
            AcademyCounter.Count(records));
    }

    [Fact]
    public void Count_GivesNoReportCardLine_WhenNoAcademysLatestInspectionIsAReportCard()
        => Assert.DoesNotContain("report_card",
            AcademyCounter.Count(Academy(1, "900001", "Primary", "Exampleshire", Judged("2023-01-01", "Good"))), StringComparison.Ordinal);

    [Fact]
    public void Count_CountsEachAcademyWithRiseSupportOnce_AndEachRecastCaseOnce()
    {
        var academies =
            Academy(1, "900001", "Primary", "Exampleshire", Judged("2023-01-01", "Good")) +
            Academy(2, "900002", "Primary", "Exampleshire", Judged("2023-01-01", "Good"));
        var rise =
            "[Evidence 1]\nsupport_project_id: 1\nestablishment_urn: 900001\n\n" +
            "[Evidence 2]\nsupport_project_id: 2\nestablishment_urn: 900001";
        var recast =
            "[Evidence 1]\ncase_id: 10\ncase_risk_rating: Red\ncase_concerns_type: Financial\nnti_live: true\n\n" +
            "[Evidence 2]\ncase_id: 10\ncase_risk_rating: Red\ncase_concerns_type: Financial\n\n" +
            "[Evidence 3]\ncase_id: 11\ncase_risk_rating: Amber\ncase_concerns_type: Governance\nnti_live: false\nnti_warning_letter_live: Yes\n\n" +
            "[Evidence 4]\ncase_id: 12\ncase_concerns_type: Governance";

        Assert.EndsWith(
            "by_local_authority: Exampleshire 2\n" +
            "academies_with_rise_support: 1\n" +
            "recast_cases: 3\n" +
            "recast_cases_by_risk_rating: Amber 1, Red 1, Not available 1\n" +
            "recast_cases_by_concerns_type: Governance 2, Financial 1\n" +
            "recast_nti_stage: NTI 1, NTI warning letter 1, No NTI 1",
            AcademyCounter.Count(academies, rise, recast), StringComparison.Ordinal);
    }

    [Fact]
    public void Count_GivesNoConcernLines_WhenThereAreNoConcerns()
        => Assert.EndsWith("by_local_authority: Exampleshire 1",
            AcademyCounter.Count(Academy(1, "900001", "Primary", "Exampleshire", Judged("2023-01-01", "Good")), null, "No records found."),
            StringComparison.Ordinal);
}
