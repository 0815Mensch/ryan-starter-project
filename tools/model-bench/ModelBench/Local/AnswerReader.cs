using System.Net;
using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Local;

// Reads what an answer of either API says about itself, whole or as a stream of events.
internal sealed class AnswerReader
{
    private const string EventData = "data:";

    private const string WindowFull = "model_context_window_exceeded";

    private static readonly string[] TooLongMessages =
    [
        "prompt is too long",
        "prompt is longer than the context length",
        "maximum context length",
        "exceeds the context length",
        "exceeds the available context",
    ];

    private long _input;

    private long _output;

    private long _cacheRead;

    private long _cachedOfInput;

    private bool _isWindowFull;

    private string? _error;

    public static ModelAnswer Read(ModelApi api, HttpResponseMessage answer, string body)
    {
        AnswerReader reader = new AnswerReader();
        foreach (string part in Split(answer.Content.Headers.ContentType?.MediaType, body))
        {
            reader.ReadPart(part);
        }

        bool isRefused = !answer.IsSuccessStatusCode;
        bool canBeTooLong = !isRefused || answer.StatusCode == HttpStatusCode.BadRequest;
        bool isRefusedAsTooLong = canBeTooLong && reader.IsErrorTooLong();
        long cached = api == ModelApi.Responses ? reader._cachedOfInput : 0;
        return new ModelAnswer(
            Input: reader._input - cached,
            Output: reader._output,
            CacheRead: api == ModelApi.Responses ? cached : reader._cacheRead,
            IsTooLong: isRefusedAsTooLong || reader._isWindowFull,
            HasError: !isRefusedAsTooLong && (isRefused || reader._error is not null));
    }

    private static IEnumerable<string> Split(string? mediaType, string body) =>
        mediaType == "text/event-stream"
            ? body.Split('\n')
                .Where(line => line.StartsWith(EventData, StringComparison.Ordinal))
                .Select(line => line[EventData.Length..])
            : [body];

    private void ReadPart(string part)
    {
        try
        {
            JsonElement json = JsonElement.Parse(part);
            ReadUsage(FindUsage(json));
            _isWindowFull |= json.ReadText("stop_reason") == WindowFull
                || json.Find("delta").ReadText("stop_reason") == WindowFull;
            _error ??= FindError(json) ?? FindError(json.Find("response"));
        }
        catch (JsonException)
        {
            // The end mark of a stream and an event that was cut off say nothing.
        }
    }

    private static JsonElement FindUsage(JsonElement json)
    {
        JsonElement own = json.Find("usage");
        JsonElement ofMessage = json.Find("message").Find("usage");
        JsonElement ofResponse = json.Find("response").Find("usage");
        JsonElement[] places = [own, ofMessage, ofResponse];
        return Array.Find(places, usage => usage.ValueKind == JsonValueKind.Object);
    }

    private void ReadUsage(JsonElement usage)
    {
        _input = ReadLatest(usage, "input_tokens", _input);
        _output = ReadLatest(usage, "output_tokens", _output);
        _cacheRead = ReadLatest(usage, "cache_read_input_tokens", _cacheRead);
        _cachedOfInput = ReadLatest(usage.Find("input_tokens_details"), "cached_tokens", _cachedOfInput);
    }

    private static long ReadLatest(JsonElement usage, string name, long earlier) =>
        usage.Find(name).ValueKind == JsonValueKind.Number ? usage.ReadInteger(name) : earlier;

    private static string? FindError(JsonElement json)
    {
        JsonElement error = json.Find("error");
        return error.ValueKind switch
        {
            JsonValueKind.Object => error.ReadText("message"),
            JsonValueKind.String => error.ToString(),
            _ => null,
        };
    }

    private bool IsErrorTooLong() =>
        _error is string error
        && Array.Exists(TooLongMessages, message => error.Contains(message, StringComparison.OrdinalIgnoreCase));
}
