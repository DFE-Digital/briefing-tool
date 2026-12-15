using Dfe.Briefing.Tool.Application.Builders.Interfaces;
using Dfe.Briefing.Tool.Domain.ValueObjects;
using Dfe.Briefing.Tool.Domain.ValueObjects.Requests;
using Dfe.Briefing.Tool.ReleaseGate.Constants;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;
using GovUK.Dfe.AI.Agents.ValueObjects;

namespace Dfe.Briefing.Tool.ReleaseGate.Checks;

/// <summary>
/// A test case's records as the app's searches would give them: who the briefing is about, and its records by set. The
/// first record is the subject: a school (<c>establishment_index</c>) or a trust (<c>trust_index</c>).
/// </summary>
/// <param name="Parameters">Who the briefing is about.</param>
/// <param name="Records">The subject's records, the related ones (its trust, or a trust's academies), and the concerns.</param>
internal sealed record TestBriefing(BriefingParameters Parameters, BriefingRecords Records)
{
    /// <summary>The briefing <paramref name="records"/> are for; null when there are none, or the first isn't a school or trust.</summary>
    public static TestBriefing? From(IReadOnlyList<TestRecord> records)
    {
        if (records is not [var subject, ..])
            return null;

        var isTrust = subject.Index == Indexes.Trust;
        if (!isTrust && subject.Index != Indexes.Establishment)
            return null;

        var parameters = new BriefingParameters(
            Field(subject, isTrust ? SubjectFields.TrustReference : SubjectFields.SchoolUrn),
            Field(subject, isTrust ? SubjectFields.TrustName : SubjectFields.SchoolName),
            isTrust);
        var schools = Set(records, Indexes.Establishment);
        var trusts = Set(records, Indexes.Trust);
        return new TestBriefing(parameters, new BriefingRecords(
            isTrust ? trusts : schools,
            isTrust ? schools : trusts,
            Set(records, Indexes.RiseConcerns),
            Set(records, Indexes.RecastConcerns)));
    }

    /// <summary>
    /// <paramref name="answer"/> as the person sees it, after the app's own steps, as BriefingOrchestrator runs them: the
    /// trust's lists and tables added, the briefing presented, and the academies put in order.
    /// </summary>
    public string? Shown(IBriefingBuilder builder, string answer)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var evidence = builder.BuildBriefingEvidence(Parameters, Records);
        return builder.OrderAcademies(builder.PresentBriefing(builder.AddTrustTables(answer, Parameters, evidence)), Parameters, Records);
    }

    // One index's records as its search gives them, numbered from 1, as the library renders evidence.
    private static ContextResult Set(IReadOnlyList<TestRecord> records, string index)
        => TestEvidence.Render([.. records.Where(record => record.Index == index)]) is { } text
            ? new ContextResult(text, HasEvidence: true)
            : new ContextResult(string.Empty, HasEvidence: false);

    private static string Field(TestRecord record, string field) => TestEvidence.Text(record.Fields[field]);
}
