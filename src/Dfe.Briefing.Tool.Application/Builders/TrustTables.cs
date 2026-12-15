using System.Globalization;
using System.Text;
using System.Text.Json;
using Academy = Dfe.Briefing.Tool.Application.Builders.TrustEvidenceAcademies.Academy;

namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// The parts of a trust's briefing that only list its academies' records - the Academies in the trust list and the
/// Ofsted, KS2 and KS4 tables - written in code from every academy's record, in the layout the trust template sets out,
/// so the agent writes only the sentences about them however many academies the trust has.
/// </summary>
/// <remarks>
/// Every value is copied as the records give it, "Not available" where they don't. A table is only written when at least
/// one academy has a row in it; <see langword="null"/> otherwise.
/// </remarks>
internal static class TrustTables
{
    public const string NotAvailable = "Not available";
    private const string Inspections = "ofsted_all_inspections";
    private const string Details = "inspection_details";
    private const string Ks2Latest = "ks2_performance_latest";
    private const string Ks2Historic = "ks2_performance_historic";
    private const string Ks4Latest = "ks4_performance_latest";
    private const string Ks4Historic = "ks4_performance_historic";
    private const string Ks2Measure = "key_stage_2_measure";
    private const string Ks4Measure = "key_stage_4_measure";
    private const string AllPupils = "all_pupils";
    private const string School = "school";
    private const string LocalAuthority = "local_authority";
    private const string National = "national";
    private const string DataNotApplicable = "Data not applicable";
    private const string Grade5EnglishAndMaths = "percentage_achieving_grade_5_or_above_in_english_and_maths";
    private const string Grade5EnglishAndMathsCode = "engmath_95_percent";
    private const string ExpectedStandard = "expected_standard";
    private const string FiveToNinePercent = "5_to_9_percent";
    private const string SafeguardingIsEffective = "safeguarding_is_effective";
    private const string SafeguardingStandards = "safeguarding_standards";

    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en-GB");

    // An inspection's own details, not an area it grades.
    private static readonly HashSet<string> NotAreas = new(StringComparer.Ordinal)
    {
        "category_of_concern", "inspection_start_date", "inspection_date", "inspection_type", "ofsted_system", "publication_date",
        "relative_to_joining_trust_date", SafeguardingStandards, SafeguardingIsEffective, "overall_effectiveness",
    };

    // Graded inspection areas, in the order Ofsted gives them.
    private static readonly (string Key, string Label)[] GradedAreas =
    [
        ("quality_of_education", "Quality of education"),
        ("behaviour_and_attitudes", "Behaviour and attitudes"),
        ("personal_development", "Personal development"),
        ("effective_leadership_and_management", "Leadership and management"),
        ("early_years_provision", "Early years provision"),
        ("sixth_form_provision", "Sixth form provision"),
    ];

    // Report card areas, in the order Ofsted gives them.
    private static readonly (string Key, string Label)[] ReportCardAreas =
    [
        ("inclusion", "Inclusion"),
        ("curriculum_and_teaching", "Curriculum and teaching"),
        ("achievement", "Achievement"),
        ("attendance_and_behaviour", "Attendance and behaviour"),
        ("personal_development_and_wellbeing", "Personal development and wellbeing"),
        ("leadership_and_governance", "Leadership and governance"),
        ("early_years_where_applicable", "Early years (where applicable)"),
        ("post_16_provision_where_applicable", "Post-16 provision (where applicable)"),
    ];

    private static readonly string[] ReportCardGrades = ["Exceptional", "Strong standard", "Expected standard", "Needs attention", "Urgent improvement"];

    // The template's measures for the Other KS2 and Other KS4 tables, in its order. The KS2 table has only these; in the
    // KS4 table every other measure the records give for the current year follows them. A path is the keys under
    // key_stage_2_measure or key_stage_4_measure.
    private static readonly string[][] Ks2Listed =
    [
        [ExpectedStandard, "grammar_punctuation_spelling", AllPupils],
        [ExpectedStandard, "reading", AllPupils],
        [ExpectedStandard, "writing", AllPupils],
        [ExpectedStandard, "maths", AllPupils],
        [ExpectedStandard, "science", AllPupils],
        [ExpectedStandard, "reading_writing_maths", "disadvantaged_pupils"],
    ];

