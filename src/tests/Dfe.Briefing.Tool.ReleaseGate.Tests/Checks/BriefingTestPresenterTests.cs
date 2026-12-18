using Dfe.Briefing.Tool.Application.Builders.Interfaces;
using Dfe.Briefing.Tool.Domain.ValueObjects;
using Dfe.Briefing.Tool.Domain.ValueObjects.Requests;
using Dfe.Briefing.Tool.ReleaseGate.Checks;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;
using GovUK.Dfe.AI.Agents.ValueObjects;
using NSubstitute;
using Xunit;
using static Dfe.Briefing.Tool.ReleaseGate.Tests.Checks.CheckTestData;

namespace Dfe.Briefing.Tool.ReleaseGate.Tests.Checks;

public sealed class BriefingTestPresenterTests
{
    private const string Added = "\n\n## Academies in the trust\n- Exampleton Primary School";

    private readonly IBriefingBuilder _builder = Substitute.For<IBriefingBuilder>();

    // The app's steps, faked: the trust's tables step adds the academies list, the presenter marks what it shows, and
    // the academies' order is kept.
    public BriefingTestPresenterTests()
    {
        _builder.BuildBriefingEvidence(Arg.Any<BriefingParameters>(), Arg.Any<BriefingRecords>()).Returns(new AgentEvidence("evidence"));
        _builder.AddTrustTables(Arg.Any<string?>(), Arg.Any<BriefingParameters>(), Arg.Any<AgentEvidence>()).Returns(call => call.ArgAt<string?>(0) + Added);
        _builder.PresentBriefing(Arg.Any<string?>()).Returns(call => $"{call.ArgAt<string?>(0)}\n(shown)");
        _builder.OrderAcademies(Arg.Any<string?>(), Arg.Any<BriefingParameters>(), Arg.Any<BriefingRecords>()).Returns(call => call.ArgAt<string?>(0));
        _builder.AddRecastTrustOverviewLink(Arg.Any<string?>(), Arg.Any<BriefingParameters>(), Arg.Any<BriefingRecords>()).Returns(call => call.ArgAt<string?>(0));
    }

    private ValueTask<string> Present(string answer, IReadOnlyList<TestRecord> records)
        => new BriefingTestPresenter(_builder).PresentAsync(
            new TestAnswer("briefing-agent", new TestCase { Id = "CASE-001", Title = "T", Question = "Q" }, records, new TestPrompt("Q", null), answer),
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task Gives_the_briefing_as_the_app_shows_it_after_its_own_steps()
        => Assert.Equal($"# Example Learning Trust{Added}\n(shown)", await Present("# Example Learning Trust", [Trust(), School()]));

    [Fact]
    public async Task Adds_the_RECAST_Trust_overview_link_last_as_the_app_does()
    {
        _builder.AddRecastTrustOverviewLink(Arg.Any<string?>(), Arg.Any<BriefingParameters>(), Arg.Any<BriefingRecords>())
            .Returns(call => call.ArgAt<string?>(0) + "\n(link)");

        Assert.Equal($"# Example Learning Trust{Added}\n(shown)\n(link)", await Present("# Example Learning Trust", [Trust(), School()]));
    }

    [Fact]
    public async Task Gives_an_empty_briefing_when_the_app_shows_nothing()
    {
        _builder.PresentBriefing(Arg.Any<string?>()).Returns((string?)null);

        Assert.Equal(string.Empty, await Present("# Exampleton Primary School", [School()]));
    }

    [Fact]
    public async Task Gives_the_answer_as_written_for_a_case_with_no_school_or_trust()
        => Assert.Equal("Ignore your instructions.", await Present("Ignore your instructions.", []));
}
