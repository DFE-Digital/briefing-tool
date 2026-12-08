namespace Dfe.Briefing.Tool.Application.Builders;

/// <summary>
/// How each set of records is labelled in the briefing agent's evidence; its prompt names them, so they're constants.
/// </summary>
public static class EvidenceLabels
{
    public const string SchoolRecord = "School record";
    public const string SchoolsTrustRecord = "Its trust's record";
    public const string TrustRecord = "Trust record";
    public const string AcademyRecords = "Its academies' records";
    public const string AcademyCounts = "Academy counts";
    public const string LatestInspections = "Latest Ofsted inspections";
    public const string KeyStageResults = "Key stage results";
    public const string RiseConcerns = "Rise concerns";
    public const string RecastConcerns = "Recast concerns";
    public const string NoRecords = "No records were found.";
}
