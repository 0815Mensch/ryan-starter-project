using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using ModelBench.Sessions;

namespace ModelBench.Local;

internal static class ProxyRules
{
    // Ollama matches names whatever their case, so only these exact ones may reach it.
    private static readonly string[] MessagesFields =
    [
        "messages", "max_tokens", "system", "stream", "temperature", "top_p", "top_k", "stop_sequences",
        "tool_choice", "metadata",
    ];

    private static readonly string[] ResponsesFields =
    [
        "input", "instructions", "max_output_tokens", "temperature", "top_p", "text", "stream",
    ];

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
