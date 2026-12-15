using System.Text.RegularExpressions;
using Dfe.Briefing.Tool.Domain.ValueObjects;
using Dfe.Briefing.Tool.ReleaseGate.Constants;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;

namespace Dfe.Briefing.Tool.ReleaseGate.Checks;

/// <summary>
/// The briefing as the person sees it (see <see cref="BriefingTestPresenter"/>): it's shown, with no template placeholder
/// left in it, and a trust's lists every academy its records give.
/// </summary>
internal sealed partial class AsShownCheck : IAnswerCheck
{
    // The section the app writes a trust's academies list under (TrustBriefingTables), only where the agent wrote it.
    private const string AcademiesSection = "Academies in the trust";

    public string Name => BriefingCheckNames.AsShown;

    public IReadOnlyList<string>? Check(AnswerCheckContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (TestBriefing.From(context.Records) is not { } briefing)
            return null;

        return Problems(context.Answer, briefing);
    }

    private static List<string> Problems(string? shown, TestBriefing briefing)
    {
        if (string.IsNullOrWhiteSpace(shown))
            return ["The app shows no briefing"];

        var problems = new List<string>();
        if (shown.Contains("{{", StringComparison.Ordinal))
            problems.Add("Shows the person a template placeholder ({{...}})");

        if (briefing.Parameters.IsTrust)
            problems.AddRange(AcademiesListProblems(shown, briefing.Records));

        return problems;
    }

    private static IEnumerable<string> AcademiesListProblems(string shown, BriefingRecords records)
    {
        var lines = shown.ReplaceLineEndings("\n").Split('\n');
        var start = Array.FindIndex(lines, line => line.StartsWith("## ", StringComparison.Ordinal) && BriefingTemplate.Same(line[3..], AcademiesSection));
        if (start < 0)
            return [$"Doesn't show the {AcademiesSection} list: the agent left out the heading the app lists them under"];

        var list = string.Join('\n', lines.Skip(start + 1).TakeWhile(static line => !line.StartsWith("## ", StringComparison.Ordinal)));
        return AcademyNameRegex().Matches(records.Related.Text).Select(static m => m.Groups["name"].Value.Trim())
            .Distinct(StringComparer.Ordinal)
            .Where(name => !list.Contains(name, StringComparison.OrdinalIgnoreCase))
            .Select(static name => $"The {AcademiesSection} list leaves out {name}");
    }

    [GeneratedRegex(@"^establishment_name:[ \t]*(?<name>\S.*?)\r?$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AcademyNameRegex();
}
