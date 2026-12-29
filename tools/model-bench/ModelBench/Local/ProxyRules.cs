using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using ModelBench.Sessions;

namespace ModelBench.Local;

// What the proxy writes into a call: the setup's model and thinking level, whatever the wrapper asked for.
internal static class ProxyRules
{
    public static ModelApi FindApi(PathString path) => path.Value switch
    {
        "/v1/messages" => ModelApi.Messages,
        "/v1/responses" => ModelApi.Responses,
        _ => ModelApi.None,
    };

    public static void Apply(ModelApi api, JsonObject call, ModelChoice model)
    {
        call["model"] = model.Name;
        if (api == ModelApi.Messages)
        {
            ApplyToMessages(call, model);
        }
        else
        {
            ApplyToResponses(call, model);
        }
    }

    private static void ApplyToMessages(JsonObject call, ModelChoice model)
    {
        JsonObject output = Take(call, "output_config");
        output.Remove("effort");
        call.Remove("thinking");
        if (model.IsThinkingSwitch)
        {
            string type = model.Level == ModelChoice.ThinkingOn ? "enabled" : "disabled";
            call["thinking"] = new JsonObject { ["type"] = type };
        }
        else
        {
            output["effort"] = model.Level;
        }

        if (output.Count > 0)
        {
            call["output_config"] = output;
        }
    }

    private static void ApplyToResponses(JsonObject call, ModelChoice model)
    {
        JsonObject reasoning = Take(call, "reasoning");
        reasoning["effort"] = model.Level switch
        {
            ModelChoice.ThinkingOff => "none",
            ModelChoice.ThinkingOn => "medium",
            _ => model.Level,
        };
        call["reasoning"] = reasoning;

        // Ollama reads its own "think" field before the reasoning effort.
        call.Remove("think");

        // Without it the server may cut a prompt that is too long, and say nothing.
        call["truncation"] = "disabled";
    }

    private static JsonObject Take(JsonObject call, string name)
    {
        JsonObject found = call[name] as JsonObject ?? new JsonObject();
        call.Remove(name);
        return found;
    }
}