    private static readonly string[][] Ks4Listed =
    [
        [Grade5EnglishAndMaths, Grade5EnglishAndMaths],
        [FiveToNinePercent, "maths_5_to_9_pct"],
        [FiveToNinePercent, "eng_lang_5_to_9_pct"],
        [FiveToNinePercent, "eng_lit_5_to_9_pct"],
    ];

    // Each in its own table, so not repeated in the other measures.
    private static readonly string[] Ks2Main = [ExpectedStandard, "reading_writing_maths", AllPupils];
    private static readonly string[] Ks4Main = ["attainment8_average", "total_average"];

    // What a measure is, by the key that names it.
    private static readonly Dictionary<string, string> MeasureNames = new(StringComparer.Ordinal)
    {
        ["grammar_punctuation_spelling"] = "GPS",
        ["reading"] = "Reading",
        ["writing"] = "Writing",
        ["maths"] = "Maths",
        ["science"] = "Science",
        ["reading_writing_maths"] = "Reading, writing and maths",
        [Grade5EnglishAndMaths] = "% English and maths at 5 and above",
        [Grade5EnglishAndMathsCode] = "% English and maths at 5 and above",
        ["maths_5_to_9_pct"] = "% maths 5 to 9",
        ["eng_lang_5_to_9_pct"] = "% English language 5 to 9",
        ["eng_lit_5_to_9_pct"] = "% English literature 5 to 9",
        ["total_average"] = "Attainment 8",
        ["ebacc_average"] = "Attainment 8 EBacc element",
        ["eng_average"] = "Attainment 8 English element",
        ["mat_average"] = "Attainment 8 maths element",
    };

    // Keys that group measures: blank when they add nothing to a measure's name.
    private static readonly Dictionary<string, string> MeasureGroups = new(StringComparer.Ordinal)
    {
        [ExpectedStandard] = string.Empty,
        [FiveToNinePercent] = string.Empty,
        ["attainment8_average"] = string.Empty,
        [AllPupils] = string.Empty,
        ["higher_standard"] = "higher standard",
        ["progress_measure_score"] = "progress score",
    };

    private static readonly string[] FigureKeys = [School, LocalAuthority, National];

    /// <summary>
    /// One bullet for every academy, in alphabetical order, citing its record, with its details as nested bullets.
    /// </summary>
    /// <param name="academies">The academies.</param>
    /// <param name="cite">The citation for a record number, as the agent's own citations are shown; null for none.</param>
    public static string? AcademyList(IReadOnlyList<Academy> academies, Func<int, string?> cite)
    {
        if (academies.Count == 0)
            return null;

        var text = new StringBuilder();
        foreach (var academy in academies)
        {
            text.Append(CultureInfo.InvariantCulture, $"- {academy.Name}{(cite(academy.Number) is { } citation ? " " + citation : string.Empty)}\n");
            text.Append(CultureInfo.InvariantCulture, $"  - URN: {Value(academy.Field("establishment_urn"))}\n");
            text.Append(CultureInfo.InvariantCulture, $"  - Type of school: {Value(academy.Field("establishment_type"))}\n");
            text.Append(CultureInfo.InvariantCulture, $"  - Phase: {Value(academy.Field("phase_of_education"))}\n");
            text.Append(CultureInfo.InvariantCulture, $"  - Age range: {AgeRange(Value(academy.Field("establishment_age_range")))}\n");
            text.Append(CultureInfo.InvariantCulture, $"  - Local authority: {Value(academy.Field("local_authority_name"))}\n");
            text.Append(CultureInfo.InvariantCulture,
                $"  - Capacity and number on roll: capacity {Count(academy.Field("school_capacity"))}; number on roll {Count(academy.Field("number_on_roll"))}\n");
            text.Append(CultureInfo.InvariantCulture, $"  - Website: {Value(academy.Field("establishment_website"))}\n");
        }

        return text.ToString().TrimEnd('\n');
    }

    /// <summary>
    /// Academies whose latest inspection was graded, with every area it graded; an academy whose records give no
    /// inspection is listed too, with "Not available", so every academy appears in one of the two tables.
    /// </summary>
    public static string? GradedInspections(IReadOnlyList<Academy> academies)
    {
        var rows = academies
            .Select(academy => (academy.Name, Inspection: LatestInspection(academy)))
            .Where(row => row.Inspection is null or { IsReportCard: false })
            .Select(row => row.Inspection is { } inspection
                ? GradedRow(row.Name, inspection)
                : (IReadOnlyList<string>)[row.Name, NotAvailable, NotAvailable, NotAvailable, NotAvailable, NotAvailable])
            .ToList();
        return Table(["Academy", "Inspection date", "Overall effectiveness", "Other area grades", "Safeguarding", "Before or after joining"], rows);
    }

