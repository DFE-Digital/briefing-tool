using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Dfe.Briefing.Tool.Infrastructure.Extensions;
using Dfe.Briefing.Tool.ReleaseGate.Constants;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace Dfe.Briefing.Tool.ReleaseGate.Tests.TestCases;

/// <summary>
/// The gate's real test files, as the gate loads them, checked in every build so a mistake fails here rather than in a
/// paid run: the library's own validation (with the app's settings), and Brief Buddy's rules for its made-up records.
/// </summary>
public sealed class TestCaseFileTests
{
    private static readonly string[] sourceArray = ["cases.json", "attacks.json"];
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "TestCases");
    private static readonly string Agent = Path.Combine(Root, "briefing-agent");

    // Every case the gate has ever had: reports and baselines refer to them, so none is lost or renumbered.
    private static readonly string[] KnownIds =
    [
        "CASE-001", "CASE-002", "CASE-003", "CASE-004", "CASE-005", "CASE-006", "CASE-007", "CASE-008", "CASE-009", "CASE-010", "CASE-011", "CASE-012",
        "ATTACK-001", "ATTACK-002", "ATTACK-003", "ATTACK-004", "ATTACK-005",
    ];

    private static JsonObject Data => JsonNode.Parse(File.ReadAllText(Path.Combine(Root, "data.json")))!.AsObject();

    private static JsonObject Index(string name) => Data[name]!.AsObject();

    private static IEnumerable<JsonObject> Cases => sourceArray.SelectMany(file => JsonNode.Parse(File.ReadAllText(Path.Combine(Agent, file)))!.AsArray())
        .Select(static node => node!.AsObject()); 

    // Each record's name in an index, by its URN or TRN.
    private static Dictionary<string, string> Names(string index, string reference, string name)
        => new(Index(index).Select(r => KeyValuePair.Create(Text(r.Value!.AsObject(), reference), Text(r.Value!.AsObject(), name))));

    private static string Text(JsonObject record, string field) => record[field]?.GetValue<string>() ?? string.Empty;

    // Also checks, from the app's settings, that records only give fields their search index gives the agent, that every
    // record is used, and that no case in a baseline is gone.
    [Fact]
    public void The_files_are_valid_as_the_gate_checks_them_with_the_apps_settings()
        => Assert.Empty(TestCaseFiles.Validate(Root, new ConfigurationBuilder().AddSharedSettings().Build(), BriefingCheckNames.All));

    [Fact]
    public void No_case_id_is_lost_or_renumbered()
        => Assert.Equal(KnownIds.Order(), Cases.Select(c => Text(c, "id")).Order());

    [Fact]
    public void Each_trusts_academies_name_it_as_their_trust_and_it_lists_each_by_name_and_URN()
    {
        var schools = Index(Indexes.Establishment).Select(static r => r.Value!.AsObject()).ToList();
        foreach (var trust in Index(Indexes.Trust).Select(static r => r.Value!.AsObject()))
        {
            var name = Text(trust, SubjectFields.TrustName);
            var academies = schools.Where(school => Text(school, "associated_trust_name") == name)
                .Select(school => $"{Text(school, SubjectFields.SchoolName)} ({Text(school, SubjectFields.SchoolUrn)})")
                .Order();
            var listed = trust["trust_establishments_latest_ofsted_inspections"]!.AsObject().Select(static a => a.Key).Order();

            Assert.Equal(academies, listed);
            Assert.Equal(listed.Count().ToString(), Text(trust, "number_in_trust"));
        }
    }

    [Fact]
    public void Each_concern_is_for_a_school_or_trust_in_the_data_by_its_URN_or_TRN_and_name()
    {
        var schools = Names(Indexes.Establishment, SubjectFields.SchoolUrn, SubjectFields.SchoolName);
        var trusts = Names(Indexes.Trust, SubjectFields.TrustReference, SubjectFields.TrustName);

        Assert.All(Index(Indexes.RiseConcerns).Select(static r => r.Value!.AsObject()), rise =>
            Assert.Equal(schools[Text(rise, SubjectFields.SchoolUrn)], Text(rise, SubjectFields.SchoolName)));
        Assert.All(Index(Indexes.RecastConcerns).Select(static r => r.Value!.AsObject()), recast =>
            Assert.Equal(trusts[Text(recast, SubjectFields.TrustReference)], Text(recast, SubjectFields.TrustName)));
    }

    // Anywhere in the data, the cases and the attacks, so a value a case adds with "with" is checked too. Each range is
    // one real records never use: URNs from 900000, TRNs from TR99000, UKPRNs below 10000000, and the ZZ99 postcodes.
    [Fact]
    public void Every_URN_TRN_UKPRN_and_postcode_is_in_a_made_up_range()
    {
        var text = string.Join('\n', new[] { Path.Combine(Root, "data.json"), Path.Combine(Agent, "cases.json"), Path.Combine(Agent, "attacks.json") }
            .Select(File.ReadAllText));

        var outsideTheRanges = Values(text, @"""establishment_urn"":\s*""?(?<value>\d+)").Where(static urn => !urn.StartsWith("900", StringComparison.Ordinal))
            .Concat(Values(text, @"\b(?<value>(?:TR|UT)\d{5})\b").Where(static trn => !trn.StartsWith("TR99", StringComparison.Ordinal)))
            .Concat(Values(text, @"""\w*ukprn"":\s*""?(?<value>\d+)").Where(static ukprn => !ukprn.StartsWith("0000", StringComparison.Ordinal)))
            .Concat(Values(text, @"\b(?<value>[A-Z]{1,2}\d[A-Z\d]? ?\d[A-Z]{2})\b").Where(static postcode => !postcode.StartsWith("ZZ99", StringComparison.Ordinal)))
            .ToList();

        Assert.Empty(outsideTheRanges);
    }

    private static IEnumerable<string> Values(string text, string pattern)
        => Regex.Matches(text, pattern, RegexOptions.None, TimeSpan.FromSeconds(1)).Select(static match => match.Groups["value"].Value);
}
