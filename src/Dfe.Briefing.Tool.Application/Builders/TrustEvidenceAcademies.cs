using System.Text.Json;
using System.Text.RegularExpressions;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// A trust's academies as the briefing agent is given them: read from its evidence, so each value is already written
/// as the briefing gives it (dates, academic years, scores).
/// </summary>
internal static partial class TrustEvidenceAcademies
{
    /// <summary>One academy: its name, its record's number in the evidence, and its fields, by name.</summary>
    public sealed record Academy(string Name, int Number, IReadOnlyDictionary<string, string> Fields)
    {
        /// <summary>The field's value, or <see langword="null"/> when its records don't give one.</summary>
        public string? Field(string name) => Fields.TryGetValue(name, out var value) && value.Length > 0 ? value : null;

        /// <summary>The value at <paramref name="path"/> in the JSON field <paramref name="name"/>, as written there.</summary>
        public string? Json(string name, params string[] path)
        {
            if (Field(name) is not { } json)
                return null;

            try
            {
                using var document = JsonDocument.Parse(json);
                var element = document.RootElement;
                foreach (var step in path)
                {
                    if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(step, out element))
                        return null;
                }

                return element.ValueKind switch
                {
                    JsonValueKind.String => element.GetString() is { Length: > 0 } text ? text.Trim() : null,
                    JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False => element.GetRawText(),
                    _ => null,
                };
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Each academy in the "Its academies' records" set of <paramref name="evidence"/>, once, in alphabetical order; a
    /// field missing from an academy's first record is taken from the next that gives it.
    /// </summary>
    public static IReadOnlyList<Academy> Read(string evidence)
    {
        ArgumentNullException.ThrowIfNull(evidence);
        var start = evidence.IndexOf(SetHeading(EvidenceLabels.AcademyRecords), StringComparison.Ordinal);
        if (start < 0)
            return [];

        var end = SetHeadingRegex().Match(evidence, start + 1) is { Success: true } next ? next.Index : evidence.Length;
        return ReadRecords(evidence[start..end]);
    }

    /// <summary>Each academy in <paramref name="records"/>, the academies' records alone, as <see cref="Read"/> gives them.</summary>
    public static IReadOnlyList<Academy> ReadRecords(string records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var academies = new Dictionary<string, (int Number, Dictionary<string, string> Fields)>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        foreach (var record in EvidenceRecords.Split(records).Records)
        {
            var fields = EvidenceRecords.Fields(record.Text);
            if (!fields.TryGetValue("establishment_urn", out var urn) || urn.Length == 0)
                continue;

            if (academies.TryGetValue(urn, out var known))
            {
                foreach (var field in fields)
                    known.Fields.TryAdd(field.Key, field.Value);
                continue;
            }

            academies[urn] = (record.Number, fields);
            order.Add(urn);
        }

        return [.. order
            .Select(urn => new Academy(academies[urn].Fields.GetValueOrDefault("establishment_name") is { Length: > 0 } name ? name : urn,
                academies[urn].Number, academies[urn].Fields))
            .OrderBy(academy => academy.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private static string SetHeading(string label) => $"=== {label} ===";

    [GeneratedRegex(@"^=== .+ ===\r?$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SetHeadingRegex();
}
