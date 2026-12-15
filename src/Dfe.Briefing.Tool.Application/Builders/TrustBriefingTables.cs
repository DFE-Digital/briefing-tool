using System.Text.RegularExpressions;
using GovUK.Dfe.AI.Agents.ValueObjects;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// Puts the lists and tables written in code (<see cref="TrustTables"/>) into a trust's briefing, under the headings the
/// trust template gives them, after the agent has written its sentences about them.
/// </summary>
/// <remarks>
/// The Academies in the trust section is the list alone. When the agent left that heading out, it's added in its place
/// in the template: after Governance, or after the Trust overview when there's no Governance section. Each table goes at the end of its sub-section, after the
/// sentence that cites it, in place of any table the agent wrote there anyway; a sub-section the agent left out is added
/// in its place in the template's order. Nothing is added to any other section the agent left out, as it does so when the trust's
/// records give nothing for it. The template leaves out the KS2 and KS4 summaries when no academy has those results, and
/// Governance when the trust record names no one: whatever the agent wrote under those headings is removed then.
/// </remarks>
internal static partial class TrustBriefingTables
{
    private const string AcademiesSection = "Academies in the trust";
    private const string GovernanceSection = "Governance";
    private const string OverviewSection = "Trust overview";
    private const string Ks2Section = "KS2 summary";
    private const string Ks4Section = "KS4 summary";
    private const string TrustRecordHeading = "=== Trust record ===";

    private static readonly (string Section, (string Heading, Func<IReadOnlyList<TrustEvidenceAcademies.Academy>, string?> Table)[] Tables)[] Sections =
    [
        ("Ofsted findings", [("Graded inspections", TrustTables.GradedInspections), ("Report card inspections", TrustTables.ReportCardInspections)]),
        (Ks2Section, [("Reading, writing and maths", TrustTables.Ks2ReadingWritingMaths), ("Other KS2 measures", TrustTables.Ks2OtherMeasures)]),
        (Ks4Section, [("Attainment 8", TrustTables.Ks4Attainment8), ("Other KS4 measures", TrustTables.Ks4OtherMeasures)]),
    ];

    /// <summary><paramref name="briefing"/> with the academies list and tables written from <paramref name="evidence"/>.</summary>
    public static string? Add(string? briefing, AgentEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (string.IsNullOrEmpty(briefing))
            return briefing;

        var lines = briefing.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        if (NamesNoGovernance(evidence.Text))
            lines = RemoveSection(lines, GovernanceSection);

        var academies = TrustEvidenceAcademies.Read(evidence.Text);
        if (academies.Count == 0)
            return string.Join('\n', lines);

        lines = RemoveSectionsWithoutResults(lines, academies);
        var sources = evidence.Sources.GroupBy(source => source.Number).ToDictionary(group => group.Key, group => group.First());
        if (TrustTables.AcademyList(academies, number => sources.TryGetValue(number, out var source) ? Citation(source) : null) is { } list)
            lines = PutAcademies(lines, list);

        foreach (var (section, tables) in Sections)
        {
            for (var i = 0; i < tables.Length; i++)
            {
                if (tables[i].Table(academies) is not { } table || Find(lines, 2, section, 0, lines.Count) is not { } sectionHeading)
                    continue;

                var sectionEnd = End(lines, sectionHeading, 2, lines.Count);
                if (Find(lines, 3, tables[i].Heading, sectionHeading + 1, sectionEnd) is { } heading)
                {
                    lines = PutTable(lines, heading, End(lines, heading, 3, sectionEnd), table);
                    continue;
                }

                // Before the next of its sub-sections the agent wrote, or at the end of the section.
                var before = tables.Skip(i + 1)
                    .Select(next => Find(lines, 3, next.Heading, sectionHeading + 1, sectionEnd))
                    .FirstOrDefault(index => index is not null) ?? sectionEnd;
                lines = Insert(lines, before, $"### {tables[i].Heading}\n\n{table}");
            }
        }

        return string.Join('\n', lines);
    }

