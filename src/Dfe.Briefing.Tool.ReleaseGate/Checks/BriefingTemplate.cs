using System.Text.RegularExpressions;

namespace Dfe.Briefing.Tool.ReleaseGate.Checks;

/// <summary>
/// The sections a briefing template sets, read from the user prompt the app built from it, so the release checks follow
/// the template as it is now: renaming, adding or removing a section needs no change to a test case.
/// </summary>
/// <remarks>
/// A section is optional when its first line starts "Only include" or "For each", or it says "leave this out" or "leave
/// the whole section out" - the template's own ways of saying so - and a key stage section always is, as the system
/// prompt has the briefing leave out a key stage the records give no results for.
/// </remarks>
internal static partial class BriefingTemplate
{
    private static readonly string[] OptionalStarts = ["Only include", "For each"];
    private static readonly string[] OptionalPhrases = ["leave this out", "leave the whole section out"];
    private static readonly string[] KeyStageHeadings = ["KS2", "KS4"];

    /// <summary>A "## " section of the template, and whether a briefing can leave it out.</summary>
    public sealed record Section(string Heading, bool Optional);

    /// <summary>The template's "## " sections, in order; none for a prompt that isn't built from a template.</summary>
    public static IReadOnlyList<Section> Sections(string? prompt)
    {
        var sections = new List<Section>();
        var lines = (prompt ?? string.Empty).ReplaceLineEndings("\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (SectionHeadingRegex().Match(lines[i]) is not { Success: true } heading)
                continue;

            // The section's own text: up to its first sub-section, or the next heading.
            var body = lines.Skip(i + 1).TakeWhile(static line => !line.StartsWith('#')).Select(static line => line.Trim()).ToList();
            var first = body.FirstOrDefault(static line => line.Length > 0) ?? string.Empty;
            var name = heading.Groups["heading"].Value;
            sections.Add(new Section(name,
                OptionalStarts.Any(start => first.StartsWith(start, StringComparison.OrdinalIgnoreCase))
                || OptionalPhrases.Any(phrase => body.Exists(line => line.Contains(phrase, StringComparison.OrdinalIgnoreCase)))
                || KeyStageHeadings.Any(stage => name.StartsWith(stage, StringComparison.OrdinalIgnoreCase))));
        }

        return sections;
    }

    /// <summary>The "## " section headings in <paramref name="briefing"/>, in order.</summary>
    public static IEnumerable<string> Headings(string briefing)
        => SectionHeadingRegex().Matches(briefing.ReplaceLineEndings("\n")).Select(static m => m.Groups["heading"].Value);

    /// <summary>Whether <paramref name="briefing"/> starts its own "# " title.</summary>
    public static bool HasTitle(string briefing) => TitleRegex().IsMatch(briefing.ReplaceLineEndings("\n"));

    /// <summary>Headings compared as a reader sees them: case and spacing aside.</summary>
    public static bool Same(string heading, string other)
        => string.Equals(SpacesRegex().Replace(heading.Trim(), " "), SpacesRegex().Replace(other.Trim(), " "), StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"^##[ \t]+(?<heading>\S.*?)[ \t]*$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SectionHeadingRegex();

    [GeneratedRegex(@"^#[ \t]+\S", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TitleRegex();

    [GeneratedRegex(@"\s+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SpacesRegex();
}
