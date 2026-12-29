using System.Net;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LocalOutcomeTests
{
    private static readonly Broken FailedSession = new Broken("The session ended with an error.");

    private static readonly Completed FinishedSession = new Completed("Done");

    [Fact]
    public async Task Assert_a_rejected_tool_call_is_a_model_error()
    {
        ProxyUsage usage = await AskAsync(
            new ErrorAnswer(HttpStatusCode.InternalServerError, "error parsing tool call: raw='{'"));

        SessionOutcome outcome = LocalOutcome.Of(FailedSession, usage, isServerUp: true);

        Assert.Equal(new ModelFailed(FailReason.ModelError), outcome);
    }

    [Fact]
    public async Task Assert_an_error_of_a_server_that_cannot_load_the_model_stops()
    {
        ProxyUsage usage = await AskAsync(new ErrorAnswer(HttpStatusCode.InternalServerError, "unable to load model"));

        SessionOutcome outcome = LocalOutcome.Of(FailedSession, usage, isServerUp: false);

        Assert.IsType<Broken>(outcome);
    }

    [Fact]
    public async Task Assert_a_wrapper_failing_after_good_answers_is_a_wrapper_error()
    {
        ProxyUsage usage = await AskAsync(new TextAnswer("Done"));

        SessionOutcome outcome = LocalOutcome.Of(FailedSession, usage, isServerUp: true);

        Assert.Equal(new ModelFailed(FailReason.WrapperError), outcome);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Assert_a_wrapper_failing_before_any_answer_stops(int requests)
    {
        ProxyUsage usage = ProxyUsage.None with { Requests = requests };

        Assert.Equal(FailedSession, LocalOutcome.Of(FailedSession, usage, isServerUp: true));
    }

    [Fact]
    public void Assert_a_time_cap_during_the_first_answer_is_a_time_cap()
    {
        SessionOutcome silent = SessionOutcome.Of(MockSessions.CreateRun(new TimedOut(Output: "", Errors: "")));
        ProxyUsage usage = ProxyUsage.None with { Requests = 1 };

        Assert.Equal(new ModelFailed(FailReason.TimeCap), LocalOutcome.Of(silent, usage, isServerUp: true));
        Assert.Equal(silent, LocalOutcome.Of(silent, ProxyUsage.None, isServerUp: true));
        Assert.NotEqual(silent, LocalOutcome.Of(silent, usage, isServerUp: false));
    }

    [Fact]
    public async Task Assert_a_server_that_is_gone_stops()
    {
        MockModelServer server = await MockModelServer.StartAsync();
        Uri address = server.Address;
        await server.DisposeAsync();
        ProxySettings settings = new ProxySettings(
            address,
            new ModelChoice(MockModelServer.Model, "nothink"),
            MockModelServer.ContextSize,
            new NoCap());
        await using ModelProxy proxy = await ModelProxy.StartAsync(settings, port: 0);
        using HttpClient client = new HttpClient { BaseAddress = proxy.Address };
        using StringContent call = new StringContent(ProxyFixture.MessagesCall);
        using HttpResponseMessage answer = await client.PostAsync(
            ProxyFixture.Messages,
            call,
            TestContext.Current.CancellationToken);
        using HttpClient gone = new HttpClient { BaseAddress = address };

        SessionOutcome outcome = LocalOutcome.Of(FinishedSession, proxy.Usage, isServerUp: false);
        InvalidOperationException refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new OllamaServer(gone).LoadAsync(MockModelServer.Model));

        Assert.Equal(HttpStatusCode.BadGateway, answer.StatusCode);
        Assert.Contains(
            OllamaServer.UsualAddress.ToString(),
            Assert.IsType<Broken>(outcome).Reason,
            StringComparison.Ordinal);
        Assert.Contains(address.ToString(), refusal.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ProxyStop.TurnCap, FailReason.TurnCap)]
    [InlineData(ProxyStop.ContextLimit, FailReason.ContextLimit)]
    public void Assert_a_limit_the_proxy_saw_beats_how_the_wrapper_ended(ProxyStop stop, FailReason reason)
    {
        ProxyUsage usage = ProxyUsage.None with { Requests = 1, Stop = stop, HasServerError = true };

        Assert.Equal(new ModelFailed(reason), LocalOutcome.Of(FinishedSession, usage, isServerUp: true));
        Assert.Equal(new ModelFailed(reason), LocalOutcome.Of(FailedSession, usage, isServerUp: true));
    }

    [Fact]
    public void Assert_a_time_cap_beats_a_server_error()
    {
        ModelFailed timedOut = new ModelFailed(FailReason.TimeCap);
        ProxyUsage usage = ProxyUsage.None with { Requests = 1, HasServerError = true };

        Assert.Equal(timedOut, LocalOutcome.Of(timedOut, usage, isServerUp: true));
    }

    [Fact]
    public void Assert_a_session_that_recovered_from_an_error_stays_completed()
    {
        ProxyUsage usage = ProxyUsage.None with { Requests = 2, HasServerError = true };

        Assert.Equal(FinishedSession, LocalOutcome.Of(FinishedSession, usage, isServerUp: true));
    }

    private static async Task<ProxyUsage> AskAsync(MockAnswer answer)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(answer);
        await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        return fixture.Proxy.Usage;
    }
}
