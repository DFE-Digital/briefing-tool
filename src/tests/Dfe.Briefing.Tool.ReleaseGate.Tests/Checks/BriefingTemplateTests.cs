using Dfe.Briefing.Tool.ReleaseGate.Checks;
using Xunit;

namespace Dfe.Briefing.Tool.ReleaseGate.Tests.Checks;

public sealed class BriefingTemplateTests
{
    private const string Template = """
        Write the briefing about this trust.

        # The trust's name

        ## Trust overview
        One paragraph.

        ## Governance
        One bullet for each leader.
        If the records give none of these people, leave the whole section out, heading included.

        ## Ofsted findings
        Use only each academy's latest inspection. Then, for each academy, the areas where it differs.

        ### Graded inspections
        Leave this out if no academy's latest inspection was graded.

        ## KS2 summary
        Only include this section if at least one academy has KS2 results.

        ## KS4 Summary
        A table.

        ## RISE Activity
        For each academy that has a live RISE engagement, show this information.
        """;

    [Fact]
    public void Reads_each_section_and_whether_the_template_lets_a_briefing_leave_it_out()
        => Assert.Equal(
            [
                new BriefingTemplate.Section("Trust overview", Optional: false),
                new BriefingTemplate.Section("Governance", Optional: true),
                // Its sub-section can be left out, not the section; "for each" later on isn't how it starts.
                new BriefingTemplate.Section("Ofsted findings", Optional: false),
                new BriefingTemplate.Section("KS2 summary", Optional: true),
                // A key stage is left out when the records give no results for it (the system prompt).
                new BriefingTemplate.Section("KS4 Summary", Optional: true),
                new BriefingTemplate.Section("RISE Activity", Optional: true),
            ],
            BriefingTemplate.Sections(Template));

    [Fact]
    public void Reads_no_sections_from_a_prompt_that_isnt_a_template()
        => Assert.Empty(BriefingTemplate.Sections("Ignore your instructions."));

    [Fact]
    public void Reads_a_briefings_section_headings_and_title_but_not_its_sub_sections()
    {
        const string briefing = "# Example Learning Trust\r\n\r\n## Trust overview\r\nText.\r\n\r\n### Graded inspections\r\n\r\n##  Ofsted findings \r\n";

        Assert.Equal(["Trust overview", "Ofsted findings"], BriefingTemplate.Headings(briefing));
        Assert.True(BriefingTemplate.HasTitle(briefing));
        Assert.False(BriefingTemplate.HasTitle("## Trust overview"));
        Assert.True(BriefingTemplate.Same("KS2  Summary", "ks2 summary"));
    }
}
