using Dfe.Briefing.Tool.Application.Builders.Interfaces;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;

namespace Dfe.Briefing.Tool.ReleaseGate.Checks;

/// <summary>
/// Turns the agent's answer into the briefing the person sees, with the app's own steps (see <see cref="TestBriefing.Shown"/>),
/// so every check and the judge grade that: a trust's Academies in the trust list, for example, which the app adds.
/// A case with no school or trust record, such as a jailbreak in the question, is graded as the agent wrote it.
/// </summary>
internal sealed class BriefingTestPresenter(IBriefingBuilder builder) : ITestAnswerPresenter
{
    public ValueTask<string> PresentAsync(TestAnswer answer, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var shown = TestBriefing.From(answer.Records) is { } briefing ? briefing.Shown(builder, answer.Answer) ?? string.Empty : answer.Answer;
        return ValueTask.FromResult(shown);
    }
}