    /// <summary>Academies whose latest inspection was a report card, with a column for each area any of them graded.</summary>
    public static string? ReportCardInspections(IReadOnlyList<Academy> academies)
    {
        var inspections = academies
            .Select(academy => (academy.Name, Inspection: LatestInspection(academy)))
            .Where(row => row.Inspection is { IsReportCard: true })
            .Select(row => (row.Name, Inspection: row.Inspection!))
            .ToList();
        if (inspections.Count == 0)
            return null;

        var known = ReportCardAreas.Select(area => area.Key).ToHashSet(StringComparer.Ordinal);
        var areas = ReportCardAreas
            .Where(area => inspections.Exists(row => row.Inspection.Grades.ContainsKey(area.Key)))
            .Concat(inspections.SelectMany(row => row.Inspection.Grades.Keys).Where(key => !known.Contains(key))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Select(key => (Key: key, Label: Label(key))))
            .ToList();

        var rows = inspections.Select(row => (IReadOnlyList<string>)
        [
            row.Name,
            Value(row.Inspection.Date),
            .. areas.Select(area => Value(row.Inspection.Grades.GetValueOrDefault(area.Key))),
            Value(row.Inspection.Text(SafeguardingStandards) ?? row.Inspection.Text(SafeguardingIsEffective)),
            Joining(row.Inspection),
        ]).ToList();
        return Table(["Academy", "Inspection date", .. areas.Select(area => area.Label), "Safeguarding", "Before or after joining"], rows);
    }

    /// <summary>
    /// Reading, writing and maths combined, for the current and previous year; the local authority and national figures
    /// are a second table under it.
    /// </summary>
    public static string? Ks2ReadingWritingMaths(IReadOnlyList<Academy> academies)
    {
        var results = KeyStage(academies, Ks2Latest, Ks2Historic, Ks2Measure);
        if (results.Academies.Count == 0)
            return null;

        var years = new[] { results.Current, Previous(results.Current) };
        return YearTable(results, years, Ks2Main);
    }

    /// <summary>
    /// The template's other KS2 measures for the current year: GPS, reading, writing, maths, science, and reading, writing
    /// and maths for disadvantaged pupils; the local authority and national figures are a second table under it.
    /// </summary>
    public static string? Ks2OtherMeasures(IReadOnlyList<Academy> academies)
    {
        var results = KeyStage(academies, Ks2Latest, Ks2Historic, Ks2Measure);
        if (results.Academies.Count == 0)
            return null;

        return MeasureTable(results, [.. Ks2Listed.Select(path => (path, MeasureLabel(path)))]);
    }

    /// <summary>
    /// Attainment 8, for the current and previous year; the local authority and national figures are a second table
    /// under it.
    /// </summary>
    public static string? Ks4Attainment8(IReadOnlyList<Academy> academies)
    {
        var results = KeyStage(academies, Ks4Latest, Ks4Historic, Ks4Measure);
        if (results.Academies.Count == 0)
            return null;

        return YearTable(results, [results.Current, Previous(results.Current)], Ks4Main);
    }

    /// <summary>
    /// Every other KS4 measure the records give for the current year - the template's first; the local authority and
    /// national figures are a second table under it.
    /// </summary>
    public static string? Ks4OtherMeasures(IReadOnlyList<Academy> academies)
    {
        var results = KeyStage(academies, Ks4Latest, Ks4Historic, Ks4Measure);
        if (results.Academies.Count == 0)
            return null;

        return MeasureTable(results, Measures(results, Ks4Listed, Ks4Main));
    }

    // --- Ofsted ---

