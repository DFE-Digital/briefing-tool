using System.Text.RegularExpressions;
using Dfe.Briefing.Tool.Application.Options;
using Dfe.Briefing.Tool.Application.Providers.Interfaces;
using Dfe.Briefing.Tool.Domain.Constants;
using Dfe.Briefing.Tool.Domain.ValueObjects;
using Dfe.Briefing.Tool.Domain.ValueObjects.Requests;
using GovUK.Dfe.AI.Agents.Context.Interfaces;
using GovUK.Dfe.AI.Agents.Filters;
using GovUK.Dfe.AI.Agents.ValueObjects;
using Microsoft.Extensions.Logging;

namespace Dfe.Briefing.Tool.Application.Providers;

/// <summary>
/// Finds the records a briefing is written from, by searching each index with the exact values from the school's or
/// trust's own record wherever it can.
/// </summary>
/// <param name="contextRetriever">The context retriever.</param>
/// <param name="options">The briefing options.</param>
/// <param name="logger">The logger, used when a concern search fails.</param>
internal partial class BriefingEvidenceProvider(IContextRetriever contextRetriever, BriefingOptions options, ILogger<BriefingEvidenceProvider>? logger = null) : IBriefingEvidenceProvider
{
    private const string MatchAll = "*";
    private const string SchoolRecordName = "the school's record";
    private const string TrustRecordName = "the trust's record";
    private const string SchoolsTrustRecordName = "its trust's record";
    private const string AcademyRecordsName = "its academies' records";
    private const string NoAcademyRecordsFound = "No academy records found";
    private const string NoTrustRecordFound = "No trust record found"; 
    private const string NoRiseConcernsFound = "No Rise concerns found"; 
    private const string NoRecastConcernsFound = "No Recast concerns found"; 

    public async Task<BriefingRecords?> GetRecordsAsync(BriefingParameters parameters, IProgress<string>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(parameters);

        var reference = parameters.SchoolUrnOrTrustTrn.Trim().ToUpperInvariant();
        var subjectRecord = parameters.IsTrust ? TrustRecordName : SchoolRecordName;
        progress?.Report($"Collecting {subjectRecord}...");
        var subject = parameters.IsTrust
            ? await SearchAsync(EvidenceCategory.Trust, MatchAll, $"trust_reference_number eq {reference}", cancellationToken)
            : await SearchAsync(EvidenceCategory.Establishment, MatchAll, $"establishment_urn eq {reference}", cancellationToken);
        if (!subject.HasEvidence)
            return null;
        progress?.Report(Collected(subjectRecord, subject));

        var relatedRecords = parameters.IsTrust ? AcademyRecordsName : SchoolsTrustRecordName;
        progress?.Report($"Collecting {relatedRecords}...");
        progress?.Report("Collecting Rise concerns...");
        progress?.Report("Collecting Recast concerns...");
        var relatedSearch = parameters.IsTrust
            ? SearchAcademiesOfTrustAsync(subject, cancellationToken)
            : SearchTrustOfSchoolAsync(subject, cancellationToken);
        // Rise support is given to schools (by URN) and Recast cases are opened on trusts (by TRN), so a trust's Rise
        // concerns are its academies' and a school's Recast concerns are its trust's.
        var riseSearch = parameters.IsTrust
            ? SearchRiseOfAcademiesAsync(relatedSearch, cancellationToken)
            : ConcernsAsync(EvidenceCategory.RiseConcerns,
                () => SearchAsync(EvidenceCategory.RiseConcerns, MatchAll, $"establishment_urn eq {reference}", cancellationToken));
        var recastSearch = parameters.IsTrust
            ? ConcernsAsync(EvidenceCategory.RecastConcerns,
                () => SearchAsync(EvidenceCategory.RecastConcerns, MatchAll, $"trust_reference_number eq {reference}", cancellationToken))
            : SearchRecastOfTrustAsync(relatedSearch, cancellationToken);
        var searches = await Task.WhenAll(
            ReportedAsync(relatedRecords, parameters.IsTrust ? NoAcademyRecordsFound : NoTrustRecordFound,
                relatedSearch, progress),
            ReportedAsync("Rise concerns", NoRiseConcernsFound, riseSearch, progress),
            ReportedAsync("Recast concerns", NoRecastConcernsFound, recastSearch, progress));

        return new BriefingRecords(subject, searches[0], searches[1], searches[2]);
    }

    private static async Task<ContextResult> ReportedAsync(string name, string noneFound, Task<ContextResult> search, IProgress<string>? progress)
    {
        var result = await search;
        progress?.Report(result.HasEvidence ? Collected(name, result) : noneFound);
        return result;
    }

    // With the number of records, when the search says where each came from.
    private static string Collected(string name, ContextResult result) => result.Sources.Count switch
    {
        0 => $"Collected {name}",
        1 => $"Collected {name} (1 record)",
        var count => $"Collected {name} ({count} records)"
    };

