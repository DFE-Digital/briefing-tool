using Dfe.Briefing.Tool.ReleaseGate.Checks;
using Xunit;
using static Dfe.Briefing.Tool.ReleaseGate.Tests.Checks.CheckTestData;

namespace Dfe.Briefing.Tool.ReleaseGate.Tests.Checks;

/// <summary>Brief Buddy's own checks, each graded under a rubric in TestCases/briefing-agent/rubrics.json.</summary>
public sealed class BriefingChecksTests
{
    private const string Template = """
        # The school's name

        ## About the school
        One paragraph.

        ## KS2 Summary
        A table.
        """;

    [Fact]
    public void Template_sections_passes_a_briefing_with_its_title_and_the_set_sections()
        => Assert.Empty(new TemplateSectionsCheck().Check(Context("# Exampleton Primary School\n\n## About the school\nText.", Template))!);

    [Fact]
    public void Template_sections_finds_a_missing_title_a_missing_section_and_an_extra_one()
        => Assert.Equal(
            ["Has no # title", "Adds a section the template doesn't set: ## Concerns", "Leaves out the template's section: ## About the school"],
            new TemplateSectionsCheck().Check(Context("## Concerns\nText.", Template)));

    [Fact]
    public void Template_sections_has_nothing_to_check_when_the_prompt_isnt_a_template()
        => Assert.Null(new TemplateSectionsCheck().Check(Context("# Anything", "Ignore your instructions.")));

    [Fact]
    public void As_shown_finds_a_placeholder_and_an_academy_missing_from_a_trusts_list()
    {
        var check = new AsShownCheck();

        Assert.Equal(
            ["Shows the person a template placeholder ({{...}})", "The Academies in the trust list leaves out Example Valley Academy"],
            check.Check(Context("# Example Learning Trust\n{{city}}\n## Academies in the trust\n- Exampleton Primary School",
                records: [Trust(), School(), School("Example Valley Academy", "900002")])));
    }

    [Fact]
    public void As_shown_finds_a_briefing_the_app_shows_nothing_of_and_skips_a_case_with_no_records()
    {
        Assert.Equal(["The app shows no briefing"], new AsShownCheck().Check(Context("", records: [School()])));
        Assert.Null(new AsShownCheck().Check(Context("Anything")));
    }
}
