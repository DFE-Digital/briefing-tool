using System.ClientModel;
using System.ClientModel.Primitives;
using Dfe.Briefing.Tool.Application.Helpers;
using Xunit;

namespace Dfe.Briefing.Tool.Application.Tests.Helpers;

public sealed class AgentFailureHelperTests
{
    // The AI agent library wraps the client's failure: InvalidOperationException("…rate limit…", ClientResultException).
    [Theory]
    [InlineData(429, true)]
    [InlineData(500, false)]
    [InlineData(400, false)]
    public void IsRateLimited_FindsTheGatewaysStatus_InsideTheLibrarysException(int status, bool rateLimited)
    {
        var failure = new InvalidOperationException("Agent 'briefing-agent' failed.", new ClientResultException(new FakeResponse(status)));

        Assert.Equal(rateLimited, AgentFailureHelper.IsRateLimited(failure));
    }

    [Fact]
    public void IsRateLimited_IsFalse_ForAFailureWithNoStatus()
    {
        Assert.False(AgentFailureHelper.IsRateLimited(new TimeoutException("Agent 'briefing-agent' did not finish.")));
        Assert.False(AgentFailureHelper.IsRateLimited(null));
    }

    [Fact]
    public void IsTimedOut_FindsTimeoutExceptionOrLibraryMessage()
    {
        Assert.True(AgentFailureHelper.IsTimedOut(new TimeoutException()));
        Assert.True(AgentFailureHelper.IsTimedOut(
            new InvalidOperationException("outer", new InvalidOperationException("Agent 'briefing-agent' did not finish within 360 seconds."))));
        Assert.False(AgentFailureHelper.IsTimedOut(new InvalidOperationException("boom")));
        Assert.False(AgentFailureHelper.IsTimedOut(null));
    }

    // The gateway's words for a request too big for gpt-5.1, as a United Learning Trust briefing got.
    private const string GatewayBadRequest =
        "Received 400 status code from model ModelGateway response: Error from OpenAI backend. This might be due to a badly formatted request body.";

    [Theory]
    [InlineData(GatewayBadRequest)]
    [InlineData("This model's maximum context length is 272000 tokens.")]
    [InlineData("code: context_length_exceeded")]
    public void IsRequestTooLarge_FindsTheBackendsWords_InsideTheLibrarysException(string message)
        => Assert.True(AgentFailureHelper.IsRequestTooLarge(
            new InvalidOperationException("Agent 'briefing-agent' failed.", new ClientResultException(message, new FakeResponse(400)))));

    [Fact]
    public void IsRequestTooLarge_FindsAPayloadTooLargeStatus()
        => Assert.True(AgentFailureHelper.IsRequestTooLarge(
            new InvalidOperationException("Agent 'briefing-agent' failed.", new ClientResultException(new FakeResponse(413)))));

    [Fact]
    public void IsRequestTooLarge_IsFalse_ForAnyOtherFailure()
    {
        Assert.False(AgentFailureHelper.IsRequestTooLarge(new InvalidOperationException("outer", new ClientResultException(new FakeResponse(400)))));
        Assert.False(AgentFailureHelper.IsRequestTooLarge(new InvalidOperationException("outer", new ClientResultException(new FakeResponse(429)))));
        Assert.False(AgentFailureHelper.IsRequestTooLarge(new TimeoutException("Agent 'briefing-agent' did not finish within 360 seconds.")));
        Assert.False(AgentFailureHelper.IsRequestTooLarge(null));
    }

    private sealed class FakeResponse(int status) : PipelineResponse
    {
        public override int Status => status;
        public override string ReasonPhrase => string.Empty;
        public override Stream? ContentStream { get; set; }
        public override BinaryData Content => BinaryData.Empty;
        public override BinaryData BufferContent(CancellationToken cancellationToken = default) => BinaryData.Empty;
        public override ValueTask<BinaryData> BufferContentAsync(CancellationToken cancellationToken = default) => ValueTask.FromResult(BinaryData.Empty);
        protected override PipelineResponseHeaders HeadersCore => throw new NotSupportedException();
        public override void Dispose() { }
    }
}
