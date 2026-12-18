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
    /// trust's lists and tables added, the briefing presented, the academies put in order, and the RECAST Trust overview
    /// link added.
    /// </summary>
    public string? Shown(IBriefingBuilder builder, string answer)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var evidence = builder.BuildBriefingEvidence(Parameters, Records);
        var briefing = builder.OrderAcademies(builder.PresentBriefing(builder.AddTrustTables(answer, Parameters, evidence)), Parameters, Records);
        return builder.AddRecastTrustOverviewLink(briefing, Parameters, Records);
    }

    // One index's records as its search gives them, numbered from 1, as the library renders evidence. As the search
    // does, a record's first full web address is taken out of its text and given as its source's link, so the agent
    // never sees it; only a record with one is given a source, so a set without web addresses is as it was.
    private static ContextResult Set(IReadOnlyList<TestRecord> records, string index)
    {
        var found = records.Where(record => record.Index == index).Select(WithoutLink).ToList();
        if (TestEvidence.Render([.. found.Select(entry => entry.Record)]) is not { } text)
            return new ContextResult(string.Empty, HasEvidence: false);

        return new ContextResult(text, HasEvidence: true)
        {
            Sources = [.. found.Select((entry, position) => (entry, Number: position + 1))
                .Where(item => item.entry.Link is not null)
                .Select(item => new EvidenceSource(item.Number, item.entry.Record.Name, item.entry.Link))]
        };
    }

    // The record without its first field whose whole value is an http or https address, and that address.
    private static (TestRecord Record, Uri? Link) WithoutLink(TestRecord record)
    {
        foreach (var (field, value) in record.Fields)
        {
            if (value is null || !IsWebAddress(TestEvidence.Text(value), out var link))
                continue;

            var fields = record.Fields.DeepClone().AsObject();
            fields.Remove(field);
            return (new TestRecord(record.Name, record.Index, fields), link);
        }

        return (record, null);
    }

    private static bool IsWebAddress(string text, out Uri? link)
    {
        var trimmed = text.Trim();
        link = !trimmed.Any(char.IsWhiteSpace) && Uri.TryCreate(trimmed, UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttps || address.Scheme == Uri.UriSchemeHttp)
            ? address
            : null;
        return link is not null;
    }

    private static string Field(TestRecord record, string field) => TestEvidence.Text(record.Fields[field]);
}
