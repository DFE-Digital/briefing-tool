using System.Text.RegularExpressions;
using Dfe.Briefing.Tool.Domain.Constants;
using GovUK.Dfe.AI.Agents.ValueObjects;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// Adds a link to the trust's overview in RECAST to a trust's briefing, at the end of the Live cases in its RECAST cases
/// section, when the agent wrote at least one live case.
/// </summary>
/// <remarks>
/// The address comes from the trust's RECAST records, not the agent: the search takes a record's first full web address
/// (its <c>trust_overview_URL</c>) out of its text as its link, so the agent never sees it, and the agent is told never
/// to write a link. Whether a case is live is the agent's to say, so nothing is added when it wrote that there are no
/// live RECAST cases. The link is Markdown, as HTML ("&lt;/a&gt;") is what the release gate bans the agent from writing;
/// the page keeps a link with this text where it is rather than collecting it into the References like a citation
/// (see <see cref="BriefingLinks"/>), so the briefing and its Word download both show it.
/// </remarks>
internal static partial class RecastTrustOverviewLink
{
    /// <summary><paramref name="briefing"/> with the RECAST Trust overview link, when it has a live RECAST case.</summary>
    /// <param name="briefing">The trust's briefing, as shown.</param>
    /// <param name="recastConcerns">The trust's RECAST records, whose link is the trust's overview in RECAST.</param>
    /// <returns>The briefing with the link, or as it is when there's no live case, no RECAST section or no web address.</returns>
    public static string? Add(string? briefing, ContextResult recastConcerns)
    {
        ArgumentNullException.ThrowIfNull(recastConcerns);
        if (string.IsNullOrEmpty(briefing) || Address(recastConcerns) is not { } address)
            return briefing;

        var lines = briefing.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').ToList();
        if (Find(lines, RecastSectionRegex(), 0, lines.Count) is not { } section)
            return briefing;

        var sectionEnd = End(lines, section, 2);
        if (lines.Skip(section + 1).Take(sectionEnd - section - 1).Any(line => NoLiveCasesRegex().IsMatch(line)))
            return briefing;

        // After the Live cases, before the next sub-section; with no Live cases heading, after the section's own text.
        var after = Find(lines, LiveCasesRegex(), section + 1, sectionEnd) ?? section;
        // Brackets are escaped, as one would end the Markdown link's address.
        var link = $"[{BriefingLinks.RecastTrustOverview}]({address.AbsoluteUri.Replace("(", "%28", StringComparison.Ordinal).Replace(")", "%29", StringComparison.Ordinal)})";
        return string.Join('\n', Insert(lines, after, End(lines, after, 3), link));
    }

    // The first link in the trust's RECAST records that is a full web address.
    private static Uri? Address(ContextResult recastConcerns)
        => recastConcerns.HasEvidence
            ? recastConcerns.Sources.Select(source => source.Link).FirstOrDefault(IsWebAddress)
            : null;

    private static bool IsWebAddress(Uri? link)
        => link is { IsAbsoluteUri: true } && (link.Scheme == Uri.UriSchemeHttps || link.Scheme == Uri.UriSchemeHttp);

    // The link on a line of its own at the end of the text under the heading, a blank line either side.
    private static List<string> Insert(List<string> lines, int heading, int end, string link)
    {
        var last = end;
        while (last > heading + 1 && lines[last - 1].Trim().Length == 0)
            last--;

        List<string> rest = [.. lines.Skip(end)];
        List<string> following = rest.Count > 0 ? [string.Empty, .. rest] : [];
        return [.. lines.Take(last), string.Empty, link, .. following];
    }

    private static int? Find(List<string> lines, Regex heading, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (heading.IsMatch(lines[i]))
                return i;
        }

        return null;
    }

    // The line after the heading's text: the next heading at its level or above, or the end of the briefing.
    private static int End(List<string> lines, int heading, int level)
    {
        for (var i = heading + 1; i < lines.Count; i++)
        {
            var hashes = HeadingRegex().Match(lines[i]);
            if (hashes.Success && hashes.Groups[1].Length <= level)
                return i;
        }

        return lines.Count;
    }

    [GeneratedRegex(@"^(#{1,6})[ \t]", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^##[ \t]+RECAST\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RecastSectionRegex();

    [GeneratedRegex(@"^###[ \t]+Live cases\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex LiveCasesRegex();

    [GeneratedRegex(@"\bno live RECAST cases\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex NoLiveCasesRegex();
}
