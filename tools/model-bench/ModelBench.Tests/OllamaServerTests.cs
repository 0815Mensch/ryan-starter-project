using ModelBench.Local;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class OllamaServerTests
{
    [Theory]
    [InlineData(MockModelServer.Model)]
    [InlineData("toolshed")]
    public async Task Assert_a_loaded_model_is_named_with_its_digest_and_context_size(string model)
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        using HttpClient client = new HttpClient { BaseAddress = server.Address };

        LoadedModel loaded = await new OllamaServer(client).LoadAsync(model);

        Assert.Equal(new LoadedModel($"{model}@{MockModelServer.Digest}", MockModelServer.ContextSize), loaded);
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
