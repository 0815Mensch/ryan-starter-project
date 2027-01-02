using System.Text.Json.Nodes;

namespace ModelBench.Local;

// Ollama runs some kinds of tool itself, such as a web search, so only those the wrapper runs pass.
internal static class ClientTools
{
    // Of the six wrappers none sends more than 21 tools, or a schema of more than 2,150 characters or 9 levels.
    private const int MostTools = 64;

    private const int MostSchemaCharacters = 16_384;

    private const int MostSchemaLevels = 16;

    private const string Group = "namespace";

    private static readonly string[] MessagesFields =
    [
        "type", "name", "description", "input_schema", "defer_loading",
    ];

    private static readonly string[] ResponsesFields =
    [
        "type", "name", "description", "parameters", "strict", "defer_loading",
    ];

    private static readonly string[] SchemaFields = ["input_schema", "parameters"];

    public static JsonArray Keep(ModelApi api, JsonArray tools)
    {
        JsonArray kept = [];
        int free = MostTools;
        foreach (JsonObject tool in ListPassing(api, tools))
        {
            if (free == 0)
            {
                break;
            }

            JsonObject passed = KnownFields.Keep(tool, api == ModelApi.Messages ? MessagesFields : ResponsesFields);
            free--;
            if (IsGroup(tool))
            {
                JsonArray members = KeepMembers(api, tool, most: free);
                passed["tools"] = members;
                free -= members.Count;
            }

            kept.Add(passed);
        }

        return kept;
    }

    private static JsonArray KeepMembers(ModelApi api, JsonObject group, int most) =>
        new JsonArray(
        [
            .. ListPassing(api, group["tools"] as JsonArray ?? [])
                .Where(member => !IsGroup(member))
                .Take(most)
                .Select(member => KnownFields.Keep(member, ResponsesFields)),
        ]);

    private static IEnumerable<JsonObject> ListPassing(ModelApi api, JsonArray tools) =>
        tools.OfType<JsonObject>().Where(tool => IsRunByClient(api, tool) && HasSchemaWithinLimits(tool));

    private static bool IsGroup(JsonObject tool) => ReadType(tool) == Group;

    private static bool IsRunByClient(ModelApi api, JsonObject tool) => ReadType(tool) switch
    {
        null => api == ModelApi.Messages && !tool.ContainsKey("type"),
        "custom" => true,
        "function" or Group => api == ModelApi.Responses,
        _ => false,
    };

    private static string? ReadType(JsonObject tool) =>
        tool["type"] is JsonValue value && value.TryGetValue(out string? type) ? type : null;

    private static bool HasSchemaWithinLimits(JsonObject tool) =>
        SchemaFields
            .Select(name => tool[name])
            .OfType<JsonNode>()
            .All(schema => CountLevels(schema) <= MostSchemaLevels
                && schema.ToJsonString().Length <= MostSchemaCharacters);

    private static int CountLevels(JsonNode? node) => node switch
    {
        JsonObject fields => 1 + fields.Select(field => CountLevels(field.Value)).DefaultIfEmpty().Max(),
        JsonArray items => 1 + items.Select(CountLevels).DefaultIfEmpty().Max(),
        _ => 0,
    };
}
