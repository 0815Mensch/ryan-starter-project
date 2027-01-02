using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using ModelBench.Sessions;

namespace ModelBench.Local;

internal static class ProxyRules
{
    private static readonly string[] MessagesFields =
    [
        "max_tokens", "stream", "temperature", "top_p", "top_k", "stop_sequences", "tool_choice", "metadata",
    ];

    private static readonly string[] ResponsesFields =
    [
        "instructions", "max_output_tokens", "temperature", "top_p", "top_k", "stream",
    ];

    private static readonly string[] ConversationOfMessages = ["system", "messages"];

    private static readonly string[] ConversationOfResponses = ["input"];

    public static ModelApi FindApi(PathString path) => path.Value switch
    {
        "/v1/messages" => ModelApi.Messages,
        "/v1/responses" => ModelApi.Responses,
        _ => ModelApi.None,
    };

    public static JsonObject Rewrite(ModelApi api, JsonObject call, ModelChoice model)
    {
        bool isMessages = api == ModelApi.Messages;
        JsonObject written = KnownFields.Keep(call, isMessages ? MessagesFields : ResponsesFields);
        written["model"] = model.Name;
        string[] conversation = isMessages ? ConversationOfMessages : ConversationOfResponses;
        foreach (string name in conversation.Where(call.ContainsKey))
        {
            written[name] = Conversation.Keep(call[name]);
        }

        if (call["tools"] is JsonArray tools)
        {
            written["tools"] = ClientTools.Keep(api, tools);
        }

        if (isMessages)
        {
            WriteThinking(written, model);
        }
        else
        {
            WriteReasoning(written, model);
        }

        return written;
    }

    private static void WriteThinking(JsonObject call, ModelChoice model)
    {
        if (model.IsThinkingSwitch)
        {
            string type = model.Level == ModelChoice.ThinkingOn ? "enabled" : "disabled";
            call["thinking"] = new JsonObject { ["type"] = type };
        }
        else
        {
            call["output_config"] = new JsonObject { ["effort"] = model.Level };
        }
    }

    private static void WriteReasoning(JsonObject call, ModelChoice model)
    {
        string effort = model.Level switch
        {
            ModelChoice.ThinkingOff => "none",
            ModelChoice.ThinkingOn => "medium",
            _ => model.Level,
        };
        call["reasoning"] = new JsonObject { ["effort"] = effort };
        call["truncation"] = "disabled";
    }
}
