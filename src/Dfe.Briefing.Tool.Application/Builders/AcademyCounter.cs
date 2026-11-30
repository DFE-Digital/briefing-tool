using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dfe.Briefing.Tool.Application.Helpers;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// Provides operations that aggregate academy records into trust-level counts by phase, latest Ofsted inspection
/// outcome, report card area grades, and local authority.
/// </summary>
/// <remarks>Academies are counted once per trust by grouping records by URN; a record with only a name joins the
/// academy another record gives that name with its URN. The latest inspection is taken per academy, reconciling
/// records that share its date; report card grades are handled separately from overall grades, and missing or invalid
/// data is normalized to standard fallback outcomes.</remarks>
internal static partial class AcademyCounter
{
    public const string NotAvailable = "Not available";
    public const string NotJudged = "Not judged";
    public const string ReportCard = "Report card";

    // Graded inspections (before September 2024), most serious first.
    private static readonly string[] OverallGrades = ["Inadequate", "Requires improvement", "Good", "Outstanding"];

    // Report card grades (from November 2025), given to each area, lowest first.
    private static readonly string[] ReportCardGradeNames = ["Urgent improvement", "Needs attention", "Expected standard", "Strong standard", "Exceptional"];

    // After the overall grades (and any other wording the records use for one) come the outcomes that aren't one.
    private static readonly string[] NotOverallGrades = [ReportCard, NotJudged, NotAvailable];
    private static readonly string[] NtiStages = ["NTI", "NTI warning letter", "NTI under consideration", "No NTI"];
    private static readonly string[] NoOverallGrade = ["No Judgement", NotJudged];
    private const string InspectionsField = "ofsted_all_inspections";
    private const string InspectionDetailsName = "inspection_details";
    private const string OfstedSystemName = "ofsted_system";
    private const string ReportCardSystem = "report_cards";

    /// <summary>
    /// Counts the academies in a trust's academies' records, each academy once however many records it has, with the
    /// trust's Rise and Recast concerns.
    /// </summary>
    /// <param name="academyRecords">The academies' records, as the search gives them.</param>
    /// <param name="riseConcerns">The academies' Rise concerns, as the agent is given them, or <see langword="null"/> when there are none.</param>
    /// <param name="recastConcerns">The trust's Recast concerns, as the agent is given them, or <see langword="null"/> when there are none.</param>
    /// <returns>The counts, one per line, or <see langword="null"/> when the records hold no academy.</returns>
    public static string? Count(string? academyRecords, string? riseConcerns = null, string? recastConcerns = null)
    {
        var academies = ReadAcademies(academyRecords);
        if (academies.Count == 0)
            return null;

        var text = new StringBuilder();
        text.Append(CultureInfo.InvariantCulture, $"academies_counted: {academies.Count}\n");
        text.Append("by_phase: ").Append(Tally(academies.Select(academy => academy.Phase), ByCountThenName)).Append('\n');
        if (academies.TrueForAll(static academy => academy.InspectionsReadable))
            AppendInspectionCounts(text, academies);

        text.Append("by_local_authority: ").Append(Tally(academies.Select(academy => academy.LocalAuthority), ByCountThenName));
        AppendRiseCounts(text, riseConcerns);
        AppendRecastCounts(text, recastConcerns);
        return text.ToString();
    }

    // Each academy once, however many Rise support projects it has.
    private static void AppendRiseCounts(StringBuilder text, string? riseConcerns)
    {
        var urns = ReadConcernRecords(riseConcerns)
            .Select(fields => FieldValue(fields, "establishment_urn"))
            .OfType<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();
        if (urns > 0)
            text.Append(CultureInfo.InvariantCulture, $"\nacademies_with_rise_support: {urns}");
    }

