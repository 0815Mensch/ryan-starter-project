using System.Net;
using System.Text.Json;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ModelProxyRequestTests
{
    private const string Think = "think";

    private const string OwnThinking =
        """
        {"model":"claude-opus-5-6","messages":[],"thinking":{"type":"disabled"},
         "output_config":{"effort":"max"}}
        """;

    [Theory]
    [InlineData(ProxyFixture.MessagesCall)]
    [InlineData(OwnThinking)]
    public async Task Assert_nothink_sends_thinking_disabled(string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        await fixture.PostAsync(ProxyFixture.Messages, call);

        Assert.Equal("disabled", ReadText(fixture.LastRequest, "thinking", "type"));
    }

    [Theory]
    [InlineData(ProxyFixture.ResponsesCall)]
    [InlineData("""{"model":"gpt-5","input":"Mend","reasoning":{"effort":"high"},"think":true}""")]
    public async Task Assert_nothink_sends_reasoning_none(string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        await fixture.PostAsync(ProxyFixture.Responses, call);

        Assert.Equal("none", ReadText(fixture.LastRequest, "reasoning", "effort"));
        Assert.False(fixture.LastRequest.TryGetProperty("think", out _));
    }

    [Fact]
    public async Task Assert_think_sends_thinking_enabled()
    {
        await using ProxyFixture fixture = await StartAtAsync(Think);

        await fixture.PostAsync(ProxyFixture.Messages, OwnThinking);
        JsonElement messages = fixture.LastRequest;
        await fixture.PostAsync(ProxyFixture.Responses, ProxyFixture.ResponsesCall);

        Assert.Equal("enabled", ReadText(messages, "thinking", "type"));
        Assert.False(messages.TryGetProperty("output_config", out _));
        Assert.Equal("medium", ReadText(fixture.LastRequest, "reasoning", "effort"));
    }

    [Theory]
    [InlineData(ProxyFixture.MessagesCall)]
    [InlineData(OwnThinking)]
    public async Task Assert_an_effort_level_is_written_into_the_request(string call)
    {
        await using ProxyFixture fixture = await StartAtAsync("high");

        await fixture.PostAsync(ProxyFixture.Messages, call);
        JsonElement messages = fixture.LastRequest;
        await fixture.PostAsync(ProxyFixture.Responses, ProxyFixture.ResponsesCall);

        Assert.Equal("high", ReadText(messages, "output_config", "effort"));
        Assert.False(messages.TryGetProperty("thinking", out _));
        Assert.Equal("high", ReadText(fixture.LastRequest, "reasoning", "effort"));
    }

    [Theory]
    [InlineData(ProxyFixture.ResponsesCall)]
    [InlineData("""{"model":"gpt-5","input":"Mend","truncation":"auto"}""")]
    public async Task Assert_every_responses_call_has_truncation_disabled(string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        await fixture.PostAsync(ProxyFixture.Responses, call);

        Assert.Equal("disabled", fixture.LastRequest.GetProperty("truncation").GetString());
    }

    [Theory]
    [InlineData(ProxyFixture.Messages, ProxyFixture.MessagesCall)]
    [InlineData(ProxyFixture.Responses, ProxyFixture.ResponsesCall)]
    public async Task Assert_the_setups_model_is_written_into_every_request(string path, string call)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        await fixture.PostAsync(path, call);

        Assert.Equal(MockModelServer.Model, fixture.LastRequest.GetProperty("model").GetString());
    }

    [Theory]
    [InlineData("/v1/chat/completions")]
    [InlineData("/v1/messages/count_tokens")]
    [InlineData("/api/pull")]
    [InlineData("/api/push")]
    [InlineData("/api/delete")]
    public async Task Assert_only_the_two_model_calls_are_forwarded(string path)
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        ProxyAnswer answer = await fixture.PostAsync(path, ProxyFixture.MessagesCall);

        Assert.Equal((int)HttpStatusCode.NotFound, answer.Status);
        Assert.Empty(fixture.Server.Requests);
    }

    [Fact]
    public async Task Assert_a_request_that_is_no_json_object_is_not_forwarded()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        ProxyAnswer answer = await fixture.PostAsync(ProxyFixture.Messages, "[1]");

        Assert.Equal((int)HttpStatusCode.BadRequest, answer.Status);
        Assert.Empty(fixture.Server.Requests);
    }

    [Fact]
    public async Task Assert_the_proxy_answers_its_own_health_path()
    {
        await using ProxyFixture fixture = await ProxyFixture.StartAsync();

        Assert.Equal("ok", await fixture.GetAsync("/health"));
        Assert.Empty(fixture.Server.Requests);
    }

    [Theory]
    [InlineData(ProxyFixture.Messages, """{"model":"m","stream":true,"messages":[]}""")]
    [InlineData(ProxyFixture.Responses, """{"model":"m","stream":true,"input":"Mend"}""")]
    public async Task Assert_a_streamed_answer_passes_through_unchanged(string path, string call)
    {
        ToolAnswer tool = new ToolAnswer("Read", """{"file_path":"shelf.cs"}""");
        await using MockModelServer direct = await MockModelServer.StartAsync(tool);
        using HttpClient client = new HttpClient { BaseAddress = direct.Address };
        using StringContent content = new StringContent(call);
        using HttpResponseMessage sent = await client.PostAsync(path, content, TestContext.Current.CancellationToken);
        await using ProxyFixture fixture = await ProxyFixture.StartAsync(tool);

        ProxyAnswer answer = await fixture.PostAsync(path, call);

        Assert.Equal(await sent.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), answer.Body);
        Assert.Contains("shelf.cs", answer.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_writer_and_reviewer_each_get_their_own_switch()
    {
        Setup setup = Setup.Parse($"{MockModelServer.Model}/{MockModelServer.Model}@think");
        await using ProxyFixture writer = await ProxyFixture.StartAsync(
            new ProxyStart { Model = setup.ModelOf(ModelBench.Copies.Role.Writer) });
        await using ProxyFixture reviewer = await ProxyFixture.StartAsync(
            new ProxyStart { Model = setup.ModelOf(ModelBench.Copies.Role.Reviewer) });

        await writer.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);
        await reviewer.PostAsync(ProxyFixture.Messages, ProxyFixture.MessagesCall);

        Assert.Equal("disabled", ReadText(writer.LastRequest, "thinking", "type"));
        Assert.Equal("enabled", ReadText(reviewer.LastRequest, "thinking", "type"));
    }

    private static Task<ProxyFixture> StartAtAsync(string level) =>
        ProxyFixture.StartAsync(new ProxyStart { Model = new ModelChoice(MockModelServer.Model, level) });

    private static string? ReadText(JsonElement request, string outer, string inner) =>
        request.GetProperty(outer).GetProperty(inner).GetString();
}
