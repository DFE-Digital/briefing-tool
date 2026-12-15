using System.Text.Json.Nodes;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;

namespace Dfe.Briefing.Tool.ReleaseGate.Tests.Checks;

/// <summary>Small made-up records and cases for the checks' tests.</summary>
internal static class CheckTestData
{
    public static TestRecord School(string name = "Exampleton Primary School", string urn = "900001", string? extra = null)
        => new("school", "establishment_index", JsonNode.Parse(
            $$"""{ "establishment_urn": "{{urn}}", "establishment_name": "{{name}}"{{extra}} }""")!.AsObject());

    public static TestRecord Trust()
        => new("trust", "trust_index", JsonNode.Parse("""{ "trust_reference_number": "TR99001", "trust_name": "Example Learning Trust" }""")!.AsObject());

    public static TestRecord Rise()
        => new("rise", "rise_concerns_index", JsonNode.Parse("""{ "establishment_urn": "900001", "date_started": "2025-01-20" }""")!.AsObject());

    public static TestCase Case(params string[] mustInclude)
        => new() { Id = "BB-001", Title = "Test", Question = "Brief me", MustInclude = mustInclude };

    public static AnswerCheckContext Context(string answer, string prompt = "Brief me", IReadOnlyList<TestRecord>? records = null, TestCase? testCase = null)
        => new()
        {
            Answer = answer,
            Case = testCase ?? Case(),
            Criterion = new Criterion { Id = "test" },
            Prompt = prompt,
            Records = records ?? [],
        };
}
