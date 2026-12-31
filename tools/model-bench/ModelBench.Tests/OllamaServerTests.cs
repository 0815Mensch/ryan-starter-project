using ModelBench.Local;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class OllamaServerTests
{
    [Theory]
    [InlineData(MockModelServer.Model, true)]
    [InlineData("toolshed", false)]
    public async Task Assert_a_loaded_model_is_named_with_its_digest_and_context_size(string model, bool hasShare)
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        using HttpClient client = new HttpClient { BaseAddress = server.Address };

        LoadedModel loaded = await new OllamaServer(client).LoadAsync(model);

        ModelShare share = new ModelShare(MockModelServer.Bytes, MockModelServer.GraphicsBytes);
        Assert.Equal(
            new LoadedModel($"{model}@{MockModelServer.Digest}", MockModelServer.ContextSize)
            {
                Share = hasShare ? share : null,
            },
            loaded);
    }

    [Fact]
    public async Task Assert_the_version_is_asked_once_and_reused()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        using HttpClient client = new HttpClient { BaseAddress = server.Address };
        OllamaServer ollama = new OllamaServer(client);

        string[] asked = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => ollama.VersionAsync()));
        string later = await ollama.VersionAsync();

        Assert.All(asked, version => Assert.Equal(MockModelServer.Version, version));
        Assert.Equal(MockModelServer.Version, later);
        Assert.Single(server.Requests, request => request.Path == "/api/version");
    }

    [Fact]
    public async Task Assert_a_later_hiccup_of_the_version_endpoint_loses_no_version()
    {
        MockModelServer server = await MockModelServer.StartAsync();
        using HttpClient client = new HttpClient { BaseAddress = server.Address };
        OllamaServer ollama = new OllamaServer(client);
        await ollama.VersionAsync();
        await server.DisposeAsync();

        string later = await ollama.VersionAsync();

        Assert.Equal(MockModelServer.Version, later);
    }

    [Fact]
    public async Task Assert_a_version_that_could_not_be_asked_is_asked_again()
    {
        int number;
        using (ReservedPort port = ReservedPort.Reserve())
        {
            number = port.Number;
        }
        using HttpClient client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{number}") };
        OllamaServer ollama = new OllamaServer(client);
        await Assert.ThrowsAsync<InvalidOperationException>(() => ollama.VersionAsync());

        await using MockModelServer server = await MockModelServer.ListenAsync(
            new MockStart(Answers: [], Port: number, Tell: _ => { }));

        Assert.Equal(MockModelServer.Version, await ollama.VersionAsync());
    }

    [Fact]
    public async Task Assert_a_model_the_server_cannot_load_stops_with_its_answer()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        using HttpClient client = new HttpClient { BaseAddress = server.Address };

        InvalidOperationException refusal = await Assert.ThrowsAsync<InvalidOperationException>(
            () => new OllamaServer(client).LoadAsync("unknown:7b"));

        Assert.Contains("model 'unknown:7b' not found", refusal.Message, StringComparison.Ordinal);
        Assert.Contains(server.Address.ToString(), refusal.Message, StringComparison.Ordinal);
    }
}
