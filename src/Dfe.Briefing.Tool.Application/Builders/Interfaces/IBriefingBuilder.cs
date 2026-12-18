using Dfe.Briefing.Tool.Domain.ValueObjects;
using Dfe.Briefing.Tool.Domain.ValueObjects.Requests;
using GovUK.Dfe.AI.Agents.Tools;
using GovUK.Dfe.AI.Agents.ValueObjects;

namespace Dfe.Briefing.Tool.Application.Builders.Interfaces;

/// <summary>
/// Builds and formats briefing prompts, evidence, and related web-search content for school or trust briefings.
/// </summary>
public interface IBriefingBuilder
{
    /// <summary>
    /// Builds an AI result that indicates no supporting evidence was found for the briefing request.
    /// </summary>
    /// <param name="parameters">Input values used to construct the no-evidence briefing result.</param>
    /// <returns>An <see cref="AIResult"/> representing a no-evidence outcome for the requested briefing.</returns>
    AIResult BuildNoEvidenceResult(BriefingParameters parameters);

    /// <summary>
    /// Builds the prompt text used to generate a briefing.
    /// </summary>
    /// <param name="parameters">Contains the inputs required to compose the briefing prompt.</param>
    /// <returns>A formatted prompt string for briefing generation.</returns>
    string BuildBriefingPrompt(BriefingParameters parameters);

    /// <summary>
    /// Builds briefing evidence from the supplied parameters and records.
    /// </summary>
    /// <param name="parameters">Configuration and options that define how briefing evidence is assembled.</param>
    /// <param name="records">Source briefing records used to produce the evidence.</param>
    /// <returns>An <see cref="AgentEvidence"/> instance containing the assembled briefing evidence.</returns>
    AgentEvidence BuildBriefingEvidence(BriefingParameters parameters, BriefingRecords records);

    /// <summary>
    /// The evidence the briefing agent is sent: for a trust, <paramref name="evidence"/> without each academy's full
    /// inspection history, which the trust template doesn't use; a school's evidence as it is. Every record keeps its
    /// number, so the agent's citations still match <paramref name="evidence"/>'s sources.
    /// </summary>
    /// <param name="parameters">The school or trust the briefing is about.</param>
    /// <param name="evidence">The full evidence, from <see cref="BuildBriefingEvidence"/>.</param>
    /// <returns>The evidence to send to the briefing agent.</returns>
    AgentEvidence ForAgent(BriefingParameters parameters, AgentEvidence evidence);

    /// <summary>
    /// Builds a web search instruction string for a briefing request.
    /// </summary>
    /// <param name="parameters">Contains the briefing options used to compose the search instruction.</param>
    /// <param name="city">Specifies the city to scope the search, or <see langword="null"/> to leave location unspecified.</param>
    /// <returns>A formatted instruction string for use in web search.</returns>
    string BuildWebSearchInstruction(BriefingParameters parameters, string? city);

    /// <summary>
    /// Builds an <c>AgentSpec</c> for a web search agent using the provided tools.
    /// </summary>
    /// <param name="tools">Tools to include in the agent specification.</param>
    /// <returns>An <c>AgentSpec</c> configured for web search.</returns>
    AgentSpec BuildWebSearchAgentSpec(IReadOnlyList<AgentTool> tools);

    /// <summary>
    /// Builds a web-search evidence payload from the provided briefing.
    /// </summary>
    /// <param name="briefing">Briefing text used to derive web-search evidence.</param>
    /// <returns>A string containing the generated web-search evidence.</returns>
    string BuildWebSearchEvidence(string briefing);

    /// <summary>
    /// Builds a news findings section from web search results and briefing options.
    /// </summary>
    /// <param name="webSearchResult">Web search result data used to derive news findings.</param>
    /// <param name="parameters">Briefing settings that control how findings are selected and formatted.</param>
    /// <param name="website">Optional website to scope or prioritize findings; null uses all available sources.</param>
    /// <returns>A formatted string containing the generated news findings.</returns>
    string BuildNewsFindings(AgentResult webSearchResult, BriefingParameters parameters, string? website);

