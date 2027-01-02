using System.Net;
using System.Text;
using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Local;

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

    private readonly StringBuilder _text = new StringBuilder();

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
            HasError: !isRefusedAsTooLong && (isRefused || reader._error is not null))
        {
            IsCrash = reader.IsErrorOfTheServer(),
            IsPromptRefused = isRefusedAsTooLong,
            Text = reader._text.ToString(),
        };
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
            ReadText(json);
        }
        catch (JsonException)
        {
            // The end mark of a stream and an event that was cut off say nothing.
        }
    }

    private void ReadText(JsonElement json)
    {
        JsonElement delta = json.Find("delta");
        _text.Append((json.ReadText("type"), delta.ReadText("type")) switch
        {
            ("response.output_text.delta", _) => json.ReadText("delta"),
            (_, "text_delta") => delta.ReadText("text"),
            ("content_block_start", _) => "\n",
            _ => "",
        });

        IEnumerable<JsonElement> items = json.ReadList("output").SelectMany(item => item.ReadList("content"));
        foreach (JsonElement block in json.ReadList("content").Concat(items))
        {
            _text.Append(block.ReadText("text")).Append('\n');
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

    private bool IsErrorOfTheServer() => _error is string error && ServerTrouble.IsNamedIn(error);

    private bool IsErrorTooLong() =>
        _error is string error
        && Array.Exists(TooLongMessages, message => error.Contains(message, StringComparison.OrdinalIgnoreCase));
}
