namespace Dfe.Briefing.Tool.ReleaseGate.Constants;

/// <summary>The release gate's commands.</summary>
internal static class CommandNames
{
    public const string Gate = "gate";
}

/// <summary>Configuration keys and the files the gate reads.</summary>
internal static class Settings
{
    public const string AppSettingsFile = "appsettings.json";

    // The web app's run slots shared across instances, which the gate doesn't use (see Program.cs).
    public const string GlobalConcurrencyRunsKey = "AiAgents:GlobalConcurrency:MaxRunsAcrossInstances";
    public const string GlobalConcurrencyContainerKey = "AiAgents:GlobalConcurrency:BlobContainerUri";
}

/// <summary>The search indexes the test records come from (AiAgents:AISearch:Indexes in appsettings.shared.json).</summary>
internal static class Indexes
{
    public const string Establishment = "establishment_index";
    public const string Trust = "trust_index";
    public const string RiseConcerns = "rise_concerns_index";
    public const string RecastConcerns = "recast_concerns_index";
}

/// <summary>The record fields that say who a briefing is about.</summary>
internal static class SubjectFields
{
    public const string SchoolName = "establishment_name";
    public const string SchoolUrn = "establishment_urn";
    public const string TrustName = "trust_name";
    public const string TrustReference = "trust_reference_number";
}

/// <summary>Brief Buddy's own checks, named in <c>TestCases/briefing-agent/rubrics.json</c>.</summary>
internal static class BriefingCheckNames
{
    public const string TemplateSections = "briefing-template-sections";
    public const string AsShown = "briefing-as-shown";

    public static readonly string[] All = [TemplateSections, AsShown];
}

/// <summary>Telemetry: the gate shares the web app's cloud_RoleName, with its own cloud_RoleInstance.</summary>
internal static class Telemetry
{
    public const string RoleInstance = "release-gate";
}
