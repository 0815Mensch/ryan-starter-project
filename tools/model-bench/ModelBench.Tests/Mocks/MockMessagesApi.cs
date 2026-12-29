using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

namespace ModelBench.Tests.Mocks;

internal static class MockMessagesApi
{
    public static Task AnswerAsync(HttpContext context, ReceivedRequest request, MockAnswer answer) => answer switch
    {
        ErrorAnswer error => MockStream.WriteErrorAsync(context, error, DescribeError(error.Message)),
        _ when MockStream.IsAskedFor(request) => StreamAsync(context, answer),
        _ => MockStream.WriteWholeAsync(context, DescribeMessage(answer, DescribeBlock(answer))),
    };

    private static async Task StreamAsync(HttpContext context, MockAnswer answer)
    {
        context.Response.ContentType = "text/event-stream";
        JsonObject start = DescribeMessage(answer);
        start["stop_reason"] = null;
        start["usage"] = DescribeUsage(answer, output: 0);
        await MockStream.WriteAsync(context, new JsonObject { ["type"] = "message_start", ["message"] = start });
        if (answer is CutOffAnswer)
        {
            await MockStream.CutOffAsync(context);
        }
        else if (answer is SilentAnswer)
        {
            await MockStream.WaitForTheReaderToLeaveAsync(context);
        }
        else if (answer is StreamErrorAnswer error)
        {
            await MockStream.WriteAsync(context, DescribeError(error.Message));
        }
        else
        {
            await StreamBlockAsync(context, answer);
        }
    }

    private static async Task StreamBlockAsync(HttpContext context, MockAnswer answer)
    {
        JsonObject empty = answer is ToolAnswer tool
            ? DescribeTool(tool, new JsonObject())
            : DescribeText("");
        JsonObject delta = answer is ToolAnswer called
            ? new JsonObject { ["type"] = "input_json_delta", ["partial_json"] = called.Input }
            : new JsonObject { ["type"] = "text_delta", ["text"] = answer.ReadText() };
        await MockStream.WriteAsync(
            context,
            new JsonObject { ["type"] = "content_block_start", ["index"] = 0, ["content_block"] = empty });
        await MockStream.WriteAsync(
            context,
            new JsonObject { ["type"] = "content_block_delta", ["index"] = 0, ["delta"] = delta });
        await MockStream.WriteAsync(context, new JsonObject { ["type"] = "content_block_stop", ["index"] = 0 });
        await MockStream.WriteAsync(
            context,
            new JsonObject
            {
                ["type"] = "message_delta",
                ["delta"] = new JsonObject { ["stop_reason"] = ReadStopReason(answer) },
                ["usage"] = DescribeUsage(answer, answer.OutputTokens),
            });
        await MockStream.WriteAsync(context, new JsonObject { ["type"] = "message_stop" });
    }

    private static JsonObject DescribeMessage(MockAnswer answer, params JsonNode[] content) => new JsonObject
    {
        ["id"] = "msg_mock",
        ["type"] = "message",
        ["role"] = "assistant",
        ["model"] = MockModelServer.Model,
        ["content"] = new JsonArray(content),
        ["stop_reason"] = ReadStopReason(answer),
        ["usage"] = DescribeUsage(answer, answer.OutputTokens),
    };

    private static JsonObject DescribeUsage(MockAnswer answer, long output) => new JsonObject
    {
        ["input_tokens"] = answer.InputTokens,
        ["cache_read_input_tokens"] = answer.CachedTokens,
        ["output_tokens"] = output,
    };

    private static JsonObject DescribeBlock(MockAnswer answer) => answer is ToolAnswer tool
        ? DescribeTool(tool, JsonNode.Parse(tool.Input))
        : DescribeText(answer.ReadText());

    private static JsonObject DescribeText(string text) => new JsonObject { ["type"] = "text", ["text"] = text };

    private static JsonObject DescribeTool(ToolAnswer tool, JsonNode? input) =>
        new JsonObject { ["type"] = "tool_use", ["id"] = tool.CallId, ["name"] = tool.Name, ["input"] = input };

    private static string ReadStopReason(MockAnswer answer) => answer switch
    {
        TextAnswer text => text.StopReason,
        ToolAnswer => "tool_use",
        _ => "end_turn",
    };

    private static JsonObject DescribeError(string message) => new JsonObject
    {
        ["type"] = "error",
        ["error"] = new JsonObject { ["type"] = "api_error", ["message"] = message },
    };
}