    // Each case once, however many records it has, each field from the first record that gives it.
    private static void AppendRecastCounts(StringBuilder text, string? recastConcerns)
    {
        var cases = ReadConcernRecords(recastConcerns)
            .Select((fields, index) => (Key: FieldValue(fields, "case_id") ?? $"#{index}", Fields: fields))
            .GroupBy(record => record.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => (Func<string, string?>)(name => group.Select(record => FieldValue(record.Fields, name)).OfType<string>().FirstOrDefault()))
            .ToList();
        if (cases.Count == 0)
            return;

        text.Append(CultureInfo.InvariantCulture, $"\nrecast_cases: {cases.Count}");
        text.Append("\nrecast_cases_by_risk_rating: ").Append(Tally(cases.Select(field => field("case_risk_rating") ?? NotAvailable), ByCountThenName));
        text.Append("\nrecast_cases_by_concerns_type: ").Append(Tally(cases.Select(field => field("case_concerns_type") ?? NotAvailable), ByCountThenName));
        text.Append("\nrecast_nti_stage: ").Append(Tally(cases.Select(NtiStage), ByNtiStage));
    } 

    // The furthest a case has gone towards a notice to improve.
    private static string NtiStage(Func<string, string?> field)
        => (IsYes(field("nti_live")), IsYes(field("nti_warning_letter_live")), IsYes(field("nti_under_consideration"))) switch
        {
            (true, _, _) => NtiStages[0],
            (_, true, _) => NtiStages[1],
            (_, _, true) => NtiStages[2],
            _ => NtiStages[3],
        };

    private static bool IsYes(string? value)
        => value is not null && (value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || value.Equals("y", StringComparison.OrdinalIgnoreCase)
            || value == "1");

    private static IEnumerable<(string Value, int Count)> ByNtiStage(IEnumerable<(string Value, int Count)> counts)
        => counts.OrderBy(count => IndexOf(NtiStages, count.Value));

    private static List<Dictionary<string, string>> ReadConcernRecords(string? concerns)
        => string.IsNullOrWhiteSpace(concerns)
            ? []
            : [.. RecordStartRegex().Split(concerns).Select(ReadFields).Where(static fields => fields.Count > 0)];

    /// <summary>
    /// Appends inspection counts for the given academies to the provided text builder.
    /// </summary>
    /// <param name="text">The text builder to which the inspection counts will be appended.</param>
    /// <param name="academies">The list of academies for which inspection counts are to be appended.</param>
    private static void AppendInspectionCounts(StringBuilder text, List<Academy> academies)
    {
        text.Append("by_latest_ofsted_inspection: ")
            .Append(Tally(academies.Select(academy => academy.LatestInspection.Outcome), ByOverallSeverity)).Append('\n');

        // An academy is counted once under each grade its latest report card gives any of its areas.
        var reportCardGrades = academies.SelectMany(academy => academy.LatestInspection.ReportCardGrades.Distinct(StringComparer.OrdinalIgnoreCase)).ToList();
        if (reportCardGrades.Count > 0)
            text.Append("report_card_academies_with_an_area_graded: ").Append(Tally(reportCardGrades, ByReportCardGrade)).Append('\n');
    }

    // Name, Ks2Result, Ks4Score and the attendance fields are for the section orders (see AcademyCounter.Order.cs).
    private sealed record Academy(string Phase, LatestInspection LatestInspection, string LocalAuthority)
    {
        public string Name { get; init; } = NotAvailable;
        public string Key { get; init; } = string.Empty;   // its URN, or its name where its records give none
        public bool InspectionsReadable { get; init; } = true;
        public string? Ks2Result { get; init; }
        public string? Ks4Score { get; init; }
        public string? Attendance { get; init; }
        public string? AttendanceLatest { get; init; }
        public string? AttendanceHistoric { get; init; }
    }

    // Outcome is an overall grade, "Report card", "Not judged" or "Not available"; ReportCardGrades are a report
    // card's area grades.
    private sealed record LatestInspection(string Outcome, IReadOnlyList<string> ReportCardGrades);

