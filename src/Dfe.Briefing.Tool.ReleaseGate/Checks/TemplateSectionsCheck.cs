using Dfe.Briefing.Tool.ReleaseGate.Constants;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;

namespace Dfe.Briefing.Tool.ReleaseGate.Checks;

/// <summary>
/// The briefing has a title and every section its template sets, and no section the template doesn't set, read from the
/// prompt the agent was given (see <see cref="BriefingTemplate"/>), so it follows the template as it changes.
/// </summary>
/// <remarks>
/// The answer it gets is the briefing as the person sees it (see <see cref="BriefingTestPresenter"/>), so a section the
/// app adds itself, such as a trust's Academies in the trust list, counts.
/// </remarks>
internal sealed class TemplateSectionsCheck : IAnswerCheck
{
    public string Name => BriefingCheckNames.TemplateSections;

    public IReadOnlyList<string>? Check(AnswerCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var sections = BriefingTemplate.Sections(context.Prompt);
        if (sections.Count == 0)
            return null;

        var briefing = context.Answer;
        var headings = BriefingTemplate.Headings(briefing).ToList();
        var problems = new List<string>();
        if (!BriefingTemplate.HasTitle(briefing))
            problems.Add("Has no # title");

        problems.AddRange(headings.Where(heading => !sections.Any(section => BriefingTemplate.Same(section.Heading, heading)))
            .Select(heading => $"Adds a section the template doesn't set: ## {heading}"));
        problems.AddRange(sections.Where(section => !section.Optional && !headings.Exists(heading => BriefingTemplate.Same(section.Heading, heading)))
            .Select(section => $"Leaves out the template's section: ## {section.Heading}"));
        return problems;
    }
}
