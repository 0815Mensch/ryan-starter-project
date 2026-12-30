using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelBench.Running;

namespace ModelBench.Tests;

public sealed class OneCallMockModelTests
{
    private const string Bash = "Bash";

    private const string Read = "Read";

    [Fact]
    public async Task Assert_a_request_with_the_Bash_tool_is_asked_for_one_call()
    {
        JsonElement answer = await AskAsync(WriteRequest(Bash));

        JsonElement call = Assert.Single(answer.GetProperty("content").EnumerateArray());
        Assert.Equal("tool_use", answer.GetProperty("stop_reason").GetString());
        Assert.Equal(OneCallMockModel.CallId, call.GetProperty("id").GetString());
        Assert.Equal(Bash, call.GetProperty("name").GetString());
        Assert.Equal(OneCallMockModel.Command, call.GetProperty("input").GetProperty("command").GetString());
    }

    [Fact]
    public async Task Assert_a_request_with_the_result_of_the_call_ends_the_turn()
    {
        JsonObject request = WriteRequest(Bash);
        JsonObject result = new JsonObject
        {
            ["type"] = "tool_result",
            ["tool_use_id"] = OneCallMockModel.CallId,
            ["content"] = "Restored.",
        };
        JsonObject message = new JsonObject { ["role"] = "user", ["content"] = new JsonArray(result) };
        Assert.IsType<JsonArray>(request["messages"]).Add((JsonNode)message);

        JsonElement answer = await AskAsync(request);

        Assert.Equal("end_turn", answer.GetProperty("stop_reason").GetString());
    }

    [Fact]
    public async Task Assert_a_request_without_the_Bash_tool_gets_no_call()
    {
        JsonElement answer = await AskAsync(WriteRequest(Read));

        Assert.Equal("end_turn", answer.GetProperty("stop_reason").GetString());
    }

    [Fact]
    public async Task Assert_a_streamed_answer_ends_with_message_stop()
    {
        JsonObject request = WriteRequest(Bash);
        request["stream"] = JsonValue.Create(value: true);
        await using OneCallMockModel model = await OneCallMockModel.StartAsync();

        using HttpResponseMessage response = await PostAsync(model, request);

        string events = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"partial_json\":\"{\\u0022command\\u0022", events, StringComparison.Ordinal);
        Assert.EndsWith(
            "event: message_stop\ndata: {\"type\":\"message_stop\"}\n\n",
            events,
            StringComparison.Ordinal);
    }

    private static JsonObject WriteRequest(string tool) => new JsonObject
    {
        ["model"] = "haiku",
        ["tools"] = new JsonArray(new JsonObject { ["name"] = tool }),
        ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = "Go." }),
    };

    private static async Task<JsonElement> AskAsync(JsonObject request)
    {
        await using OneCallMockModel model = await OneCallMockModel.StartAsync();
        using HttpResponseMessage response = await PostAsync(model, request);
        return await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> PostAsync(OneCallMockModel model, JsonObject request)
    {
        using HttpClient client = new HttpClient { BaseAddress = new Uri(model.Address) };
        return await client.PostAsJsonAsync("/v1/messages", request, TestContext.Current.CancellationToken);
    }
}
