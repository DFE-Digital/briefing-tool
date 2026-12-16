using Dfe.Briefing.Tool.Domain.Enums;
using Dfe.Briefing.Tool.Domain.ValueObjects.Documents;

namespace Dfe.Briefing.Tool.Application.Services.Interfaces;

/// <summary>Generates the Word document a summary or its further context downloads as.</summary>
public interface IBriefingDocumentService
{
    /// <summary>
    /// Generates the Word document of <paramref name="html"/>, laid out as the page shows it, titled with
    /// <paramref name="subjectName"/>.
    /// </summary>
    /// <param name="subjectName">The school's or trust's name, from its record.</param>
    /// <param name="kind">Whether it's the summary or its further context.</param>
    /// <param name="html">The summary or further context as the page shows it: its sanitized HTML.</param>
    /// <param name="generatedOn">When the summary was generated, for the file's name.</param>
    BriefingDownload Create(string subjectName, BriefingDocumentKind kind, string html, DateOnly generatedOn);
}
