namespace Dfe.Briefing.Tool.Domain.ValueObjects;

/// <summary>What a briefing document holds: the summary, or the further context the web search found.</summary>
public enum BriefingDocumentKind
{
    Summary,
    FurtherContext,
}

/// <summary>A summary or its further context, to download as a document laid out as the page shows it.</summary>
/// <param name="Title">The document's title, which it starts with: "Brief Buddy summary of" the school or trust, for example.</param>
/// <param name="Html">The content as the page shows it: the sanitized HTML of the summary or further context.</param>
/// <param name="Kind">Further context numbers its sections, as the page does.</param>
public sealed record BriefingDocument(string Title, string Html, BriefingDocumentKind Kind);
