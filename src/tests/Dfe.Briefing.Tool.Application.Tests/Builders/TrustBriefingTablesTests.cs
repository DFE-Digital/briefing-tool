using Dfe.Briefing.Tool.Application.Builders;
using GovUK.Dfe.AI.Agents.ValueObjects;
using Xunit;

namespace Dfe.Briefing.Tool.Application.Tests.Builders;

public sealed class TrustBriefingTablesTests
{
    private const string Oak =
        "[Evidence 2]\nestablishment_urn: 900001\nestablishment_name: Oak Primary\nestablishment_type: Academy converter\n" +
        "phase_of_education: Primary\nestablishment_age_range: 4 to 11\nlocal_authority_name: Exampleshire\nschool_capacity: 1420\n" +
        "number_on_roll: 431\n" +
        "ofsted_all_inspections: {\"20 April 2023\":{\"inspection_details\":{\"inspection_start_date\":\"14 March 2023\",\"ofsted_system\":\"old\"," +
        "\"overall_effectiveness\":\"Good\",\"quality_of_education\":\"Good\",\"behaviour_and_attitudes\":\"Outstanding\",\"early_years_provision\":\"No Judgement\"," +
        "\"safeguarding_is_effective\":\"Yes\",\"relative_to_joining_trust_date\":\"inspection completed after joining trust\"}}}\n" +
        "ks2_performance_latest: {\"2024/25\":{\"key_stage_2_measure\":{\"expected_standard\":{\"reading_writing_maths\":{\"all_pupils\":{\"national\":\"62.62%\",\"school\":\"71%\"}}," +
        "\"maths\":{\"all_pupils\":{\"national\":\"74.58%\",\"school\":\"88%\"}}}}}}\n" +
        "ks2_performance_historic: {\"2023/24\":{\"key_stage_2_measure\":{\"expected_standard\":{\"reading_writing_maths\":{\"all_pupils\":{\"national\":\"61.13%\",\"school\":\"69%\"}}}}}}";

    private const string Elm =
        "[Evidence 3]\nestablishment_urn: 900002\nestablishment_name: Elm Academy\nphase_of_education: Secondary\nlocal_authority_name: Westshire\n" +
        "establishment_website: https://www.elm.example.org\n" +
        "ofsted_all_inspections: {\"21 September 2022\":{\"inspection_details\":{\"inspection_start_date\":\"21 June 2022\",\"ofsted_system\":\"old\"," +
        "\"overall_effectiveness\":\"Inadequate\",\"safeguarding_is_effective\":\"No\"}}," +
        "\"9 June 2026\":{\"inspection_details\":{\"inspection_start_date\":\"24 March 2026\",\"ofsted_system\":\"report_cards\",\"achievement\":\"Needs attention\"," +
        "\"inclusion\":\"Expected standard\",\"safeguarding_standards\":\"Met\",\"relative_to_joining_trust_date\":\"inspection started after joining trust\"}}}\n" +
        "ks4_performance_latest: {\"2024/25\":{\"key_stage_4_measure\":{\"attainment8_average\":{\"total_average\":{\"local_authority\":\"45\",\"national\":\"46.1\",\"school\":\"40.6\"}}}}}";

    private const string Ash =
        "[Evidence 4]\nestablishment_urn: 900003\nestablishment_name: Ash School\nphase_of_education: Secondary\nlocal_authority_name: Eastshire\nestablishment_age_range: 11-16\n" +
        "ks4_performance_latest: {\"2024/25\":{\"key_stage_4_measure\":{\"attainment8_average\":{\"total_average\":{\"local_authority\":\"43.2\",\"national\":\"46.1\",\"school\":\"56.7\"}}}}}";

    private static readonly string Evidence =
        $"=== Trust record ===\n\n[Evidence 1]\ntrust_name: Example Trust\n\n=== Its academies' records ===\n\n{Oak}\n\n{Elm}\n\n{Ash}\n\n=== Rise concerns ===\n\nNo records were found.";

    private static readonly string EvidenceWithGovernance = Evidence.Replace(
        "trust_name: Example Trust\n", "trust_name: Example Trust\ntrust_governance: {\"chair_of_trustees\":{\"cot_name\":\"Riley Madeup\"}}\n", StringComparison.Ordinal);

    // Oak's record has no address and Elm's has one; Ash's has no source.
    private static readonly EvidenceSource[] Sources =
        [new(2, "900001 Oak Primary…"), new(3, "900002 Elm Academy…") { Link = new Uri("https://www.elm.example.org/") }];

    private static string? Tables(string briefing, string evidence) => TrustBriefingTables.Add(briefing, new AgentEvidence(evidence, Sources));

