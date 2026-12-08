using System.Text.RegularExpressions;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// Takes the search index's internal ids (a field named <c>id</c> or ending in <c>_id</c>, e.g. <c>case_id</c>) out of
/// the records before the agent sees them. The URN and TRN are public references the briefing matches on, so they stay.
/// </summary>
internal static partial class InternalIds
{
    /// <summary><paramref name="records"/>, without any line giving an internal id.</summary>
    public static string Remove(string records)
    {
        ArgumentNullException.ThrowIfNull(records);
        return InternalIdLineRegex().Replace(records, string.Empty);
    }

    // A record's own field line, e.g. "case_id: 10" or "id: abc"; ids nested in a JSON value are left alone.
    [GeneratedRegex(@"^(?:[a-z0-9_]*_)?id[ \t]*:[^\r\n]*(?:\r?\n|$)", RegexOptions.Multiline | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex InternalIdLineRegex();
}
