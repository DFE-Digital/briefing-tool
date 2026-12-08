using System.Text.RegularExpressions;
using GovUK.Dfe.AI.Agents.ValueObjects;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// A trust's evidence as the briefing agent is given it: each academy's record without its full inspection history,
/// which the agent never uses - the trust template has it take each academy's latest inspection from the Latest Ofsted
/// inspections set. The history is most of a large trust's evidence, so taking it out keeps the evidence within what the
/// model accepts. The tables, counts and order are still worked out in code from the full evidence.
/// </summary>
internal static partial class AgentTrustEvidence
{
    /// <summary><paramref name="evidence"/> without the academies' inspection histories; every record keeps its number.</summary>
    public static AgentEvidence Trim(AgentEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);

        var start = evidence.Text.IndexOf($"=== {EvidenceLabels.AcademyRecords} ===", StringComparison.Ordinal);
        if (start < 0)
            return evidence;

        var end = SetHeadingRegex().Match(evidence.Text, start + 1) is { Success: true } next ? next.Index : evidence.Text.Length;
        var academies = evidence.Text[start..end];
        var trimmed = InspectionHistoryRegex().Replace(academies, string.Empty);
        return trimmed.Length == academies.Length
            ? evidence
            : new AgentEvidence(string.Concat(evidence.Text.AsSpan(0, start), trimmed, evidence.Text.AsSpan(end)), evidence.Sources);
    }

    [GeneratedRegex(@"^=== .+ ===\r?$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SetHeadingRegex();

    // The whole field line, with its line break, so taking it out leaves no gap.
    [GeneratedRegex(@"^ofsted_all_inspections:[^\r\n]*(?:\r?\n|$)", RegexOptions.Multiline, matchTimeoutMilliseconds: 5000)]
    private static partial Regex InspectionHistoryRegex();
}