    [Fact]
    public void Add_ListsEveryAcademyAlphabetically_CitingItsRecord_UnderTheAcademiesHeading_WithNotAvailableForWhatItsRecordDoesntGive()
    {
        var briefing = Tables("# Example Trust\n\n## Academies in the trust\n\n## Ofsted findings\n\nSummary.", Evidence)!;

        Assert.Contains(
            "## Academies in the trust\n\n- Ash School\n  - URN: 900003\n  - Type of school: Not available\n  - Phase: Secondary\n  - Age range: 11–16\n",
            briefing, StringComparison.Ordinal);
        Assert.Contains("- Elm Academy [<a href=\"https://www.elm.example.org/\">900002 Elm Academy…</a>]\n", briefing, StringComparison.Ordinal);
        Assert.Contains("  - Website: https://www.elm.example.org\n- Oak Primary [900001 Oak Primary…]\n", briefing, StringComparison.Ordinal);
        Assert.Contains(
            "  - Capacity and number on roll: capacity 1,420; number on roll 431\n  - Website: Not available\n\n## Ofsted findings",
            briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_PutsEachAcademyInTheOfstedTableOfItsLatestInspection_AfterTheAgentsSentence_ReplacingAnyTableTheAgentWrote()
    {
        // Ash School has no inspection, so it's in the graded table with "Not available"; every academy is in one table.
        const string agent =
            "# Example Trust\n\n## Ofsted findings\n\nOne sentence.\n\n### Graded inspections\n\nThe table gives each graded inspection.\n\n" +
            "| Academy | Grade |\n|---|---|\n| Elm Academy | Inadequate |\n\n### Report card inspections\n\nThe table gives each report card.\n\n## KS2 summary\n\nText.";

        var briefing = Tables(agent, Evidence)!;

        Assert.Contains(
            "### Graded inspections\n\nThe table gives each graded inspection.\n\n" +
            "| Academy | Inspection date | Overall effectiveness | Other area grades | Safeguarding | Before or after joining |\n" +
            "|---|---|---|---|---|---|\n" +
            "| Ash School | Not available | Not available | Not available | Not available | Not available |\n" +
            "| Oak Primary | 14 March 2023 | Good | Quality of education: Good; Behaviour and attitudes: Outstanding; Early years provision: No Judgement | Yes | After |\n\n" +
            "### Report card inspections\n\nThe table gives each report card.\n\n" +
            "| Academy | Inspection date | Inclusion | Achievement | Safeguarding | Before or after joining |\n" +
            "|---|---|---|---|---|---|\n" +
            "| Elm Academy | 24 March 2026 | Expected standard | Needs attention | Met | After |\n\n## KS2 summary",
            briefing, StringComparison.Ordinal);
        Assert.DoesNotContain("| Elm Academy | Inadequate |", briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_GivesKs2ResultsForTheCurrentAndPreviousYear_OnlyForAcademiesWithResults_WithTheNationalRowInASecondTable()
    {
        var briefing = Tables("# Example Trust\n\n## KS2 summary\n\n### Reading, writing and maths\n\nRange sentence.", Evidence)!;

        Assert.EndsWith(
            "Range sentence.\n\n| Results | 2024/25 | 2023/24 |\n|---|---|---|\n| Oak Primary | 71% | 69% |\n\n" +
            "| Local and national | 2024/25 | 2023/24 |\n|---|---|---|\n| National | 62.62% | 61.13% |\n\n" +
            // The agent left out "Other KS2 measures", so it's added at the end of its section.
            "### Other KS2 measures\n\n| Results | GPS 2024/25 | Reading 2024/25 | Writing 2024/25 | Maths 2024/25 | Science 2024/25 | " +
            "Reading, writing and maths (disadvantaged pupils) 2024/25 |\n" +
            "|---|---|---|---|---|---|---|\n| Oak Primary | Not available | Not available | Not available | 88% | Not available | Not available |\n\n" +
            "| Local and national | GPS 2024/25 | Reading 2024/25 | Writing 2024/25 | Maths 2024/25 | Science 2024/25 | " +
            "Reading, writing and maths (disadvantaged pupils) 2024/25 |\n" +
            "|---|---|---|---|---|---|---|\n| National | Not available | Not available | Not available | 74.58% | Not available | Not available |\n",
            briefing, StringComparison.Ordinal);
        Assert.DoesNotContain("Elm Academy", briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_GivesKs4Attainment8_WithEachLocalAuthorityAndNationalInASecondTable_AndNotAvailableForAYearNotGiven()
    {
        var briefing = Tables("# Example Trust\n\n## KS4 summary\n\n### Attainment 8\n\nRange sentence.\n\n### Other KS4 measures\n\nText.", Evidence)!;

        Assert.Contains(
            "| Results | 2024/25 | 2023/24 |\n|---|---|---|\n| Ash School | 56.7 | Not available |\n| Elm Academy | 40.6 | Not available |\n\n" +
            "| Local and national | 2024/25 | 2023/24 |\n|---|---|---|\n" +
            "| Eastshire | 43.2 | Not available |\n| Westshire | 45 | Not available |\n| National | 46.1 | Not available |\n\n" +
            "### Other KS4 measures",
            briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_KeepsAnAcademyWhoseResultsAreAllDataNotApplicable_ShowingThemAsGiven()
    {
        const string willow =
            "[Evidence 5]\nestablishment_urn: 900004\nestablishment_name: Willow Primary\n" +
            "ks2_performance_latest: {\"2024/25\":{\"key_stage_2_measure\":{\"expected_standard\":{\"reading_writing_maths\":{\"all_pupils\":{\"school\":\"Data not applicable\"}}}}}}";
        var evidence = Evidence.Replace("\n\n=== Rise concerns", $"\n\n{willow}\n\n=== Rise concerns", StringComparison.Ordinal);

        var briefing = Tables("# Example Trust\n\n## KS2 summary\n\n### Reading, writing and maths\n\nRange sentence.", evidence)!;

        Assert.Contains("| Oak Primary | 71% | 69% |\n| Willow Primary | Data not applicable | Not available |\n\n| Local and national |", briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_GivesKs2LocalAuthorityAndNationalFiguresInASecondTable_AndOnlyTheTemplatesOtherMeasures()
    {
        const string birch =
            "[Evidence 2]\nestablishment_urn: 900005\nestablishment_name: Birch Primary\nlocal_authority_name: Exampleshire\n" +
            "ks2_performance_latest: {\"2024/25\":{\"key_stage_2_measure\":{" +
            "\"expected_standard\":{\"reading_writing_maths\":{\"all_pupils\":{\"local_authority\":\"58.61%\",\"national\":\"62.62%\",\"school\":\"60%\"}," +
            "\"disadvantaged_pupils\":{\"school\":\"45%\"}},\"maths\":{\"all_pupils\":{\"local_authority\":\"71.7%\",\"national\":\"74.58%\",\"school\":\"67%\"}}}," +
            "\"progress_measure_score\":{\"reading\":{\"all_pupils\":{\"school\":\"2.1\"}}}}}}";
        var evidence = $"=== Its academies' records ===\n\n{birch}";

        var briefing = Tables("# Example Trust\n\n## KS2 summary\n\n### Reading, writing and maths\n\nA.\n\n### Other KS2 measures\n\nB.", evidence)!;

        Assert.Contains("| Birch Primary | 60% | Not available |\n\n| Local and national | 2024/25 | 2023/24 |\n|---|---|---|\n" +
            "| Exampleshire | 58.61% | Not available |\n| National | 62.62% | Not available |",
            briefing, StringComparison.Ordinal);
        Assert.Contains(
            "| Results | GPS 2024/25 | Reading 2024/25 | Writing 2024/25 | Maths 2024/25 | Science 2024/25 | " +
            "Reading, writing and maths (disadvantaged pupils) 2024/25 |\n" +
            "|---|---|---|---|---|---|---|\n" +
            "| Birch Primary | Not available | Not available | Not available | 67% | Not available | 45% |\n\n" +
            "| Local and national | GPS 2024/25 | Reading 2024/25 | Writing 2024/25 | Maths 2024/25 | Science 2024/25 | " +
            "Reading, writing and maths (disadvantaged pupils) 2024/25 |\n" +
            "|---|---|---|---|---|---|---|\n" +
            "| Exampleshire | Not available | Not available | Not available | 71.7% | Not available | Not available |\n" +
            "| National | Not available | Not available | Not available | 74.58% | Not available | Not available |",
            briefing, StringComparison.Ordinal);
        Assert.DoesNotContain("progress score", briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_ReadsYearsTheRecordsGiveAsSixDigits_AsTheAcademicYear()
    {
        const string birch =
            "[Evidence 2]\nestablishment_urn: 900005\nestablishment_name: Birch Primary\nlocal_authority_name: Exampleshire\n" +
            "ks2_performance_latest: {\"202425\":{\"key_stage_2_measure\":{\"expected_standard\":{\"reading_writing_maths\":" +
            "{\"all_pupils\":{\"local_authority\":\"69.39%\",\"national\":\"62.62%\",\"school\":\"79%\"}}}}}}\n" +
            "ks2_performance_historic: {\"202324\":{\"key_stage_2_measure\":{\"expected_standard\":{\"reading_writing_maths\":" +
            "{\"all_pupils\":{\"local_authority\":\"70.66%\",\"national\":\"61.13%\",\"school\":\"86%\"}}}}}}";
        var evidence = $"=== Its academies' records ===\n\n{birch}";

        var briefing = Tables("# Example Trust\n\n## KS2 summary\n\n### Reading, writing and maths\n\nA.", evidence)!;

        Assert.Contains("| Results | 2024/25 | 2023/24 |\n|---|---|---|\n| Birch Primary | 79% | 86% |\n\n" +
            "| Local and national | 2024/25 | 2023/24 |\n|---|---|---|\n| Exampleshire | 69.39% | 70.66% |\n| National | 62.62% | 61.13% |",
            briefing, StringComparison.Ordinal);
        Assert.DoesNotContain("202425", briefing, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("# Example Trust\n\nText.")]
    [InlineData("")]
    public void Add_AddsNothingToASectionTheAgentLeftOut(string agent)
        => Assert.Equal(agent, Tables(agent, Evidence));

    [Fact]
    public void Add_AddsTheAcademiesSectionAfterGovernance_WhenTheAgentLeftItOut()
    {
        var briefing = Tables("# Example Trust\n\n## Trust overview\n\nText.\n\n## Governance\n\nTrustees.\n\n## Pupil Population\n\nPupils.", EvidenceWithGovernance)!;

        Assert.Contains("## Governance\n\nTrustees.\n\n## Academies in the trust\n\n- Ash School\n", briefing, StringComparison.Ordinal);
        Assert.Contains("  - Website: Not available\n\n## Pupil Population\n\nPupils.", briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_AddsTheAcademiesSectionAfterTheTrustOverview_WhenThereIsNoGovernance_AndNoOtherSectionTheAgentLeftOut()
    {
        var briefing = Tables("# Example Trust\n\n## Trust overview\n\nText.", Evidence)!;

        Assert.StartsWith("# Example Trust\n\n## Trust overview\n\nText.\n\n## Academies in the trust\n\n- Ash School\n", briefing, StringComparison.Ordinal);
        Assert.Single(briefing.Split('\n'), static line => line.StartsWith("## ", StringComparison.Ordinal) && line != "## Trust overview");
    }

    [Theory]
    [InlineData("")]
    [InlineData("trust_governance: {}\n")]
    [InlineData("trust_governance: null\n")]
    public void Add_RemovesTheGovernanceSection_WhenTheTrustRecordNamesNoOne(string governance)
    {
        var evidence = Evidence.Replace("trust_name: Example Trust\n", $"trust_name: Example Trust\n{governance}", StringComparison.Ordinal);

        var briefing = Tables("# Example Trust\n\n## Trust overview\n\nText.\n\n## Governance\n\nNo governance information is given.\n\n## Pupil Population\n\nPupils.", evidence)!;

        Assert.DoesNotContain("## Governance", briefing, StringComparison.Ordinal);
        Assert.DoesNotContain("No governance information", briefing, StringComparison.Ordinal);
        Assert.Contains("## Trust overview\n\nText.\n\n## Academies in the trust", briefing, StringComparison.Ordinal);
        Assert.Contains("## Pupil Population\n\nPupils.", briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_KeepsTheGovernanceSection_WhenTheTrustRecordIsntInTheEvidence()
    {
        const string evidence = "=== Its academies' records ===\n\nNo records were found.";
        const string agent = "# Example Trust\n\n## Governance\n\nTrustees.";

        Assert.Equal(agent, Tables(agent, evidence));
    }

    [Fact]
    public void Add_RemovesTheKs2Summary_WhenNoAcademyHasKs2Results_WhateverTheAgentWroteUnderIt()
    {
        var evidence = $"=== Trust record ===\n\n[Evidence 1]\ntrust_name: Example Trust\n\n=== Its academies' records ===\n\n{Elm}\n\n{Ash}";

        var briefing = Tables(
            "# Example Trust\n\n## KS2 summary\nThis section is not included because no academy has KS2 results.\n\n## KS4 summary\n\n### Attainment 8\n\nRange sentence.",
            evidence)!;

        Assert.DoesNotContain("KS2", briefing, StringComparison.Ordinal);
        Assert.Contains("## KS4 summary\n\n### Attainment 8\n\nRange sentence.", briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_RemovesTheKs4Summary_WhenNoAcademyHasKs4Results()
    {
        var evidence = $"=== Trust record ===\n\n[Evidence 1]\ntrust_name: Example Trust\n\n=== Its academies' records ===\n\n{Oak}";

        var briefing = Tables("# Example Trust\n\n## KS2 summary\n\n### Reading, writing and maths\n\nRange sentence.\n\n## KS4 summary\n\n(Left out: no results.)", evidence)!;

        Assert.DoesNotContain("KS4", briefing, StringComparison.Ordinal);
        Assert.Contains("## KS2 summary", briefing, StringComparison.Ordinal);
    }

    [Fact]
    public void Add_WithNoAcademyRecords_ReturnsTheBriefingAsItIs()
    {
        const string agent = "# Example Trust\n\n## Academies in the trust\n\n- Written by the agent";

        Assert.Equal(agent, Tables(agent, "=== Its academies' records ===\n\nNo records were found."));
    }
}
