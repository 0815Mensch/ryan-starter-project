using System.Text.Json;

namespace ModelBench;

internal sealed class TranscriptReader
{
    private readonly Dictionary<string, Usage> _messages = [];
    private readonly List<ToolCall> _toolCalls = [];
    private string _sessionId = "";
    private string _model = "";
    private JsonElement? _result;

    public void Add(string line)
    {
        if (Parse(line) is not { } message)
        {
            return;
        }

        switch (Text(message, "type"))
        {
            case "system" when Text(message, "subtype") == "init":
                _sessionId = Text(message, "session_id");
                _model = Text(message, "model");
                break;
            case "assistant":
                AddMessage(message.GetProperty("message"));
                break;
            case "result":
                _result = message;
                break;
        }
    }

    public Transcript ToTranscript()
    {
        var reported = _result is { } result ? ReadUsage(result) : [];
        if (reported.Values.Any(HasTokens))
        {
            return new Transcript(ReadEnd(), reported, IsUsageOfThisCallOnly: false, _toolCalls);
        }

        var total = _messages.Values.Aggregate(Usage.None, (sum, usage) => sum + usage);
        var counted = new Dictionary<string, Usage> { [_model] = total };
        return new Transcript(ReadEnd(), counted, IsUsageOfThisCallOnly: true, _toolCalls);
    }

    private static bool HasTokens(Usage usage) =>
        usage.Input + usage.Output + usage.CacheWrite + usage.CacheRead > 0;

    private static JsonElement? Parse(string line)
    {
        if (!line.StartsWith('{'))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(line);
            return document.RootElement.Clone();
        }
        catch (JsonException)
        {
            // A line cut off when the session was stopped holds nothing to count.
            return null;
        }
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : "";

    private static long Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.GetInt64() : 0;

    private void AddMessage(JsonElement message)
    {
        if (message.TryGetProperty("usage", out var usage))
        {
            _messages[Text(message, "id")] = new Usage(
                Input: Number(usage, "input_tokens"),
                Output: Number(usage, "output_tokens"),
                CacheWrite: Number(usage, "cache_creation_input_tokens"),
                CacheRead: Number(usage, "cache_read_input_tokens"),
                Cost: null);
        }

        if (!message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (var block in content.EnumerateArray().Where(block => Text(block, "type") == "tool_use"))
        {
            _toolCalls.Add(new ToolCall(Text(block, "name"), block.GetProperty("input")));
        }
    }

    private SessionEnd ReadEnd()
    {
        if (_result is not { } result)
        {
            const string Reason = "the session ended without a result";
            return new FailedSession(SessionId: _sessionId, Model: _model, _messages.Count, Reason);
        }

        var turns = (int)Number(result, "num_turns");
        var isError = result.TryGetProperty("is_error", out var flag) && flag.GetBoolean();
        return isError || Text(result, "subtype") != "success"
            ? new FailedSession(SessionId: _sessionId, Model: _model, turns, ReadReason(result))
            : new FinishedSession(SessionId: _sessionId, Model: _model, turns, Text(result, "result"));
    }

    private static string ReadReason(JsonElement result)
    {
        var errors = result.TryGetProperty("errors", out var list)
            ? list.EnumerateArray().Select(error => error.ToString())
            : [];
        return string.Join(' ', errors.Prepend(Text(result, "result")).Prepend(Text(result, "subtype"))
            .Where(part => part.Length > 0));
    }

    private static Dictionary<string, Usage> ReadUsage(JsonElement result)
    {
        if (!result.TryGetProperty("modelUsage", out var models))
        {
            return [];
        }

        return models.EnumerateObject().ToDictionary(model => model.Name, ReadModelUsage);
    }

    private static Usage ReadModelUsage(JsonProperty model)
    {
        var usage = model.Value;
        decimal? cost = Model.IsCloudName(model.Name) && usage.TryGetProperty("costUSD", out var value)
            ? value.GetDecimal()
            : null;
        return new Usage(
            Input: Number(usage, "inputTokens"),
            Output: Number(usage, "outputTokens"),
            CacheWrite: Number(usage, "cacheCreationInputTokens"),
            CacheRead: Number(usage, "cacheReadInputTokens"),
            Cost: cost);
    }
}