    private sealed class AcademyFields
    {
        public NewestValue Phase { get; set; }
        public NewestValue LocalAuthority { get; set; }
        public NewestValue Name { get; set; }
        public NewestValue Ks2 { get; set; }
        public NewestValue Ks4 { get; set; }
        public NewestValue Attendance { get; set; }
        public NewestValue AttendanceLatest { get; set; }
        public NewestValue AttendanceHistoric { get; set; }
        public List<Inspection> Inspections { get; } = [];
        public bool InspectionsUnreadable { get; set; }
    }

    /// <summary>
    /// A field's value from the newest record that provides it, along with the record's last changed date.
    /// </summary>
    /// <param name="Value">The value of the field from the newest record that provides it.</param>
    /// <param name="Date">The last changed date of the record that provides the value.</param>
    private readonly record struct NewestValue(string? Value, DateOnly Date)
    {
        public NewestValue Offer(string? value, DateOnly date)
            => value is not null && (Value is null || date > Date) ? new NewestValue(value, date) : this;
    }

    private sealed record Inspection(DateOnly Date, string? OverallEffectiveness, IReadOnlyList<string> ReportCardGrades, bool IsReportCard);

    /// <summary>
    /// Reads academy records and returns a list of Academy objects, taking each field from the newest record that provides it and collecting all inspections.
    /// </summary>
    /// <param name="academyRecords"></param>
    /// <returns></returns>
    private static List<Academy> ReadAcademies(string? academyRecords)
    {
        if (string.IsNullOrWhiteSpace(academyRecords))
            return [];

        var records = RecordStartRegex().Split(academyRecords).Select(ReadFields).ToList();
        var urnsByName = records
            .SelectMany(fields => FieldValue(fields, "establishment_name") is { } name && FieldValue(fields, "establishment_urn") is { } urn
                ? new[] { (Name: name, Urn: urn) }
                : [])
            .GroupBy(record => record.Name, StringComparer.OrdinalIgnoreCase)
            .Select(group => (Name: group.Key, Urns: group.Select(record => record.Urn).Distinct(StringComparer.OrdinalIgnoreCase).ToList()))
            .Where(name => name.Urns.Count == 1)
            .ToDictionary(name => name.Name, name => name.Urns[0], StringComparer.OrdinalIgnoreCase);

        var academies = new Dictionary<string, AcademyFields>(StringComparer.OrdinalIgnoreCase);
        foreach (var fields in records)
        {
            var name = FieldValue(fields, "establishment_name");
            var key = FieldValue(fields, "establishment_urn") ?? (name is not null && urnsByName.TryGetValue(name, out var urn) ? urn : name);
            if (key is null)
                continue;

            if (!academies.TryGetValue(key, out var academy))
                academies[key] = academy = new AcademyFields();

            var recordDate = RecordDateHelper.Read(fields) ?? DateOnly.MinValue;
            academy.Phase = academy.Phase.Offer(FieldValue(fields, "phase_of_education"), recordDate);
            academy.LocalAuthority = academy.LocalAuthority.Offer(FieldValue(fields, "local_authority_name"), recordDate);
            academy.Name = academy.Name.Offer(name, recordDate);
            academy.Ks2 = academy.Ks2.Offer(FieldValue(fields, Ks2Field), recordDate);
            academy.Ks4 = academy.Ks4.Offer(FieldValue(fields, Ks4Field), recordDate);
            academy.Attendance = academy.Attendance.Offer(FieldValue(fields, SchoolAttendanceField), recordDate);
            academy.AttendanceLatest = academy.AttendanceLatest.Offer(FieldValue(fields, AttendanceLatestField), recordDate);
            academy.AttendanceHistoric = academy.AttendanceHistoric.Offer(FieldValue(fields, AttendanceHistoricField), recordDate);
            academy.InspectionsUnreadable |= !TryReadInspections(FieldValue(fields, InspectionsField), academy.Inspections);
        }

        return [.. academies
            .Select(academy => new Academy(academy.Value.Phase.Value ?? NotAvailable, Latest(academy.Value.Inspections), academy.Value.LocalAuthority.Value ?? NotAvailable)
            {
                Name = academy.Value.Name.Value ?? academy.Key,
                Key = academy.Key,
                InspectionsReadable = !academy.Value.InspectionsUnreadable,
                Ks2Result = academy.Value.Ks2.Value,
                Ks4Score = academy.Value.Ks4.Value,
                Attendance = academy.Value.Attendance.Value,
                AttendanceLatest = academy.Value.AttendanceLatest.Value,
                AttendanceHistoric = academy.Value.AttendanceHistoric.Value,
            })];
    }

