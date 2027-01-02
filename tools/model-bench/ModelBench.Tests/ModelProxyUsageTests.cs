using System.Net;
using System.Text.Json;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ModelProxyUsageTests
{
    private const string StreamedMessagesCall = """{"model":"m","stream":true,"messages":[]}""";

    private const string StreamedResponsesCall = """{"model":"m","stream":true,"input":"Mend"}""";

    private const string TooLong = "prompt is too long: 70000 tokens > 64000 maximum";

    private const string TooLongForResponses =
        "the prompt is longer than the context length currently available to the model; shorten the prompt";

    private static readonly TextAnswer CachedAnswer =
        new TextAnswer("Done") { InputTokens = 300, CachedTokens = 700, OutputTokens = 40 };

    [Theory]
    [InlineData(ProxyFixture.Messages, ProxyFixture.MessagesCall)]
    [InlineData(ProxyFixture.Messages, StreamedMessagesCall)]
    [InlineData(ProxyFixture.Responses, ProxyFixture.ResponsesCall)]
    [InlineData(ProxyFixture.Responses, StreamedResponsesCall)]
    public async Task Assert_prompt_tokens_count_cached_input_once(string path, string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(CachedAnswer);

        await fixture.PostAsync(path, call);

        ProxyUsage usage = fixture.Proxy.Usage;
        Assert.Equal(300, usage.Input);
        Assert.Equal(700, usage.CacheRead);
        Assert.Equal(40, usage.Output);
        Assert.Equal(1000, usage.LargestPromptTokens);
    }

    [Fact]
    public async Task Assert_requests_tokens_and_the_largest_prompt_are_counted()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new TextAnswer("Looked") { InputTokens = 5000, OutputTokens = 20 },
            new TextAnswer("Done") { InputTokens = 800, OutputTokens = 30 });

        await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        await fixture.PostAsync(ProxyFixture.Responses, ProxyFixture.ResponsesCall);

        Assert.Equal(
            ProxyUsage.None with
            {
                Requests = 2,
                Input = 5800,
                Output = 50,
                LargestPromptTokens = 5000,
                HasAnswered = true,
            },
            fixture.Proxy.Usage);
    }

    [Fact]
    public async Task Assert_the_request_after_the_cap_is_refused()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new ProxyStart { Cap = new AtMost(2) });

        ProxyAnswer first = await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        ProxyAnswer second = await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        ProxyAnswer third = await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);

        Assert.Equal([200, 200, (int)HttpStatusCode.BadRequest], [first.Status, second.Status, third.Status]);
        Assert.Equal(ProxyStop.TurnCap, fixture.Proxy.Usage.Stop);
        Assert.Equal(2, fixture.Server.Requests.Count);
    }

    [Fact]
    public async Task Assert_claude_code_without_skills_gets_no_proxy_cap()
    {
        RequestCap cap = RequestCap.ForClaudeCode(SkillSet.None, turns: 1);
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new ProxyStart { Cap = cap });

        await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        ProxyAnswer second = await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);

        Assert.Equal((int)HttpStatusCode.OK, second.Status);
        Assert.Equal(ProxyStop.None, fixture.Proxy.Usage.Stop);
        Assert.Equal(new AtMost(60), RequestCap.ForClaudeCode(SkillSet.Full, turns: 60));
    }

    [Theory]
    [InlineData(ProxyFixture.Messages, ProxyFixture.MessagesCall, TooLong)]
    [InlineData(ProxyFixture.Responses, ProxyFixture.ResponsesCall, TooLongForResponses)]
    public async Task Assert_a_too_long_prompt_is_the_context_limit(string path, string call, string message)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new ErrorAnswer(HttpStatusCode.BadRequest, message));

        ProxyAnswer answer = await fixture.PostAsync(path, call);

        Assert.Equal((int)HttpStatusCode.BadRequest, answer.Status);
        Assert.Equal(message, JsonElement.Parse(answer.Body).GetProperty("error").GetProperty("message").GetString());
        Assert.Equal(ProxyStop.ContextLimit, fixture.Proxy.Usage.Stop);
        Assert.False(fixture.Proxy.Usage.HasServerError);
        Assert.False(fixture.Proxy.Usage.HasAnswered);
    }

    [Theory]
    [InlineData(63_000, 999, ProxyStop.None)]
    [InlineData(63_000, 1000, ProxyStop.ContextLimit)]
    public async Task Assert_a_call_that_fills_the_context_is_the_context_limit(int prompt, int output, ProxyStop stop)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new TextAnswer("Done") { InputTokens = prompt, OutputTokens = output });

        await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);

        Assert.Equal(stop, fixture.Proxy.Usage.Stop);
    }

    [Theory]
    [InlineData(ProxyFixture.MessagesCall)]
    [InlineData(StreamedMessagesCall)]
    public async Task Assert_a_window_that_fills_while_answering_is_the_context_limit(string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new TextAnswer("Half") { StopReason = "model_context_window_exceeded" });

        await fixture.PostAsync(ProxyFixture.Messages, call);

        Assert.Equal(ProxyStop.ContextLimit, fixture.Proxy.Usage.Stop);
    }

    [Theory]
    [InlineData(ProxyFixture.Messages, StreamedMessagesCall)]
    [InlineData(ProxyFixture.Responses, StreamedResponsesCall)]
    public async Task Assert_an_error_inside_a_stream_is_a_server_error(string path, string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new StreamErrorAnswer("out of memory"));

        await fixture.PostAsync(path, call);

        Assert.True(fixture.Proxy.Usage.HasServerError);
    }

    [Fact]
    public async Task Assert_an_earlier_limit_outweighs_a_server_that_goes_away()
    {
        TextAnswer filling = new TextAnswer("Done") { InputTokens = 64_000 };
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(filling);
        await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        ProxyStop before = fixture.Proxy.Usage.Stop;
        await fixture.Server.DisposeAsync();

        await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);

        Assert.Equal(ProxyStop.ContextLimit, before);
        Assert.Equal(ProxyStop.ContextLimit, fixture.Proxy.Usage.Stop);
    }

    [Fact]
    public async Task Assert_an_answer_the_server_cuts_off_is_a_server_error()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new CutOffAnswer());

        await Assert.ThrowsAsync<HttpRequestException>(
            () => fixture.PostAsync(ProxyFixture.Messages, StreamedMessagesCall));

        Assert.True(fixture.Proxy.Usage.HasServerError);
        Assert.False(fixture.Proxy.Usage.HasAnswered);
    }

    [Fact]
    public async Task Assert_a_refused_request_is_no_answer()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(
            new ErrorAnswer(HttpStatusCode.InternalServerError, "unable to load model"));

        await fixture.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);

        Assert.False(fixture.Proxy.Usage.HasAnswered);
    }

    [Fact]
    public async Task Assert_an_answer_the_wrapper_leaves_unfinished_is_no_answer()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(new SilentAnswer());

        await fixture.LeaveAfterStartAsync(ProxyFixture.Messages, StreamedMessagesCall);
        ProxyUsage usage = await fixture.WaitForInputAsync();

        Assert.Equal(100, usage.Input);
        Assert.False(usage.HasServerError);
        Assert.False(usage.HasAnswered);
    }
}