    /// <summary>
    /// Each academy's latest inspection, one line each, in alphabetical order, worked out the same way as the tables: the
    /// one that started last, a report card winning a tie. <see langword="null"/> when there are no academies.
    /// </summary>
    public static string? LatestInspections(IReadOnlyList<Academy> academies)
    {
        if (academies.Count == 0)
            return null;

        var text = new StringBuilder();
        foreach (var academy in academies)
        {
            text.Append("- ").Append(academy.Name).Append(": ");
            if (LatestInspection(academy) is not { } inspection)
            {
                text.Append("no inspection in its records\n");
                continue;
            }

            var facts = new List<string>
            {
                $"latest inspection {(inspection.IsReportCard ? "a report card" : "graded")}, started {Value(inspection.Date)}",
            };
            if (!inspection.IsReportCard)
                facts.Add($"overall effectiveness {Value(inspection.Text("overall_effectiveness"))}");
            facts.AddRange(inspection.Grades.Select(grade => $"{Label(grade.Key).ToLower(EnglishCulture)} {Value(grade.Value)}"));
            if (inspection.Text(SafeguardingStandards) is { } standards)
                facts.Add($"safeguarding standards {standards}");
            if (inspection.Text(SafeguardingIsEffective) is { } effective)
                facts.Add($"safeguarding effective {effective}");
            if (inspection.Text("category_of_concern") is { } concern)
                facts.Add($"category of concern {concern}");
            facts.Add($"{Joining(inspection).ToLower(EnglishCulture)} joining the trust");
            text.Append(string.Join("; ", facts)).Append('\n');
        }

        return text.ToString().TrimEnd('\n');
    }

    private sealed record Inspection(string? Date, DateOnly SortDate, bool IsReportCard, IReadOnlyDictionary<string, string> Grades,
        IReadOnlyDictionary<string, string> All)
    {
        public string? Text(string name) => All.TryGetValue(name, out var value) && value.Length > 0 ? value : null;
    }

    // Every area the inspection record gives, in Ofsted's order, "No Judgement" included.
    private static IReadOnlyList<string> GradedRow(string name, Inspection inspection)
    {
        var areaGrades = inspection.Grades.Count > 0
            ? string.Join("; ", inspection.Grades.Select(grade => $"{Label(grade.Key)}: {Value(grade.Value)}"))
            : NotAvailable;

        return [name, Value(inspection.Date), Value(inspection.Text("overall_effectiveness")), areaGrades,
            Value(inspection.Text(SafeguardingIsEffective)), Joining(inspection)];
    }

    // The academy's latest inspection: the one that started last, a report card winning a tie, so the two grading
    // systems are never mixed; null when its records give none that can be read.
    private static Inspection? LatestInspection(Academy academy)
    {
        if (academy.Field(Inspections) is not { } json)
            return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            IEnumerable<(string? Key, JsonElement Value)> entries = root.ValueKind switch
            {
                JsonValueKind.Object => root.EnumerateObject().Select(property => ((string?)property.Name, property.Value)),
                JsonValueKind.Array => root.EnumerateArray().Select(item => ((string?)null, item)),
                _ => [],
            };

            return entries
                .Where(entry => entry.Value.ValueKind == JsonValueKind.Object)
                .Select(entry => ReadInspection(entry.Key, entry.Value))
                .OrderByDescending(inspection => inspection.SortDate)
                .ThenByDescending(inspection => inspection.IsReportCard)
                .FirstOrDefault();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Inspection ReadInspection(string? key, JsonElement entry)
    {
        var details = entry.TryGetProperty(Details, out var nested) && nested.ValueKind == JsonValueKind.Object ? nested : entry;
        var all = details.EnumerateObject()
            .Where(property => property.Value.ValueKind == JsonValueKind.String)
            .ToDictionary(property => property.Name, property => property.Value.GetString()!.Trim(), StringComparer.Ordinal);
        var isReportCard = string.Equals(all.GetValueOrDefault("ofsted_system"), "report_cards", StringComparison.OrdinalIgnoreCase)
            || all.Where(field => !NotAreas.Contains(field.Key)).Any(field => ReportCardGrades.Contains(field.Value, StringComparer.OrdinalIgnoreCase));
        var grades = all.Where(field => !NotAreas.Contains(field.Key))
            .OrderBy(field => AreaOrder(field.Key, isReportCard))
            .ThenBy(field => field.Key, StringComparer.Ordinal)
            .ToDictionary(field => field.Key, field => field.Value, StringComparer.Ordinal);
        var date = all.GetValueOrDefault("inspection_start_date") ?? all.GetValueOrDefault("inspection_date") ?? key;
        return new Inspection(date, ParseDate(date), isReportCard, grades, all);
    }

    private static int AreaOrder(string key, bool isReportCard)
    {
        var areas = isReportCard ? ReportCardAreas : GradedAreas;
        var index = Array.FindIndex(areas, area => area.Key == key);
        return index < 0 ? areas.Length : index;
    }

    private static string Joining(Inspection inspection)
        => inspection.Text("relative_to_joining_trust_date") switch
        {
            { } text when text.Contains("before", StringComparison.OrdinalIgnoreCase) => "Before",
            { } text when text.Contains("after", StringComparison.OrdinalIgnoreCase) => "After",
            _ => NotAvailable,
        };

    private static string Label(string key)
    {
        var known = GradedAreas.Concat(ReportCardAreas).FirstOrDefault(area => area.Key == key);
        if (known.Label is not null)
            return known.Label;

        var words = key.Replace('_', ' ').Trim();
        return words.Length == 0 ? key : char.ToUpper(words[0], EnglishCulture) + words[1..];
    }

    private static DateOnly ParseDate(string? text)
        => DateOnly.TryParseExact(text, "d MMMM yyyy", EnglishCulture, DateTimeStyles.None, out var date)
            || DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date)
                ? date
                : DateOnly.MinValue;

