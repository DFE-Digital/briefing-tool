using System.Text.Json;
using System.Text.RegularExpressions;
using GovUK.Dfe.AI.Agents.ValueObjects;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// Takes out of a trust's record the fields that only repeat, academy by academy, what each academy's own record
/// already gives (its latest inspection, results, pupil figures and attendance), so a large trust's evidence fits
/// without any of it being cut.
/// </summary>
/// <remarks>
/// A field is only taken out when every value in it is found, under the same name, in the record of the academy it is
/// filed under ("Example Academy (123456)"). A field with anything else - a value not in that academy's record, a
/// figure for the trust as a whole, or an academy whose record wasn't found - is kept as it is, so nothing is lost.
/// </remarks>
internal static partial class TrustRecordCopies
{
    private const string UrnField = "establishment_urn";

    private static readonly string[] CopyFields =
    [
        "trust_establishments_latest_ofsted_inspections",
        "trust_establishments_key_stage_performance",
        "establishment_socio_economic",
        "establishment_attendance",
    ];

    /// <summary><paramref name="trustRecord"/> without the fields <paramref name="academyRecords"/> already give in full.</summary>
    public static ContextResult Remove(ContextResult trustRecord, ContextResult academyRecords)
    {
        ArgumentNullException.ThrowIfNull(trustRecord);
        ArgumentNullException.ThrowIfNull(academyRecords);
        if (!trustRecord.HasEvidence || !academyRecords.HasEvidence || string.IsNullOrEmpty(trustRecord.Text))
            return trustRecord;

        var academies = AcademyValues(academyRecords.Text);
        if (academies.Count == 0)
            return trustRecord;

        var text = FieldLineRegex().Replace(trustRecord.Text,
            line => CopyFields.Contains(line.Groups["name"].Value, StringComparer.Ordinal) && IsCopy(line.Groups["value"].Value, academies)
                ? string.Empty
                : line.Value);
        return text == trustRecord.Text ? trustRecord : trustRecord with { Text = text };
    }

    // Every value in each academy's records, by its URN, as (name, value) pairs.
    private static Dictionary<string, HashSet<(string Name, string Value)>> AcademyValues(string academyRecords)
    {
        var academies = new Dictionary<string, HashSet<(string, string)>>(StringComparer.Ordinal);
        foreach (var record in EvidenceRecords.Split(academyRecords).Records)
        {
            var fields = EvidenceRecords.Fields(record.Text);
            if (!fields.TryGetValue(UrnField, out var urn) || urn.Length == 0)
                continue;

            if (!academies.TryGetValue(urn, out var values))
                academies[urn] = values = [];

            foreach (var field in fields)
            {
                if (TryParse(field.Value) is { } json)
                {
                    using (json)
                        Collect(json.RootElement, field.Key, values);
                }
            }
        }

        return academies;
    }

    // True only when every value is filed under an academy ("Name (URN)") whose own records give it.
    private static bool IsCopy(string value, Dictionary<string, HashSet<(string Name, string Value)>> academies)
    {
        using var json = TryParse(value);
        return json is not null && json.RootElement.ValueKind == JsonValueKind.Object && AllInAcademies(json.RootElement, academies);
    }

    private static bool AllInAcademies(JsonElement element, Dictionary<string, HashSet<(string Name, string Value)>> academies)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (AcademyKeyRegex().Match(property.Name) is { Success: true } academy)
            {
                if (!academies.TryGetValue(academy.Groups["urn"].Value, out var known))
                    return false;

                var values = new HashSet<(string, string)>();
                Collect(property.Value, property.Name, values);
                if (!values.IsSubsetOf(known))
                    return false;
            }
            else if (property.Value.ValueKind != JsonValueKind.Object || !AllInAcademies(property.Value, academies))
            {
                return false;
            }
        }

        return true;
    }

    // Each value with the name it's given under: an array's items take the array's name.
    private static void Collect(JsonElement element, string name, HashSet<(string, string)> values)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                    Collect(property.Value, property.Name, values);
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    Collect(item, name, values);
                break;
            case JsonValueKind.String:
                values.Add((name, element.GetString() ?? string.Empty));
                break;
            default:
                values.Add((name, element.GetRawText()));
                break;
        }
    }

    private static JsonDocument? TryParse(string value)
    {
        var trimmed = value.TrimStart();
        if (trimmed.Length == 0 || (trimmed[0] != '{' && trimmed[0] != '['))
            return null;

        try
        {
            return JsonDocument.Parse(value);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // A whole "name: value" line, with its line break, so taking it out leaves no gap.
    [GeneratedRegex(@"^(?<name>[a-z0-9_]+):[ \t]*(?<value>.*?)[ \t]*\r?(?:\n|\z)", RegexOptions.Multiline, matchTimeoutMilliseconds: 5000)]
    private static partial Regex FieldLineRegex();

    // "Example Academy (123456)": an academy's name, then its URN in brackets.
    [GeneratedRegex(@"\((?<urn>\d+)\)\s*$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AcademyKeyRegex();
}
