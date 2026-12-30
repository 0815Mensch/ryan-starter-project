using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

namespace ModelBench.Running;

// One answer of a mock model in the shape of the Messages API, whole or as a stream.
internal sealed record MockReply(JsonObject Block, JsonObject StartBlock, JsonObject Delta, string StopReason)
{
    private const string TextType = "text";

    private const string EndText = "ok";

    public static MockReply End => new MockReply(
        Block: new JsonObject { ["type"] = TextType, [TextType] = EndText },
        StartBlock: new JsonObject { ["type"] = TextType, [TextType] = "" },
        Delta: new JsonObject { ["type"] = "text_delta", [TextType] = EndText },
        StopReason: "end_turn");

    public static MockReply Call(string callId, string tool, string command)
    {
        JsonObject input = new JsonObject { ["command"] = command };
        JsonObject block = new JsonObject { ["type"] = "tool_use", ["id"] = callId, ["name"] = tool };
        JsonObject start = block.DeepClone().AsObject();
        start["input"] = new JsonObject();
        block["input"] = input;
        JsonObject delta = new JsonObject { ["type"] = "input_json_delta", ["partial_json"] = input.ToJsonString() };
        return new MockReply(block, start, delta, StopReason: "tool_use");
    }

    public Task WriteAsync(HttpResponse response, string model)
    {
        JsonObject message = DescribeMessage(model);
        message["content"] = new JsonArray(Block.DeepClone());
        message["stop_reason"] = StopReason;
        response.ContentType = "application/json";
        return response.WriteAsync(message.ToJsonString());
    }

    public async Task StreamAsync(HttpResponse response, string model)
    {
        response.ContentType = "text/event-stream";
        foreach (JsonObject data in DescribeEvents(model))
        {
            await response.WriteAsync($"event: {data["type"]}\ndata: {data.ToJsonString()}\n\n");
        }
    }

    private static JsonObject DescribeMessage(string model) => new JsonObject
    {
        ["id"] = "msg_start_check",
        ["type"] = "message",
        ["role"] = "assistant",
        ["model"] = model,
        ["content"] = new JsonArray(),
        ["stop_reason"] = null,
        ["usage"] = DescribeUsage(),
    };

    private static JsonObject DescribeUsage() => new JsonObject { ["input_tokens"] = 1, ["output_tokens"] = 1 };

    private JsonObject[] DescribeEvents(string model) =>
    [
        new JsonObject { ["type"] = "message_start", ["message"] = DescribeMessage(model) },
        new JsonObject { ["type"] = "content_block_start", ["index"] = 0, ["content_block"] = StartBlock.DeepClone() },
        new JsonObject { ["type"] = "content_block_delta", ["index"] = 0, ["delta"] = Delta.DeepClone() },
        new JsonObject { ["type"] = "content_block_stop", ["index"] = 0 },
        new JsonObject
        {
            ["type"] = "message_delta",
            ["delta"] = new JsonObject { ["stop_reason"] = StopReason },
            ["usage"] = DescribeUsage(),
        },
        new JsonObject { ["type"] = "message_stop" },
    ];
}
