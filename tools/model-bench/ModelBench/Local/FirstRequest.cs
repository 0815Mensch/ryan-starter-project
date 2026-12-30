using System.Text.Json.Nodes;

namespace ModelBench.Local;

public sealed record FirstRequest(string Api, IReadOnlyList<string> Tools, Sampling Sampling)
{
    internal static FirstRequest Of(ModelApi api, JsonObject call) =>
        new FirstRequest(
            api.ToString(),
            [.. NameTools(call["tools"] as JsonArray ?? [])],
            new Sampling(
                Temperature: ReadSent(call, "temperature"),
                TopP: ReadSent(call, "top_p"),
                TopK: ReadSent(call, "top_k")));

    private static IEnumerable<string> NameTools(JsonArray tools) => tools.OfType<JsonObject>().SelectMany(NameTool);

    private static IEnumerable<string> NameTool(JsonObject tool)
    {
        string name = ReadText(tool, "name");
        if (tool["tools"] is JsonArray members)
        {
            return NameTools(members).Select(member => $"{name}.{member}");
        }

        return [name.Length > 0 ? name : ReadText(tool, "type")];
    }

    private static string ReadText(JsonObject tool, string field) =>
        tool[field] is JsonValue value && value.TryGetValue(out string? text) ? text : "";

    private static string ReadSent(JsonObject call, string field) =>
        call.ContainsKey(field) ? call[field]?.ToJsonString() ?? "null" : "";
}

// The JSON text of each value, empty where the request does not send the field.
public sealed record Sampling(string Temperature, string TopP, string TopK);
