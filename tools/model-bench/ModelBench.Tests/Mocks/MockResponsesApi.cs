using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

namespace ModelBench.Tests.Mocks;

internal static class MockResponsesApi
{
    public static Task AnswerAsync(HttpContext context, ReceivedRequest request, MockAnswer answer) => answer switch
    {
        ErrorAnswer error => MockStream.WriteErrorAsync(context, error, DescribeError(error.Message)),
        _ when MockStream.IsAskedFor(request) => StreamAsync(context, answer),
        _ => MockStream.WriteWholeAsync(context, DescribeCompleted(answer)),
    };

    private static async Task StreamAsync(HttpContext context, MockAnswer answer)
    {
        context.Response.ContentType = "text/event-stream";
        await MockStream.WriteAsync(
            context,
            DescribeEvent("response.created", number: 0, DescribeResponse("in_progress")));
        Task rest = answer switch
        {
            CutOffAnswer => MockStream.CutOffAsync(context),
            StreamErrorAnswer error => context.Response.WriteAsync(
                $"data: {DescribeError(error.Message).ToJsonString()}\n\n"),
            _ => StreamItemAsync(context, answer),
        };
        await rest;
    }

    private static async Task StreamItemAsync(HttpContext context, MockAnswer answer)
    {
        await MockStream.WriteAsync(context, DescribeItemEvent("response.output_item.added", number: 1, answer));
        if (answer is not ToolAnswer)
        {
            await MockStream.WriteAsync(context, DescribeTextDelta(number: 2, answer.ReadText()));
        }

        await MockStream.WriteAsync(context, DescribeItemEvent("response.output_item.done", number: 3, answer));
        await MockStream.WriteAsync(
            context,
            DescribeEvent("response.completed", number: 4, DescribeCompleted(answer)));
    }

    private static JsonObject DescribeEvent(string type, int number, JsonObject response) =>
        new JsonObject { ["type"] = type, ["sequence_number"] = number, ["response"] = response };

    private static JsonObject DescribeItemEvent(string type, int number, MockAnswer answer) => new JsonObject
    {
        ["type"] = type,
        ["sequence_number"] = number,
        ["output_index"] = 0,
        ["item"] = DescribeItem(answer),
    };

    private static JsonObject DescribeTextDelta(int number, string text) => new JsonObject
    {
        ["type"] = "response.output_text.delta",
        ["sequence_number"] = number,
        ["item_id"] = "msg_mock",
        ["output_index"] = 0,
        ["content_index"] = 0,
        ["delta"] = text,
    };

    private static JsonObject DescribeResponse(string status, params JsonNode[] output) => new JsonObject
    {
        ["id"] = "resp_mock",
        ["object"] = "response",
        ["status"] = status,
        ["model"] = MockModelServer.Model,
        ["error"] = null,
        ["output"] = new JsonArray(output),
    };

    private static JsonObject DescribeCompleted(MockAnswer answer)
    {
        JsonObject response = DescribeResponse("completed", DescribeItem(answer));
        response["usage"] = new JsonObject
        {
            ["input_tokens"] = answer.InputTokens + answer.CachedTokens,
            ["input_tokens_details"] = new JsonObject { ["cached_tokens"] = answer.CachedTokens },
            ["output_tokens"] = answer.OutputTokens,
            ["total_tokens"] = answer.InputTokens + answer.CachedTokens + answer.OutputTokens,
        };
        return response;
    }

    private static JsonObject DescribeItem(MockAnswer answer) =>
        answer is ToolAnswer tool ? DescribeCall(tool) : DescribeText(answer.ReadText());

    private static JsonObject DescribeCall(ToolAnswer tool) => new JsonObject
    {
        ["type"] = "function_call",
        ["id"] = "fc_mock",
        ["call_id"] = tool.CallId,
        ["name"] = tool.Name,
        ["arguments"] = tool.Input,
    };

    private static JsonObject DescribeText(string text) => new JsonObject
    {
        ["type"] = "message",
        ["id"] = "msg_mock",
        ["role"] = "assistant",
        ["content"] = new JsonArray(new JsonObject { ["type"] = "output_text", ["text"] = text }),
    };

    private static JsonObject DescribeError(string message) => new JsonObject
    {
        ["error"] = new JsonObject { ["type"] = "api_error", ["message"] = message },
    };
}