    /// <summary>
    /// Determines whether a briefing contains a news section.
    /// </summary>
    /// <param name="briefing">The briefing text to evaluate for a news section.</param>
    /// <returns><see langword="true"/> if the briefing contains a news section; otherwise, <see langword="false"/>.</returns>
    bool HasNewsSection(string briefing);

    /// <summary>
    /// Removes the background section from a briefing.
    /// </summary>
    /// <param name="briefing">Briefing text that may include a background section.</param>
    /// <returns>Briefing text with the background section removed, or <see langword="null"/> when <paramref name="briefing"/> is
    /// <see langword="null"/>.</returns>
    string? RemoveBackgroundSection(string? briefing);

    /// <summary>
    /// Removes empty sections from briefing text.
    /// </summary>
    /// <param name="briefing">Briefing text to process.</param>
    /// <returns>Briefing text with empty sections removed, or <see langword="null"/> when <paramref name="briefing"/> is <see
    /// langword="null"/>.</returns>
    string? RemoveEmptySections(string? briefing);

    /// <summary>
    /// Presents the briefing a user sees from the briefing agent's answer.
    /// </summary>
    /// <param name="output">The briefing agent's answer.</param>
    /// <returns>The briefing as shown, or <see langword="null" /> when <paramref name="output"/> is <see langword="null" />.</returns>
    string? PresentBriefing(string? output);

    /// <summary>
    /// Finds the town a later web search is focused on, from the subject's own records: the town in its address, else its
    /// local authority (for a trust, the one its academies all share).
    /// </summary>
    /// <param name="parameters">The school or trust the briefing is about.</param>
    /// <param name="records">The records the briefing was written from.</param>
    /// <returns>The town, or <see langword="null" /> when the records give neither, so the web search uses its default location.</returns>
    string? FindTown(BriefingParameters parameters, BriefingRecords records);

    /// <summary>
    /// For a trust, puts the academy bullets in the Ofsted summary, KS2 summary, KS4 summary and Attendance sections in
    /// the order worked out from the records: most serious Ofsted outcome first, then highest result, and highest overall
    /// absence first. A school's briefing is returned as it is.
    /// </summary>
    /// <param name="briefing">The briefing as shown.</param>
    /// <param name="parameters">The school or trust the briefing is about.</param>
    /// <param name="records">The records the briefing was written from.</param>
    /// <returns>The briefing with its academy bullets in order.</returns>
    string? OrderAcademies(string? briefing, BriefingParameters parameters, BriefingRecords records);

    /// <summary>
    /// For a trust, writes the Academies in the trust list and the Ofsted, KS2 and KS4 tables in code, from every
    /// academy's record in the evidence the agent was given, under the headings the agent wrote. A school's briefing is
    /// returned as it is.
    /// </summary>
    /// <param name="output">The briefing agent's answer.</param>
    /// <param name="parameters">The school or trust the briefing is about.</param>
    /// <param name="evidence">The evidence the agent was given.</param>
    /// <returns>The briefing with the trust's lists and tables.</returns>
    string? AddTrustTables(string? output, BriefingParameters parameters, AgentEvidence evidence);

    /// <summary>
    /// For a trust with a live RECAST case, adds the "RECAST Trust overview link" at the end of the Live cases in its
    /// RECAST cases section, to the address its RECAST records give. A school's briefing, or a trust's with no live case or
    /// no address, is returned as it is.
    /// </summary>
    /// <param name="briefing">The briefing as shown.</param>
    /// <param name="parameters">The school or trust the briefing is about.</param>
    /// <param name="records">The records the briefing was written from.</param>
    /// <returns>The briefing with the RECAST Trust overview link, when it has one.</returns>
    string? AddRecastTrustOverviewLink(string? briefing, BriefingParameters parameters, BriefingRecords records);
}