    private static Dictionary<string, string> ReadFields(string record)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var groups in FieldRegex().Matches(record).Select(match => match.Groups))
            fields.TryAdd(groups[1].Value, groups[2].Value.Trim());
        return fields;
    }

    private static string? FieldValue(Dictionary<string, string> fields, string name)
        => fields.TryGetValue(name, out var value) && value.Length > 0 ? value : null;

    // A report card grade anywhere in the inspection makes it a report card, even beside an overall grade, so the two
    // systems' grades are never counted together.
    //
    // Several records can give the latest inspection (the same date), so they're reconciled rather than one picked by
    // the order they came in: a report card in any of them makes it a report card, with every area grade they give; a
    // record without an overall grade doesn't hide one another record gives; and where they give different overall
    // grades, the most serious is counted, so a concern is never hidden by a duplicate record.
    private static LatestInspection Latest(List<Inspection> inspections)
    {
        if (inspections.Count == 0)
            return new LatestInspection(NotAvailable, []);

        var latestDate = inspections.Max(inspection => inspection.Date);
        var latest = inspections.Where(inspection => inspection.Date == latestDate).ToList();

        if (latest.Exists(static inspection => inspection.IsReportCard))
            return new LatestInspection(ReportCard, [.. latest.SelectMany(inspection => inspection.ReportCardGrades).Distinct(StringComparer.OrdinalIgnoreCase)]);

        var overall = latest.Select(inspection => inspection.OverallEffectiveness).OfType<string>()
            .OrderBy(OverallRank).ThenBy(grade => grade, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        return new LatestInspection(overall ?? NotJudged, []);
    }

    // ofsted_all_inspections is a JSON object of inspections keyed by their publication date, each with its grades under
    // "inspection_details", e.g. {"2023-04-20": {"inspection_details": {"inspection_start_date": "2023-03-14",
    // "ofsted_system": "old", "overall_effectiveness": "Good"}}}; or a JSON array of inspections, e.g.
    // [{"inspection_date": "2023-03-14", "overall_effectiveness": "Good"}]. No value, {} or [] is no inspections.
    // Anything else is unreadable (false), rather than failing the briefing or passing for an academy never inspected.
    private static bool TryReadInspections(string? json, List<Inspection> inspections)
    {
        if (json is null)
            return true;

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            List<(string? Key, JsonElement Inspection)> entries = root.ValueKind switch
            {
                JsonValueKind.Array => [.. root.EnumerateArray().Select(static inspection => ((string?)null, inspection))],
                JsonValueKind.Object => [.. root.EnumerateObject().Select(static property => ((string?)property.Name, property.Value))],
                _ => [],
            };
            if (root.ValueKind is not (JsonValueKind.Array or JsonValueKind.Object)
                || entries.Exists(static entry => entry.Inspection.ValueKind != JsonValueKind.Object))
                return false;

            inspections.AddRange(entries.Select(static entry => ReadInspection(entry.Key, entry.Inspection)));
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    // A report card is marked by "ofsted_system": "report_cards", or known by any of its area grades.
    private static Inspection ReadInspection(string? key, JsonElement inspection)
    {
        var details = inspection.TryGetProperty(InspectionDetailsName, out var nested) && nested.ValueKind == JsonValueKind.Object
            ? nested
            : inspection;
        var reportCardGrades = FindReportCardGrades(details);
        var isReportCard = reportCardGrades.Count > 0
            || string.Equals(Text(details, OfstedSystemName), ReportCardSystem, StringComparison.OrdinalIgnoreCase);
        return new Inspection(InspectionDate(details, key), OverallGrade(details), reportCardGrades, isReportCard);
    }

    private static string? OverallGrade(JsonElement inspection)
        => Text(inspection, "overall_effectiveness") is { } grade && !NoOverallGrade.Contains(grade, StringComparer.OrdinalIgnoreCase)
            ? grade
            : null;

    // A report card's areas could be named anything, or nested, so every value in the inspection is checked for one
    // of its grades, in the records' own wording.
    private static List<string> FindReportCardGrades(JsonElement element)
    {
        var grades = new List<string>();
        Collect(element);
        return grades;

        void Collect(JsonElement value)
        {
            switch (value.ValueKind)
            {
                case JsonValueKind.Object:
                    foreach (var property in value.EnumerateObject())
                        Collect(property.Value);
                    break;
                case JsonValueKind.Array:
                    foreach (var item in value.EnumerateArray())
                        Collect(item);
                    break;
                case JsonValueKind.String when value.GetString()?.Trim() is { } text && IsReportCardGrade(text):
                    grades.Add(text);
                    break;
            }
        }
    }

    private static bool IsReportCardGrade(string text)
        => ReportCardGradeNames.Contains(text, StringComparer.OrdinalIgnoreCase);

    // The day the inspection started, as the briefing gives it; failing that, its date, or the publication date it's
    // keyed by. An inspection with none, or none that can be read, counts as the oldest.
    private static DateOnly InspectionDate(JsonElement inspection, string? key)
        => new[] { Text(inspection, "inspection_start_date"), Text(inspection, "inspection_date"), key }
            .Select(static text => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : (DateOnly?)null)
            .FirstOrDefault(static date => date is not null) ?? DateOnly.MinValue;

    private static string? Text(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString()?.Trim() is { Length: > 0 } text
            ? text
            : null;

    // "Primary 2, Secondary 1": each value in the records' own wording, grouped whatever its case.
    private static string Tally(IEnumerable<string> values, Func<IEnumerable<(string Value, int Count)>, IEnumerable<(string Value, int Count)>> order)
    {
        var counts = values
            .GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
            .Select(group => (Value: group.First(), Count: group.Count()));
        return string.Join(", ", order(counts).Select(count => string.Create(CultureInfo.InvariantCulture, $"{count.Value} {count.Count}")));
    }

    private static IEnumerable<(string Value, int Count)> ByCountThenName(IEnumerable<(string Value, int Count)> counts)
        => counts.OrderBy(count => count.Value == NotAvailable).ThenByDescending(count => count.Count).ThenBy(count => count.Value, StringComparer.OrdinalIgnoreCase);

    // Overall grades most serious first; then any other wording the records use for one; then a report card, "Not
    // judged" and "Not available", which aren't overall grades.
    private static IEnumerable<(string Value, int Count)> ByOverallSeverity(IEnumerable<(string Value, int Count)> counts)
        => counts.OrderBy(count => OverallRank(count.Value)).ThenBy(count => count.Value, StringComparer.OrdinalIgnoreCase);

    private static int OverallRank(string outcome)
    {
        var grade = IndexOf(OverallGrades, outcome);
        if (grade >= 0)
            return grade;

        var notGrade = IndexOf(NotOverallGrades, outcome);
        return notGrade >= 0 ? OverallGrades.Length + 1 + notGrade : OverallGrades.Length;
    }

    private static IEnumerable<(string Value, int Count)> ByReportCardGrade(IEnumerable<(string Value, int Count)> counts)
        => counts.OrderBy(count => IndexOf(ReportCardGradeNames, count.Value));

    private static int IndexOf(string[] values, string value)
        => Array.FindIndex(values, known => string.Equals(known, value, StringComparison.OrdinalIgnoreCase));

    // A record starts with a line giving its number: "--- establishment_index Evidence 2 ---", or "[Evidence 2]".
    [GeneratedRegex(@"^(?:---[^\r\n]*\bEvidence \d+ ---|\[Evidence \d+\])\r?$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RecordStartRegex();

    [GeneratedRegex(@"^([a-z0-9_]+):[ \t]*(.*?)\r?$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FieldRegex();
}
