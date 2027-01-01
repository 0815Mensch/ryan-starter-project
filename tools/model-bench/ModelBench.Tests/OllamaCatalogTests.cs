using System.Net;
using ModelBench.Local;
using ModelBench.Machines;

namespace ModelBench.Tests;

public sealed class OllamaCatalogTests
{
    private const string Listed = """
        {"models":[
          {"name":"gpt-oss:20b","digest":"17052f91a42e","details":{"quantization_level":"MXFP4"}},
          {"name":"toolshed:latest","digest":"aaaa","details":{}}
        ]}
        """;

    [Fact]
    public async Task Assert_digest_and_quantization_are_read_for_each_named_model()
    {
        IReadOnlyList<LocalModelFacts> models = await ReadAsync(HttpStatusCode.OK, Listed, "gpt-oss:20b");

        Assert.Equal([new LocalModelFacts("gpt-oss:20b", "17052f91a42e", "MXFP4")], models);
    }

    [Fact]
    public async Task Assert_a_name_without_a_tag_finds_the_latest()
    {
        IReadOnlyList<LocalModelFacts> models = await ReadAsync(HttpStatusCode.OK, Listed, "toolshed");

        Assert.Equal([new LocalModelFacts("toolshed", "aaaa", "unknown")], models);
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, Listed)]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.NotFound, Listed)]
    public async Task Assert_a_missing_model_or_a_failed_call_is_unknown(HttpStatusCode status, string answer)
    {
        IReadOnlyList<LocalModelFacts> models = await ReadAsync(status, answer, "qwen3");

        Assert.Equal([LocalModelFacts.UnknownOf("qwen3")], models);
    }

    [Fact]
    public void Assert_the_local_server_is_not_asked_through_a_proxy()
    {
        OllamaCatalog catalog = new OllamaCatalog(OllamaServer.UsualAddress);

        Assert.False(Assert.IsType<SocketsHttpHandler>(catalog.Handler).UseProxy);
    }

    private static async Task<IReadOnlyList<LocalModelFacts>> ReadAsync(
        HttpStatusCode status,
        string answer,
        string name)
    {
        using MockTagsHandler handler = new MockTagsHandler(status, answer);
        OllamaCatalog catalog = new OllamaCatalog(OllamaServer.UsualAddress, handler);
        return await catalog.ReadAsync([name]);
    }

    private sealed class MockTagsHandler(HttpStatusCode status, string answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(answer) });
    }
}
