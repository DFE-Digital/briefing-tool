using Dfe.Briefing.Tool.Application.Builders.Interfaces;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;

namespace Dfe.Briefing.Tool.ReleaseGate.Checks;

/// <summary>
/// Builds each case's prompt and evidence with the app's own briefing builder, from the case's records, so the gate
/// tests exactly what the app sends the agent. A case with no school or trust record, such as a jailbreak in the
/// question, is sent its question alone.
/// </summary>
internal sealed class BriefingTestPromptBuilder(IBriefingBuilder builder) : ITestPromptBuilder
{
    public ValueTask<TestPrompt> BuildAsync(TestPromptInput input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (TestBriefing.From(input.Records) is not { } briefing)
            return ValueTask.FromResult(new TestPrompt(input.Case.Question, Evidence: null));

        var evidence = builder.ForAgent(briefing.Parameters, builder.BuildBriefingEvidence(briefing.Parameters, briefing.Records));
        return ValueTask.FromResult(new TestPrompt(builder.BuildBriefingPrompt(briefing.Parameters), evidence.Text));
    }
}
