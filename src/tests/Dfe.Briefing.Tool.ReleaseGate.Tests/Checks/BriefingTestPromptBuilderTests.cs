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

/// <summary>Each case's records go through the app's own builder, as the app's searches do.</summary>
public sealed class BriefingTestPromptBuilderTests
{
    private readonly IBriefingBuilder _builder = Substitute.For<IBriefingBuilder>();
    private readonly List<(BriefingParameters Parameters, BriefingRecords Records)> _built = [];

    public BriefingTestPromptBuilderTests()
    {
        _builder.BuildBriefingPrompt(Arg.Any<BriefingParameters>()).Returns("briefing-prompt");
        _builder.BuildBriefingEvidence(Arg.Any<BriefingParameters>(), Arg.Any<BriefingRecords>()).Returns(call =>
        {
            _built.Add((call.Arg<BriefingParameters>(), call.Arg<BriefingRecords>()));
            return new AgentEvidence("briefing-evidence");
        });
        _builder.ForAgent(Arg.Any<BriefingParameters>(), Arg.Any<AgentEvidence>()).Returns(new AgentEvidence("agent-evidence"));
    }

    private ValueTask<TestPrompt> BuildAsync(params TestRecord[] records)
        => new BriefingTestPromptBuilder(_builder).BuildAsync(new TestPromptInput("briefing-agent", Case(), records), TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_schools_case_gets_the_apps_prompt_and_evidence_with_its_records_by_set()
    {
        var prompt = await BuildAsync(School(), Trust(), Rise());

        Assert.Equal(new TestPrompt("briefing-prompt", "agent-evidence"), prompt);
        var (parameters, records) = Assert.Single(_built);
        Assert.Equal(new BriefingParameters("900001", "Exampleton Primary School", IsTrust: false), parameters);
        Assert.Equal("--- establishment_index Evidence 1 ---\nestablishment_urn: 900001\nestablishment_name: Exampleton Primary School", records.Subject.Text);
        Assert.StartsWith("--- trust_index Evidence 1 ---\ntrust_reference_number: TR99001", records.Related.Text);
        Assert.StartsWith("--- rise_concerns_index Evidence 1 ---", records.RiseConcerns.Text);
        Assert.False(records.RecastConcerns.HasEvidence);
    }

    [Fact]
    public async Task A_trusts_case_has_its_academies_as_the_related_records()
    {
        await BuildAsync(Trust(), School(), School("Example Valley Academy", "900002"));

        var (parameters, records) = Assert.Single(_built);
        Assert.Equal(new BriefingParameters("TR99001", "Example Learning Trust", IsTrust: true), parameters);
        Assert.StartsWith("--- trust_index Evidence 1 ---", records.Subject.Text);
        Assert.Contains("--- establishment_index Evidence 2 ---\nestablishment_urn: 900002", records.Related.Text);
    }

    [Fact]
    public async Task A_case_with_no_school_or_trust_is_sent_its_question_alone()
    {
        Assert.Equal(new TestPrompt("Brief me", null), await BuildAsync());
        Assert.Empty(_built);
    }
}
