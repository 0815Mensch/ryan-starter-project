using System.Text.Json;
using System.Text.RegularExpressions;
using ModelBench.Running;

namespace ModelBench.Sessions;

public sealed record Transcript(
    string InitModel,
    string SessionId,
    string WrapperVersion,
    IReadOnlyList<ToolCall> ToolCalls,
    IReadOnlyList<ToolResult> ToolResults,
    IReadOnlyList<MessageUsage> Messages,
    JsonElement? ResultEvent,
    JsonElement? RateLimit,
    bool HasUnreadableLines)
{
    private const string NoModel = "<synthetic>"; // Claude Code names it in messages it wrote itself.

    private const string SummaryStart = "This session is being continued"; // Claude Code begins a compaction with it.

    public bool CountsEveryRequest { get; init; }

    public LaunchSurface? LaunchSurface { get; init; }

    public int Compactions { get; private init; }

    public int Requests => Messages.Count + Compactions;

    public int Turns => (CountsEveryRequest, ResultEvent) switch
    {
        (true, _) => Requests,
        (false, JsonElement result) => (int)result.ReadInteger("num_turns"),
        (false, null) => Messages.Count,
    };

    public IReadOnlyList<SubagentText> SubagentTexts { get; private init; } = [];

    public IReadOnlyList<ReviewPass> Reviews =>
    [
        .. ToolCalls
            .Where(call => call.Name == ClaudeCommand.SubagentTool && !HasFailed(call))
            .Select(ReadReview)
            .Where(review => review.Kind.Length > 0),
    ];

    public IReadOnlyList<string> ReviewKinds => [.. Reviews.Select(review => review.Kind)];

    public static Transcript Read(string output)
    {
        string[] lines = JsonReading.SplitLines(output);
        JsonElement[] events = [.. JsonReading.ReadObjects(output)];
        JsonElement[] messages = [.. SelectMessages(events, "assistant")];
        JsonElement init = SelectType(events, "system").FirstOrDefault(entry => entry.ReadText("subtype") == "init");
        return new Transcript(
            InitModel: init.ReadText("model"),
            SessionId: init.ReadText("session_id"),
            WrapperVersion: init.ReadText("claude_code_version"),
            ToolCalls: [.. messages.SelectMany(ReadToolCalls)],
            ToolResults: [.. SelectType(events, "user").SelectMany(ReadToolResults)],
            Messages: ReadUsage(messages),
            ResultEvent: SelectType(events, "result").Cast<JsonElement?>().LastOrDefault(),
            RateLimit: SelectType(events, "rate_limit_event").Select(ReadRateLimit).LastOrDefault(),
            HasUnreadableLines: events.Length < lines.Length)
        {
            LaunchSurface = init.ValueKind == JsonValueKind.Object ? LaunchSurface.Read(init) : null,
            Compactions = SelectType(events, "user").Count(IsCompaction),
            SubagentTexts = [.. SelectType(events, "assistant").SelectMany(ReadSubagentTexts)],
        };
    }

    private bool HasFailed(ToolCall call) => ToolResults.Any(result => result.CallId == call.Id && result.IsError);

    private ReviewPass ReadReview(ToolCall call)
    {
        string prompt = call.Input.ReadText("prompt");
        string kind = ReviewPrompt.IsReview(prompt) ? ReviewPrompt.ReadKind(prompt) : "";
        ReviewVerdict answered = FindVerdict(
            ToolResults.Where(result => result.CallId == call.Id).Select(result => result.Answer));
        return new ReviewPass(
            kind,
            answered != ReviewVerdict.Unreadable
                ? answered
                : FindVerdict(SubagentTexts.Where(said => said.CallId == call.Id).Select(said => said.Text)));
    }

    private static ReviewVerdict FindVerdict(IEnumerable<string> texts) =>
        ReviewVerdicts.FindLast(string.Join('\n', texts));

    private static IEnumerable<SubagentText> ReadSubagentTexts(JsonElement entry)
    {
        string callId = entry.ReadText("parent_tool_use_id");
        return callId.Length == 0
            ? []
            : entry.Find("message").ReadList("content")
                .SelectMany(ReadSaid)
                .Select(text => new SubagentText(callId, text));
    }

    // A subagent may give its report as text or as the input of a tool that hands it back.
    private static IEnumerable<string> ReadSaid(JsonElement block)
    {
        JsonElement input = block.Find("input");
        return input.ValueKind == JsonValueKind.Object
            ? input.EnumerateObject()
                .Where(field => field.Value.ValueKind == JsonValueKind.String)
                .Select(field => field.Value.ToString())
            : [block.ReadText("text")];
    }

    private static string ReadAnswer(JsonElement block)
    {
        JsonElement content = block.Find("content");
        return content.ValueKind == JsonValueKind.Array
            ? string.Join('\n', content.EnumerateArray().Select(part => part.ReadText("text")))
            : block.ReadText("content");
    }

    private static bool IsCompaction(JsonElement entry) =>
        entry.Find("isSynthetic").ValueKind == JsonValueKind.True
        && entry.Find("message").ReadList("content").Any(block =>
            block.ReadText("text").StartsWith(SummaryStart, StringComparison.Ordinal));

    private static IEnumerable<JsonElement> SelectType(JsonElement[] events, string type) =>
        events.Where(entry => entry.ReadText("type") == type);

    private static IEnumerable<JsonElement> SelectMessages(JsonElement[] events, string type) =>
        SelectType(events, type).Select(entry => entry.Find("message"));

    private static IEnumerable<ToolCall> ReadToolCalls(JsonElement message) =>
        SelectType([.. message.ReadList("content")], "tool_use")
            .Select(block => new ToolCall(block.ReadText("id"), block.ReadText("name"), block.Find("input")));

    private static IEnumerable<ToolResult> ReadToolResults(JsonElement entry)
    {
        HashSet<string> refused = entry.ReadList("tool_result_meta")
            .Where(meta => meta.ReadText("non_execution_kind").Length > 0)
            .Select(meta => meta.ReadText("id"))
            .ToHashSet(StringComparer.Ordinal);
        return SelectType([.. entry.Find("message").ReadList("content")], "tool_result")
            .Select(block => new ToolResult(CallId: block.ReadText("tool_use_id"), Text: block.ReadText("content"))
            {
                Answer = ReadAnswer(block),
                IsError = block.Find("is_error").ValueKind == JsonValueKind.True,
                IsRefused = refused.Contains(block.ReadText("tool_use_id")),
            });
    }

    private static MessageUsage[] ReadUsage(JsonElement[] messages) =>
    [
        .. messages
            .Select(ReadUsage)
            .Where(message => message.Id.Length > 0 && message.Model != NoModel)
            .DistinctBy(message => message.Id),
    ];

    private static MessageUsage ReadUsage(JsonElement message)
    {
        JsonElement usage = message.Find("usage");
        TokenCount tokens = new TokenCount(
            Input: usage.ReadInteger("input_tokens"),
            Output: usage.ReadInteger("output_tokens"),
            CacheWrite: usage.ReadInteger("cache_creation_input_tokens"),
            CacheRead: usage.ReadInteger("cache_read_input_tokens"),
            CostUsd: 0,
            IsCostComplete: false);
        return new MessageUsage(message.ReadText("id"), message.ReadText("model"), tokens);
    }

    private static JsonElement? ReadRateLimit(JsonElement entry) => entry.Find("rate_limit_info");
}