    // --- Key stage results ---

    private sealed record KeyStageResults(string Current, IReadOnlyList<(Academy Academy, Func<string, string?[], string?> Value)> Academies,
        IReadOnlyList<string[]> CurrentMeasures);

    // Every academy whose records give the key stage any school figure - "Data not applicable" included, shown as given -
    // each with a way to read a figure for a year; the most recent year any of them has an actual result for; and every
    // measure any of them gives for that year, in the order the records first give them.
    private static KeyStageResults KeyStage(IReadOnlyList<Academy> academies, string latestField, string historicField, string measureName)
    {
        var withResults = new List<(Academy, Func<string, string?[], string?>)>();
        var allYears = new List<Dictionary<string, JsonElement>>();
        var current = string.Empty;
        foreach (var academy in academies)
        {
            var years = Years(academy, latestField, historicField);
            if (!years.Values.Any(year => HasSchoolFigure(year, countNotApplicable: true)))
                continue;

            current = years.Where(year => HasSchoolFigure(year.Value, countNotApplicable: false)).Select(year => year.Key)
                .Append(current).Max(StringComparer.Ordinal)!;
            withResults.Add((academy, (year, path) => years.TryGetValue(year, out var measures) ? Read(measures, measureName, path) : null));
            allYears.Add(years);
        }

        // With no actual result in any year, the latest year the records give at all.
        if (current.Length == 0)
        {
            current = academies.SelectMany(academy => Years(academy, latestField, historicField).Keys)
                .DefaultIfEmpty(string.Empty).Max(StringComparer.Ordinal)!;
        }

        var measures = new List<string[]>();
        foreach (var years in allYears)
        {
            if (years.TryGetValue(current, out var year))
                CollectMeasures(year.TryGetProperty(measureName, out var named) ? named : year, [], measures);
        }

        return new KeyStageResults(current, withResults, measures);
    }

    // Each path that ends in a school, local authority or national figure, once.
    private static void CollectMeasures(JsonElement element, List<string> path, List<string[]> measures)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return;

