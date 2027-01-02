using System.Text;
using System.Text.Json;
using ModelBench.Local;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

internal sealed class ProxyFixture : IAsyncDisposable
{
    public const string Messages = "/v1/messages";

    public const string Responses = "/v1/responses";

    public const string MessagesCall =
        """{"model":"claude-opus-5-6","max_tokens":100,"messages":[{"role":"user","content":"Mend the shelf"}]}""";

    public const string ResponsesCall = """{"model":"gpt-5","input":"Mend the shelf"}""";

    private readonly HttpClient _client;

    private ProxyFixture(MockModelServer server, ModelProxy proxy)
    {
        Server = server;
        Proxy = proxy;
        _client = new HttpClient { BaseAddress = proxy.Address };
    }

    public MockModelServer Server { get; }

    public ModelProxy Proxy { get; }

    public JsonElement LastRequest => Server.Requests[^1].Json;

    public static async Task<ProxyFixture> StartAsync(ProxyStart start)
    {
        MockModelServer server = await MockModelServer.StartAsync([.. start.Answers]);
        ProxySettings settings = new ProxySettings(server.Address, start.Model, MockModelServer.ContextSize, start.Cap)
        {
            AnswerLimit = start.AnswerLimit,
            RequestLimit = start.RequestLimit,
        };
        return new ProxyFixture(server, await ModelProxy.StartAsync(settings, port: 0));
    }

    public static Task<ProxyFixture> StartAsync(params MockAnswer[] answers) =>
        StartAsync(new ProxyStart { Answers = answers });

    public Task<ProxyAnswer> PostAsync(string path, string body) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Post, path), body);

    public Task<ProxyAnswer> PostInChunksAsync(string path, string body) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Post, path) { Headers = { TransferEncodingChunked = true } }, body);

    private async Task<ProxyAnswer> SendAsync(HttpRequestMessage request, string body)
    {
        using HttpRequestMessage sent = request;
        sent.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await _client.SendAsync(sent, TestContext.Current.CancellationToken);
        return new ProxyAnswer(
            (int)response.StatusCode,
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    public async Task LeaveAfterStartAsync(string path, string body)
    {
        using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using HttpResponseMessage response = await _client.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            TestContext.Current.CancellationToken);
        await using Stream answer = await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken);
        await answer.ReadExactlyAsync(new byte[1], TestContext.Current.CancellationToken);
    }

    public async Task<ProxyUsage> WaitForInputAsync()
    {
        await Wait.PollAsync(() => Proxy.Usage.Input != 0);
        return Proxy.Usage;
    }

    public Task<string> GetAsync(string path) =>
        _client.GetStringAsync(path, TestContext.Current.CancellationToken);

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await Proxy.DisposeAsync();
        await Server.DisposeAsync();
    }
}

internal sealed record ProxyStart
{
    public ModelChoice Model { get; init; } = new ModelChoice(MockModelServer.Model, "nothink");

    public RequestCap Cap { get; init; } = new NoCap();

    public IReadOnlyList<MockAnswer> Answers { get; init; } = [];

    public int AnswerLimit { get; init; } = ProxySettings.UsualAnswerLimit;

    public int RequestLimit { get; init; } = ProxySettings.UsualRequestLimit;
}

internal sealed record ProxyAnswer(int Status, string Body);
