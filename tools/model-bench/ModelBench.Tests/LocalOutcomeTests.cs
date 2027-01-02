using System.Net;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LocalOutcomeTests
{
    private const string StreamedCall = """{"model":"m","stream":true,"messages":[]}""";

    private static readonly Broken FailedSession = new Broken("The session ended with an error.");

    private static readonly ModelFailed ModelError = new ModelFailed(FailReason.ModelError);

    private static readonly Completed FinishedSession = new Completed("Done");

    [Fact]
    public async Task Assert_a_rejected_tool_call_is_a_model_error()
    {
        ProxyUsage usage = await AskAsync(MockServerError.RejectedToolCall);

        SessionOutcome outcome = LocalOutcome.Of(FailedSession, usage, isServerUp: true);

        Assert.Equal(ModelError, outcome);
    }

    [Theory]
    [InlineData("error parsing tool call: raw='model runner has unexpectedly stopped', err=invalid character 'm'")]
    [InlineData("Failed to initialize samplers: failed to parse grammar")]
    public async Task Assert_an_error_that_only_quotes_a_crash_or_names_a_grammar_is_a_model_error(string error)
    {
        ProxyUsage usage = await AskAsync(Fail(error));

        Assert.Equal(ModelError, LocalOutcome.Of(FailedSession, usage, isServerUp: true));
    }

    [Theory]
    [InlineData("model runner has unexpectedly stopped, this may be due to resource limitations")]
    [InlineData("an error was encountered while running the model: unexpected EOF")]
    [InlineData("llama runner process has terminated: exit status 2")]
    [InlineData("llama-server process no longer running: -1")]
    [InlineData("llama-server stream ended unexpectedly")]
    [InlineData("error reading llm response: unexpected EOF")]
    [InlineData("mlx runner exited unexpectedly: signal: killed")]
    [InlineData("mlx runner failed: exit status 1")]
    [InlineData("mlx runner stream ended unexpectedly")]
    [InlineData("llama-server reported out-of-memory during startup")]
    [InlineData("llama-server startup failed: no such file")]
    [InlineData("error starting llama-server: no such file")]
    [InlineData("error starting runner: fork/exec")]
    [InlineData("failed to start mlx runner: fork/exec")]
    [InlineData("timed out waiting for llama runner to start")]
    [InlineData("timeout waiting for mlx runner")]
    [InlineData("do load request: Post \"http://127.0.0.1:4242/load\": EOF")]
    [InlineData("read load request: EOF")]
    [InlineData("load unmarshal encode response: EOF")]
    [InlineData("model requires more system memory (20 GiB) than is available (4 GiB)")]
    [InlineData("failed to allocate memory for model")]
    [InlineData("failed to commit memory for model: 3")]
    [InlineData("memory layout cannot be allocated")]
    [InlineData("failed to initialize model: unsupported")]
    [InlineData("failed to initialize baackend: none")]
    [InlineData("model failed to load, this may be due to resource limitations")]
    [InlineData("unable to load model: /models/blob")]
    [InlineData("unexpected server status: 1")]
    [InlineData("health resp: connection refused")]
    [InlineData("server busy, please try again. maximum pending requests exceeded")]
    public async Task Assert_a_last_answer_that_says_the_server_failed_stops_however_the_session_ended(string error)
    {
        ProxyUsage usage = await AskAsync(Fail(error));

        Assert.IsType<Broken>(LocalOutcome.Of(FailedSession, usage, isServerUp: true));
        Assert.IsType<Broken>(LocalOutcome.Of(FinishedSession, usage, isServerUp: true));
    }

    [Fact]
    public async Task Assert_a_crash_in_the_middle_of_an_answer_stops()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new StreamErrorAnswer("model runner has unexpectedly stopped"));
        await fixture.PostAsync(ProxyFixture.Messages, StreamedCall);

        Assert.IsType<Broken>(LocalOutcome.Of(FailedSession, fixture.Proxy.Usage, isServerUp: true));
    }

    [Fact]
    public async Task Assert_an_answer_the_server_broke_off_stops()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new CutOffAnswer());
        await Assert.ThrowsAsync<HttpRequestException>(
            () => fixture.PostAsync(ProxyFixture.Messages, StreamedCall));

        Assert.IsType<Broken>(LocalOutcome.Of(FailedSession, fixture.Proxy.Usage, isServerUp: true));
    }

    [Fact]
    public async Task Assert_an_answer_the_proxy_broke_off_for_its_size_is_a_model_error()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new ProxyStart { AnswerLimit = 20, Answers = [new TextAnswer("Done")] });
        await Assert.ThrowsAsync<HttpRequestException>(
            () => fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall));

        Assert.Equal(ModelError, LocalOutcome.Of(FailedSession, fixture.Proxy.Usage, isServerUp: true));
    }

    [Fact]
    public async Task Assert_a_failure_after_an_earlier_crash_is_a_model_error()
    {
        ProxyUsage usage = await AskAsync(Fail("model runner has unexpectedly stopped"), new TextAnswer("Done"));

        Assert.Equal(ModelError, LocalOutcome.Of(FailedSession, usage, isServerUp: true));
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
        ProxyUsage usage = ProxyUsage.None with
        {
            Requests = 1,
            Stop = stop,
            HasServerError = true,
            HasCrashedLast = true,
        };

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

    private static ErrorAnswer Fail(string error) => new ErrorAnswer(HttpStatusCode.InternalServerError, error);

    private static async Task<ProxyUsage> AskAsync(params MockAnswer[] answers)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(answers);
        foreach (MockAnswer _ in answers)
        {
            await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        }

        return fixture.Proxy.Usage;
    }
}