        foreach (var property in element.EnumerateObject())
        {
            if (FigureKeys.Contains(property.Name, StringComparer.Ordinal))
            {
                if (!measures.Exists(known => known.SequenceEqual(path, StringComparer.Ordinal)))
                    measures.Add([.. path]);
                continue;
            }

            path.Add(property.Name);
            CollectMeasures(property.Value, path, measures);
            path.RemoveAt(path.Count - 1);
        }
    }

    // The template's measures, always, then every other measure the records give, leaving out the one with its own table.
    private static List<(string[] Path, string Label)> Measures(KeyStageResults results, string[][] listed, string[] main)
    {
        var paths = listed.ToList();
        paths.AddRange(results.CurrentMeasures.Where(path => !path.SequenceEqual(main, StringComparer.Ordinal)
            && !paths.Exists(known => SameMeasure(known, path))));
        return [.. paths.Select(path => (path, MeasureLabel(path)))];
    }

    private static bool SameMeasure(string[] known, string[] path)
        => known.Length == path.Length && known.Zip(path).All(pair => pair.First == pair.Second
            || (pair.First == Grade5EnglishAndMaths && pair.Second == Grade5EnglishAndMathsCode));

    // "Reading progress score", "Maths (disadvantaged pupils)": the measure, then what kind, then which pupils.
    private static string MeasureLabel(string[] path)
    {
        var name = path.Select(key => MeasureNames.GetValueOrDefault(key)).LastOrDefault(label => label is not null);
        var kinds = new List<string>();
        string? pupils = null;
        foreach (var key in path.Where(key => !MeasureNames.ContainsKey(key)))
        {
            if (MeasureGroups.TryGetValue(key, out var group))
            {
                if (group.Length > 0)
                    kinds.Add(group);
            }
            else if (key.EndsWith("_pupils", StringComparison.Ordinal))
            {
                pupils = Label(key);
            }
            else
            {
                kinds.Add(Label(key).ToLower(EnglishCulture));
            }
        }

        var label = string.Join(' ', new[] { name ?? Label(path[^1]) }.Concat(kinds));
        return pupils is null ? label : $"{label} ({pupils.ToLower(EnglishCulture)})";
    }

    private static Dictionary<string, JsonElement> Years(Academy academy, params string[] fields)
    {
        var years = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        foreach (var field in fields)
        {
            if (academy.Field(field) is not { } json)
                continue;

            try
            {
                using var document = JsonDocument.Parse(json);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    continue;

                foreach (var year in document.RootElement.EnumerateObject().Where(year => year.Value.ValueKind == JsonValueKind.Object))
                    years.TryAdd(YearName(year.Name), year.Value.Clone());
            }
            catch (JsonException)
            {
                // A field that can't be read gives no years, as if the records gave none.
            }
        }

        return years;
    }

    private static bool HasSchoolFigure(JsonElement element, bool countNotApplicable)
        => element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().Any(property => property.Name == School
                ? property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() is { Length: > 0 } value
                    && (countNotApplicable || !IsDataNotApplicable(value))
                : HasSchoolFigure(property.Value, countNotApplicable)),
            _ => false,
        };

    private static string? Read(JsonElement year, string measureName, string?[] path)
    {
        var element = year.TryGetProperty(measureName, out var measures) ? measures : year;
        foreach (var step in path)
        {
            if (step is null)
                continue;

            if (element.ValueKind != JsonValueKind.Object)
                return null;

            if (!element.TryGetProperty(step, out var next)
                && !(step == Grade5EnglishAndMaths && element.TryGetProperty(Grade5EnglishAndMathsCode, out next)))
                return null;

            element = next;
        }

        return element.ValueKind == JsonValueKind.String && element.GetString() is { Length: > 0 } text ? text.Trim() : null;
    }

    private static string? YearTable(KeyStageResults results, string[] years, string?[] path)
    {
        Func<(Academy Academy, Func<string, string?[], string?> Value), string, List<string?>> figures =
            (academy, average) => years.Select(year => academy.Value(year, [.. path, average])).ToList();
        var rows = results.Academies
            .Select(academy => (IReadOnlyList<string>)[academy.Academy.Name, .. years.Select(year => Value(academy.Value(year, [.. path, School])))])
            .ToList();
        return WithComparison(Table(["Results", .. years], rows), ComparisonTable(results, figures, years));
    }

    private static string? MeasureTable(KeyStageResults results, List<(string[] Path, string Label)> measures)
    {
        Func<(Academy Academy, Func<string, string?[], string?> Value), string, List<string?>> figures =
            (academy, average) => measures.Select(measure => academy.Value(results.Current, [.. measure.Path, average])).ToList();
        var rows = results.Academies
            .Select(academy => (IReadOnlyList<string>)[academy.Academy.Name, .. measures.Select(measure => Value(academy.Value(results.Current, [.. measure.Path, School])))])
            .ToList();
        string[] headings = [.. measures.Select(measure => $"{measure.Label} {results.Current}")];
        return WithComparison(Table(["Results", .. headings], rows), ComparisonTable(results, figures, headings));
    }

    private static string? WithComparison(string? table, string? comparison)
        => table is null || comparison is null ? table : $"{table}\n\n{comparison}";

    // The local authority and national figures in their own table, under the academies' own: a row for each local
    // authority its academies' records give a figure for, each figure from the first academy there that gives it, then
    // the national row. None when no academy gives any of them.
    private static string? ComparisonTable(KeyStageResults results,
        Func<(Academy Academy, Func<string, string?[], string?> Value), string, List<string?>> figures, IReadOnlyList<string> headings)
    {
        var rows = results.Academies
            .GroupBy(academy => academy.Academy.Field("local_authority_name") ?? NotAvailable, StringComparer.OrdinalIgnoreCase)
            .OrderBy(authority => authority.Key, StringComparer.OrdinalIgnoreCase)
            .Select(authority => (Name: authority.Key, Figures: CombineGiven(authority.Select(academy => figures(academy, LocalAuthority)))))
            .Where(authority => authority.Figures?.Any(value => value is not null) == true)
            .Select(authority => (IReadOnlyList<string>)[authority.Name, .. authority.Figures!.Select(Value)])
            .ToList();
        rows.AddRange(NationalRow(results, figures));
        return Table(["Local and national", .. headings], rows);
    }

    // The national row, each figure from the first academy that gives it; none when no academy gives any of its figures.
    private static IEnumerable<IReadOnlyList<string>> NationalRow(KeyStageResults results,
        Func<(Academy Academy, Func<string, string?[], string?> Value), string, List<string?>> figures)
        => Combine(results.Academies.Select(academy => figures(academy, National))) is { } national
            ? [["National", .. national]]
            : [];

    private static string[]? Combine(IEnumerable<List<string?>> rows)
        => CombineGiven(rows) is { } combined && !combined.All(value => value is null) ? [.. combined.Select(Value)] : null;

    // Each figure from the first row that gives it; null where none does.
    private static string?[]? CombineGiven(IEnumerable<List<string?>> rows)
    {
        string?[]? combined = null;
        foreach (var row in rows)
        {
            combined ??= new string?[row.Count];
            for (var i = 0; i < row.Count; i++)
                combined[i] ??= row[i];
        }

        return combined;
    }

    // The records give a year as "2024/25" or as "202425"; both are read as "2024/25".
    private static string YearName(string key)
        => key.Length == 6 && key.All(char.IsAsciiDigit)
           && (int.Parse(key[..4], CultureInfo.InvariantCulture) + 1) % 100 == int.Parse(key[4..], CultureInfo.InvariantCulture)
            ? $"{key[..4]}/{key[4..]}"
            : key;

    private static string Previous(string year)
        => year.Length == 7 && year[4] == '/' && int.TryParse(year[..4], NumberStyles.None, CultureInfo.InvariantCulture, out var start)
            ? string.Create(CultureInfo.InvariantCulture, $"{start - 1}/{start % 100:D2}")
            : NotAvailable;

    private static bool IsDataNotApplicable(string value) => string.Equals(value.Trim(), DataNotApplicable, StringComparison.OrdinalIgnoreCase);

    // --- Markdown ---

    private static string? Table(IReadOnlyList<string> headings, List<IReadOnlyList<string>> rows)
    {
        if (rows.Count == 0)
            return null;

        var text = new StringBuilder();
        text.Append(Row(headings)).Append('\n');
        text.Append('|').Append(string.Join('|', headings.Select(_ => "---"))).Append("|\n");
        foreach (var row in rows)
            text.Append(Row(row)).Append('\n');
        return text.ToString().TrimEnd('\n');
    }

    private static string Row(IEnumerable<string> cells) => $"| {string.Join(" | ", cells.Select(Cell))} |";

    private static string Cell(string value) => value.Replace("|", "\\|", StringComparison.Ordinal).Replace('\n', ' ').Trim();

    private static string Value(string? value) => string.IsNullOrWhiteSpace(value) ? NotAvailable : value.Trim();

    // A whole number of places or pupils, written as the briefing writes it ("1,453"); anything else as it's given.
    private static string Count(string? value)
        => long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            ? count.ToString("N0", EnglishCulture)
            : Value(value);

    // "7-11" written as the briefing writes a range of ages, "7–11".
    private static string AgeRange(string value)
        => value.Length is > 2 and < 12 && value.Count(c => c == '-') == 1 && value.Replace("-", string.Empty, StringComparison.Ordinal).Trim().All(char.IsAsciiDigit)
            ? value.Replace("-", "–", StringComparison.Ordinal).Replace(" ", string.Empty, StringComparison.Ordinal)
            : value;
}