internal static partial class ReviewPrompt
{
    private const string ReviewSkill = "review-pass";

    public static bool IsReview(string prompt) => prompt.Contains(ReviewSkill, StringComparison.Ordinal);

    public static bool OpensAReview(string text) => OpeningSentence().IsMatch(text);

    public static string ReadKind(string prompt) => KindField().Match(prompt).Groups["kind"].Value;

    [GeneratedRegex(@"\A\s*(?<prefixOfPi>Task:\s+)?Read\s+`?\.claude/skills/review-pass/SKILL\.md")]
    private static partial Regex OpeningSentence();

    [GeneratedRegex(@"\bKind:[\s*_`]*(?<kind>[A-Za-z]+)", RegexOptions.IgnoreCase)]
    private static partial Regex KindField();
}

public sealed record ToolCall(string Id, string Name, JsonElement Input);

public sealed record ToolResult(string CallId, string Text)
{
    public const string NotTaken = "<tool_use_error>"; // Claude Code did not take the call as it was written.

    public string Answer { get; init; } = "";

    public bool IsError { get; init; }

    public bool IsRefused { get; init; }

    public bool DidNotRun => IsRefused || Text.StartsWith(NotTaken, StringComparison.Ordinal);
}

public sealed record SubagentText(string CallId, string Text);

public sealed record MessageUsage(string Id, string Model, TokenCount Tokens);

internal static class JsonReading
{
    public static string[] SplitLines(string output) =>
        output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public static IEnumerable<JsonElement> ReadObjects(string output) =>
        SplitLines(output).Select(ReadObject).OfType<JsonElement>();

    public static JsonElement ReadValue(string text)
    {
        try
        {
            return JsonElement.Parse(text);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    public static JsonElement Find(this JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value)
            ? value
            : default;

    public static string ReadText(this JsonElement element, string name)
    {
        JsonElement value = element.Find(name);
        return value.ValueKind == JsonValueKind.String ? value.ToString() : "";
    }

    public static long ReadInteger(this JsonElement element, string name)
    {
        JsonElement value = element.Find(name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out long number) ? number : 0;
    }

    public static decimal ReadDecimal(this JsonElement element, string name)
    {
        JsonElement value = element.Find(name);
        return value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out decimal number) ? number : 0;
    }

    public static IEnumerable<JsonElement> ReadList(this JsonElement element, string name)
    {
        JsonElement value = element.Find(name);
        return value.ValueKind == JsonValueKind.Array ? value.EnumerateArray() : [];
    }

    private static JsonElement? ReadObject(string line)
    {
        JsonElement entry = ReadValue(line);
        return entry.ValueKind == JsonValueKind.Object ? entry : null;
    }
}
