using System.Text.Json;

namespace ModelBench.Sessions;

public sealed record Transcript(
    string InitModel,
    string SessionId,
    string WrapperVersion,
    IReadOnlyList<ToolCall> ToolCalls,
    JsonElement? ResultEvent,
    JsonElement? RateLimit,
    bool HasUnreadableLines)
{
    public static Transcript Read(string output)
    {
        string[] lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        JsonElement[] events = [.. lines.Select(ReadEvent).OfType<JsonElement>()];
        JsonElement init = SelectType(events, "system").FirstOrDefault(entry => ReadText(entry, "subtype") == "init");
        return new Transcript(
            InitModel: ReadText(init, "model"),
            SessionId: ReadText(init, "session_id"),
            WrapperVersion: ReadText(init, "claude_code_version"),
            ToolCalls: [.. SelectType(events, "assistant").SelectMany(ReadToolCalls)],
            ResultEvent: SelectType(events, "result").Cast<JsonElement?>().LastOrDefault(),
            RateLimit: SelectType(events, "rate_limit_event").Select(ReadRateLimit).LastOrDefault(),
            HasUnreadableLines: events.Length < lines.Length);
    }

    private static JsonElement? ReadEvent(string line)
    {
        try
        {
            JsonElement entry = JsonElement.Parse(line);
            return entry.ValueKind == JsonValueKind.Object ? entry : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static IEnumerable<JsonElement> SelectType(JsonElement[] events, string type) =>
        events.Where(entry => ReadText(entry, "type") == type);

    private static IEnumerable<ToolCall> ReadToolCalls(JsonElement assistant)
    {
        JsonElement content = Find(Find(assistant, "message"), "content");
        IEnumerable<JsonElement> blocks = content.ValueKind == JsonValueKind.Array ? content.EnumerateArray() : [];
        return blocks
            .Where(block => ReadText(block, "type") == "tool_use")
            .Select(block => new ToolCall(ReadText(block, "id"), ReadText(block, "name"), Find(block, "input")));
    }

    private static JsonElement? ReadRateLimit(JsonElement entry) => Find(entry, "rate_limit_info");

    private static string ReadText(JsonElement element, string name)
    {
        JsonElement value = Find(element, name);
        return value.ValueKind == JsonValueKind.String ? value.ToString() : "";
    }

    private static JsonElement Find(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value)
            ? value
            : default;
}

public sealed record ToolCall(string Id, string Name, JsonElement Input);
