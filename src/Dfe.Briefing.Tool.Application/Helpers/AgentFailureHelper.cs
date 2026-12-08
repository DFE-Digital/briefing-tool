using System.ClientModel;

namespace Dfe.Briefing.Tool.Application.Helpers;

/// <summary>Tells apart why an agent run failed, so the person can be told what to do.</summary>
public static class AgentFailureHelper
{
    private const int TooManyRequests = 429;
    private const int PayloadTooLarge = 413;
    private const string DidNotFinishWithin = "did not finish within";

    // How the model's backend says the request was too big for it. Its gateway hides the reason and calls the request
    // "badly formatted"; the request is the agent library's own, so only its size and content vary between runs.
    private static readonly string[] TooLargeMessages = ["context_length_exceeded", "maximum context length", "badly formatted request body"];

    /// <summary>
    /// Whether the run failed because the model's gateway was still rate limiting it (HTTP 429) after the AI agent
    /// library's retries: the app is busy, so trying again in a few minutes will usually work.
    /// </summary>
    public static bool IsRateLimited(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is ClientResultException { Status: TooManyRequests })
                return true;
        }

        return false;
    }

    /// <summary>Whether the run exceeded the configured agent run timeout.</summary>
    public static bool IsTimedOut(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is TimeoutException
                || current.Message.Contains(DidNotFinishWithin, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Whether the run failed because the request was likely too big for the model: more evidence than it accepts. Trying
    /// again won't help.
    /// </summary>
    public static bool IsRequestTooLarge(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is ClientResultException { Status: PayloadTooLarge } || HasTooLargeMessage(current.Message))
                return true;
        }

        return false;
    }

    private static bool HasTooLargeMessage(string message)
        => Array.Exists(TooLargeMessages, tooLarge => message.Contains(tooLarge, StringComparison.OrdinalIgnoreCase));
}
