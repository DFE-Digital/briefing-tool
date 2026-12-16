namespace Dfe.Briefing.Tool.Domain.ValueObjects.Documents;

/// <summary>A document ready to download: its content, its content type and the name to save it under.</summary>
/// <param name="Content">The document's bytes.</param>
/// <param name="ContentType">Its media type, for the response.</param>
/// <param name="FileName">The name the browser saves it under.</param>
public sealed record BriefingDownload(byte[] Content, string ContentType, string FileName);