    // Under its heading, in place of what the agent wrote there; when the agent left the heading out, added after
    // Governance, or after the Trust overview when there's no Governance section.
    private static List<string> PutAcademies(List<string> lines, string list)
    {
        if (Find(lines, 2, AcademiesSection, 0, lines.Count) is { } heading)
            return Replace(lines, heading + 1, End(lines, heading, 2, lines.Count), list);

        return (Find(lines, 2, GovernanceSection, 0, lines.Count) ?? Find(lines, 2, OverviewSection, 0, lines.Count)) is { } previous
            ? Insert(lines, End(lines, previous, 2, lines.Count), $"## {AcademiesSection}\n\n{list}")
            : lines;
    }

    // The KS2 and KS4 summaries when none of their tables has a row: no academy has those results.
    private static List<string> RemoveSectionsWithoutResults(List<string> lines, IReadOnlyList<TrustEvidenceAcademies.Academy> academies)
    {
        foreach (var (section, tables) in Sections.Where(entry => entry.Section is Ks2Section or Ks4Section))
        {
            if (tables.All(table => table.Table(academies) is null))
                lines = RemoveSection(lines, section);
        }

        return lines;
    }

    // The section from its heading to the next heading at its level or above.
    private static List<string> RemoveSection(List<string> lines, string section)
    {
        if (Find(lines, 2, section, 0, lines.Count) is not { } heading)
            return lines;

        return [.. lines.Take(heading), .. lines.Skip(End(lines, heading, 2, lines.Count))];
    }

    // True when the evidence has the trust record and it names no governance.
    private static bool NamesNoGovernance(string evidence)
    {
        var start = evidence.IndexOf(TrustRecordHeading, StringComparison.Ordinal);
        if (start < 0)
            return false;

        var next = evidence.IndexOf("\n=== ", start + TrustRecordHeading.Length, StringComparison.Ordinal);
        var record = next < 0 ? evidence[start..] : evidence[start..next];
        return !GovernanceRegex().IsMatch(record);
    }

    // A record cited as the agent's citations are shown once the library has rendered them: its name in brackets, linked
    // to its address when it has one.
    private static string Citation(EvidenceSource source)
        => source.Link is null ? $"[{source.Name}]" : $"[<a href=\"{source.Link}\">{source.Name}</a>]";

    // The table goes after the sub-section's own text, in place of any table there.
    private static List<string> PutTable(List<string> lines, int heading, int end, string table)
    {
        var body = lines.Skip(heading + 1).Take(end - heading - 1).Where(line => !line.TrimStart().StartsWith('|')).ToList();
        while (body.Count > 0 && body[^1].Trim().Length == 0)
            body.RemoveAt(body.Count - 1);

        var text = string.Join('\n', body).Trim('\n');
        return Replace(lines, heading + 1, end, text.Length == 0 ? table : $"{text}\n\n{table}");
    }

    private static List<string> Insert(List<string> lines, int index, string text)
        => [.. lines.Take(index), .. index > 0 && lines[index - 1].Trim().Length > 0 ? [""] : Array.Empty<string>(), .. Block(text), .. lines.Skip(index)];

    private static List<string> Replace(List<string> lines, int start, int end, string text)
        => [.. lines.Take(start), "", .. Block(text), .. lines.Skip(end)];

    private static IEnumerable<string> Block(string text) => [.. text.Split('\n'), ""];

    // The line of the heading at that level with that title, between start and end.
    private static int? Find(List<string> lines, int level, string title, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (Heading(lines[i]) is { } heading && heading.Level == level && string.Equals(heading.Title, title, StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return null;
    }

    // Where the heading's section ends: the next heading at its level or above, or the end.
    private static int End(List<string> lines, int heading, int level, int end)
    {
        for (var i = heading + 1; i < end; i++)
        {
            if (Heading(lines[i]) is { } next && next.Level <= level)
                return i;
        }

        return end;
    }

    private static (int Level, string Title)? Heading(string line)
        => HeadingRegex().Match(line) is { Success: true } match
            ? (match.Groups["hashes"].Value.Length, WhitespaceRegex().Replace(match.Groups["title"].Value, " "))
            : null;

    // "## Title", or "##Title" (the presenter puts the space back later).
    [GeneratedRegex(@"^(?<hashes>#{1,6})[ \t]*(?<title>[^#\r\n]*?)[ \t#]*\r?$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeadingRegex();

    // A trust_governance line with something in it: not empty, "{}" or null.
    [GeneratedRegex(@"^trust_governance:[ \t]*(?!\{[ \t]*\}|null\b|\r?$)\S", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex GovernanceRegex();

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WhitespaceRegex();
}
