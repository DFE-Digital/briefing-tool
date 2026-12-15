using Dfe.Briefing.Tool.ReleaseGate.Checks;
using GovUK.Dfe.AI.Agents.Builders;
using Microsoft.Extensions.DependencyInjection;

namespace Dfe.Briefing.Tool.ReleaseGate.Extensions;

/// <summary>Brief Buddy's rubric quality gate: the library's, with the app's own checks, prompt builder and presenter.</summary>
internal static class RubricQualityGateExtension
{
    /// <summary>
    /// Adds the library's quality gate, which grades each test case's briefing on its rubrics, with Brief Buddy's own
    /// checks (named in <c>TestCases/briefing-agent/rubrics.json</c>), the app's own prompt and evidence, and the briefing
    /// graded as the person sees it.
    /// </summary>
    public static AgentsBuilder AddRubricQualityGate(this AgentsBuilder agents)
        => agents.AddQualityGate(gate => gate
            .AddCheck<TemplateSectionsCheck>()
            .AddCheck<AsShownCheck>()
            .BuildPromptWith<BriefingTestPromptBuilder>()
            .PresentAnswerWith<BriefingTestPresenter>());
}
