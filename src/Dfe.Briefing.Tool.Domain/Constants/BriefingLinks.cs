namespace Dfe.Briefing.Tool.Domain.Constants;

/// <summary>
/// The text of the links the app adds to a briefing itself. The page keeps each one where it is, as a link, rather than
/// collecting it into the References like a citation, so the briefing and its Word download both show it.
/// </summary>
public static class BriefingLinks
{
    /// <summary>A trust's overview in RECAST, added under its live RECAST cases.</summary>
    public const string RecastTrustOverview = "RECAST Trust overview link";
}
