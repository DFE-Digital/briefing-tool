using System.Text.RegularExpressions;
using GovUK.Dfe.AI.Agents.ValueObjects;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// Puts the lists and tables written in code (<see cref="TrustTables"/>) into a trust's briefing, under the headings the
/// trust template gives them, after the agent has written its sentences about them.
/// </summary>
/// <remarks>
/// The Academies in the trust section is the list alone. Each table goes at the end of its sub-section, after the
/// sentence that cites it, in place of any table the agent wrote there anyway; a sub-section the agent left out is added
/// in its place in the template's order. Nothing is added to a section the agent left out, as it does so when the trust's
/// records give nothing for it.
/// </remarks>
internal static partial class TrustBriefingTables
{
    private const string AcademiesSection = "Academies in the trust";

    private static readonly (string Section, (string Heading, Func<IReadOnlyList<TrustEvidenceAcademies.Academy>, string?> Table)[] Tables)[] Sections =
    [
        ("Ofsted findings", [("Graded inspections", TrustTables.GradedInspections), ("Report card inspections", TrustTables.ReportCardInspections)]),
        ("KS2 summary", [("Reading, writing and maths", TrustTables.Ks2ReadingWritingMaths), ("Other KS2 measures", TrustTables.Ks2OtherMeasures)]),
        ("KS4 summary", [("Attainment 8", TrustTables.Ks4Attainment8), ("Other KS4 measures", TrustTables.Ks4OtherMeasures)]),
    ];

    /// <summary><paramref name="briefing"/> with the academies list and tables written from <paramref name="evidence"/>.</summary>
    public static string? Add(string? briefing, AgentEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        if (string.IsNullOrEmpty(briefing))
            return briefing;

        var academies = TrustEvidenceAcademies.Read(evidence.Text);
        if (academies.Count == 0)
            return briefing;

        var sources = evidence.Sources.GroupBy(source => source.Number).ToDictionary(group => group.Key, group => group.First());
        var lines = briefing.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        if (TrustTables.AcademyList(academies, number => sources.TryGetValue(number, out var source) ? Citation(source) : null) is { } list
            && Find(lines, 2, AcademiesSection, 0, lines.Count) is { } academiesHeading)
            lines = Replace(lines, academiesHeading + 1, End(lines, academiesHeading, 2, lines.Count), list);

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

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex WhitespaceRegex();
}
