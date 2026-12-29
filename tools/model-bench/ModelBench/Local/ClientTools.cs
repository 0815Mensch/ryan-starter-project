using System.Text.Json;
using System.Text.Json.Nodes;

namespace ModelBench.Local;

// Ollama runs some kinds of tool itself, such as a web search, so only those the wrapper runs pass.
internal static class ClientTools
{
    private static readonly string[] MessagesFields =
    [
        "type", "name", "description", "input_schema", "defer_loading",
    ];

    private static readonly string[] ResponsesFields =
    [
        "type", "name", "description", "parameters", "strict", "execution", "defer_loading",
    ];

    public static JsonArray Keep(ModelApi api, JsonArray tools) =>
        new JsonArray([.. tools.OfType<JsonObject>().Where(tool => IsRunByClient(api, tool)).Select(
            tool => (JsonNode)Keep(api, tool))]);

    private static JsonObject Keep(ModelApi api, JsonObject tool)
    {
        JsonObject kept = KnownFields.Keep(tool, api == ModelApi.Messages ? MessagesFields : ResponsesFields);
        if (tool["tools"] is JsonArray members)
        {
            kept["tools"] = Keep(api, members);
        }

        return kept;
    }

    private static bool IsRunByClient(ModelApi api, JsonObject tool)
    {
        JsonNode? type = tool["type"];
        if (type is null)
        {
            return api == ModelApi.Messages;
        }

        if (type.GetValueKind() != JsonValueKind.String)
        {
            return false;
        }

        return type.GetValue<string>() switch
        {
            "custom" => true,
            "function" or "namespace" or "tool_search" => api == ModelApi.Responses,
            _ => false,
        };
    }
}
