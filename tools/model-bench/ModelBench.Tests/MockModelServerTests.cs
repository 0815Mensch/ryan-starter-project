using System.Net.Http.Json;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class MockModelServerTests
{
    [Fact]
    public async Task Assert_it_answers_the_health_path_as_the_sandbox_check_expects()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        using HttpClient client = new HttpClient { BaseAddress = server.Address };

        using HttpResponseMessage answer = await client.GetAsync("/health", TestContext.Current.CancellationToken);

        Assert.True(answer.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Assert_a_streamed_text_comes_as_a_numbered_delta()
    {
        await using MockModelServer server = await MockModelServer.StartAsync();
        using HttpClient client = new HttpClient { BaseAddress = server.Address };

        using HttpResponseMessage answer = await client.PostAsJsonAsync(
            "/v1/responses",
            new { stream = true },
            TestContext.Current.CancellationToken);
        string events = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Contains($"\"delta\":\"{MockModelServer.LastText}\"", events);
        Assert.All(Enumerable.Range(0, 5), number => Assert.Contains($"\"sequence_number\":{number}", events));
    }
}