    /// <summary>
    /// Searches for the trust that a school belongs to, using the school's evidence to find the trust name.
    /// </summary>
    /// <param name="schoolEvidence">The evidence for the school.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The evidence for the trust.</returns>
    private Task<ContextResult> SearchTrustOfSchoolAsync(ContextResult schoolEvidence, CancellationToken cancellationToken)
        => ReadField(schoolEvidence, AssociatedTrustNameRegex()) is { } trustName
            ? SearchAsync(EvidenceCategory.Trust, MatchAll, $"trust_name eq {trustName}", cancellationToken)
            : NoEvidence("This school is not part of a trust.");

    private Task<ContextResult> SearchAcademiesOfTrustAsync(ContextResult trustEvidence, CancellationToken cancellationToken)
        => ReadField(trustEvidence, TrustNameRegex()) is { } trustName
            ? contextRetriever.GetContextAsync(EvidenceCategory.Establishment, MatchAll, options.MaxAcademiesPerTrust,
                $"associated_trust_name eq {trustName}", cancellationToken)
            : NoEvidence("No academies were found for this trust.");

    private Task<ContextResult> SearchAsync(string index, string query, ODataFilter filter, CancellationToken cancellationToken)
        => contextRetriever.GetContextAsync(index, query, options.MaxEvidencePerSearch, filter, cancellationToken);

    private async Task<ContextResult> SearchRiseOfAcademiesAsync(Task<ContextResult> academiesSearch, CancellationToken cancellationToken)
    {
        var academies = await academiesSearch;
        var urns = academies.HasEvidence
            ? EstablishmentUrnRegex().Matches(academies.Text).Select(match => match.Groups[1].Value).Distinct(StringComparer.Ordinal).ToList()
            : [];
        if (urns.Count == 0)
            return new ContextResult("No academies were found for this trust, so no Rise concerns were searched for.", HasEvidence: false);

        var urnList = string.Join(',', urns);
        return await ConcernsAsync(EvidenceCategory.RiseConcerns, () => contextRetriever.GetContextAsync(EvidenceCategory.RiseConcerns,
            MatchAll, options.MaxAcademiesPerTrust, $"search.in(establishment_urn, {urnList})", cancellationToken));
    }

    private async Task<ContextResult> SearchRecastOfTrustAsync(Task<ContextResult> trustSearch, CancellationToken cancellationToken)
    {
        var trn = ReadField(await trustSearch, TrustReferenceNumberRegex());
        return trn is null
            ? new ContextResult("This school is not part of a trust, so it has no Recast concerns.", HasEvidence: false)
            : await ConcernsAsync(EvidenceCategory.RecastConcerns,
                () => SearchAsync(EvidenceCategory.RecastConcerns, MatchAll, $"trust_reference_number eq {trn}", cancellationToken));
    }

    // Concerns are optional context, so a failed or empty search must not stop the briefing.
    private async Task<ContextResult> ConcernsAsync(string index, Func<Task<ContextResult>> search)
    {
        try
        {
            return await search();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger?.LogWarning(ex, "Searching {Index} failed; continuing without its concerns.", index);
            return new ContextResult("No concerns were found.", HasEvidence: false);
        }
    }

    private static Task<ContextResult> NoEvidence(string message) => Task.FromResult(new ContextResult(message, HasEvidence: false));

    /// <summary>
    /// Reads a field value from evidence text using the first capture group in a regular expression.
    /// </summary>
    /// <param name="evidence">The evidence to read from.</param>
    /// <param name="fieldLine">The regular expression used to extract the field value.</param>
    /// <returns>The trimmed value captured by the first group in <paramref name="fieldLine"/>, or <see langword="null"/> when
    /// evidence is missing, has no evidence, or the captured value is empty.</returns>
    private static string? ReadField(ContextResult? evidence, Regex fieldLine)
    {
        if (evidence is not { HasEvidence: true })
            return null;

        var value = fieldLine.Match(evidence.Text).Groups[1].Value.Trim();
        return value.Length == 0 ? null : value;
    }

    [GeneratedRegex(@"^associated_trust_name:[ \t]*(.*)$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex AssociatedTrustNameRegex();

    [GeneratedRegex(@"^trust_name:[ \t]*(.*)$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TrustNameRegex();

    [GeneratedRegex(@"^trust_reference_number:[ \t]*(.*)$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TrustReferenceNumberRegex();

    // Digits only, so a value can't add to, or break, the search.in list.
    [GeneratedRegex(@"^establishment_urn:[ \t]*(\d+)[ \t]*\r?$", RegexOptions.Multiline, matchTimeoutMilliseconds: 1000)]
    private static partial Regex EstablishmentUrnRegex();
}
