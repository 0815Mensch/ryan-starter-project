using System.Text.Json.Nodes;

namespace ModelBench.Local;

// Ollama has parsers of its own for images and files, and reads a field name whatever its case.
internal static class Conversation
{
    private const string LeftOut = "[Left out: the benchmark passes on text only.]";

    private const string TypeField = "type";

    private const string TextField = "text";

    private const string UntypedMessage = "message";

    private static readonly string[] PartsInside = ["content", "output", "summary"];

    private static readonly string[] TextFields = [TypeField, TextField];

    private static readonly string[] CallOutputFields = [TypeField, "id", "call_id", "name", "namespace", "output"];

    private static readonly Dictionary<string, string[]> FieldsByType =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [UntypedMessage] = [TypeField, "id", "role", "content"],
            ["text"] = TextFields,
            ["input_text"] = TextFields,
            ["output_text"] = TextFields,
            ["summary_text"] = TextFields,
            ["reasoning_text"] = TextFields,
            ["refusal"] = [TypeField, "refusal"],
            ["encrypted_content"] = [TypeField, "encrypted_content"],
            ["thinking"] = [TypeField, "thinking", "signature"],
            ["tool_use"] = [TypeField, "id", "name", "input"],
            ["tool_result"] = [TypeField, "tool_use_id", "content", "is_error"],
            ["tool_reference"] = [TypeField, "tool_name"],
            ["function_call"] = [TypeField, "id", "call_id", "name", "namespace", "arguments"],
            ["custom_tool_call"] = [TypeField, "id", "call_id", "name", "namespace", "input"],
            ["function_call_output"] = CallOutputFields,
            ["custom_tool_call_output"] = CallOutputFields,
            ["reasoning"] = [TypeField, "id", "summary", "content", "encrypted_content"],
            ["agent_message"] = [TypeField, "id", "author", "recipient", "content"],
        };

    // Ollama refuses or skips a type it does not know, and unpacks a `compaction` into images and tools.
    private static readonly string[] FieldsOfOtherTypes = [TypeField];

    private static readonly Dictionary<string, string> NoteTypes =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["image"] = "text",
            ["document"] = "text",
            ["input_image"] = "input_text",
            ["input_file"] = "input_text",
        };

    public static JsonNode? Keep(JsonNode? found) => found switch
    {
        JsonArray parts => new JsonArray([.. parts.Select(Keep)]),
        JsonObject part => KeepPart(part),
        _ => found?.DeepClone(),
    };

    private static JsonObject KeepPart(JsonObject part)
    {
        string type = ReadType(part);
        if (NoteTypes.TryGetValue(type, out string? noteType))
        {
            return new JsonObject { [TypeField] = noteType, [TextField] = LeftOut };
        }

        IEnumerable<string> names = FieldsByType.GetValueOrDefault(type, FieldsOfOtherTypes).Where(part.ContainsKey);
        return new JsonObject(names.Select(name => KeyValuePair.Create(
            name,
            PartsInside.Contains(name) ? Keep(part[name]) : part[name]?.DeepClone())));
    }

    private static string ReadType(JsonObject part) => part[TypeField] switch
    {
        null => UntypedMessage,
        JsonValue value when value.TryGetValue(out string? type) => type,
        _ => "",
    };
}
