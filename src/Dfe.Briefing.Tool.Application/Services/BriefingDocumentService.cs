using Dfe.Briefing.Tool.Application.Documents;
using Dfe.Briefing.Tool.Application.Services.Interfaces;
using Dfe.Briefing.Tool.Domain.Enums;
using Dfe.Briefing.Tool.Domain.ValueObjects.Documents;

namespace Dfe.Briefing.Tool.Application.Services;

/// <summary>
/// Generates a summary or its further context as a Word document, under a title naming the school or trust, saved
/// under a name a file can hold.
/// </summary>
public sealed class BriefingDocumentService : IBriefingDocumentService
{
    /// <summary>The media type of the Word documents it generates.</summary>
    public const string WordContentType = BriefingWordDocument.ContentType;

    // Characters a file name can't hold on Windows, where most people will save it.
    private const string FileNameUnsafeCharacters = "\\/:*?\"<>|";

    public BriefingDownload Create(string subjectName, BriefingDocumentKind kind, string html, DateOnly generatedOn)
    {
        ArgumentNullException.ThrowIfNull(subjectName);
        ArgumentNullException.ThrowIfNull(html);

        var title = kind == BriefingDocumentKind.FurtherContext
            ? $"Brief Buddy further context for {subjectName}"
            : $"Brief Buddy summary of {subjectName}";

        var content = BriefingWordDocument.Create(new BriefingDocument(title, html, kind));
        return new BriefingDownload(content, WordContentType, FileName(subjectName, kind, generatedOn));
    }

    private static string FileName(string subjectName, BriefingDocumentKind kind, DateOnly generatedOn)
    {
        var safeName = string.Concat(subjectName.Select(c => FileNameUnsafeCharacters.Contains(c) || char.IsControl(c) ? '-' : c)).Trim();
        var what = kind == BriefingDocumentKind.FurtherContext ? "further context" : "summary";
        return $"Brief Buddy {what} - {safeName} - {generatedOn:yyyy-MM-dd}.docx";
    }
}
