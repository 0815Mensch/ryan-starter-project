using System.Net;
using System.Text.Json;

namespace ModelBench.Tests.Mocks;

// The script of the mock server that is started by hand: a JSON list of answers, given in order.
public static class MockScript
{
    public static IReadOnlyList<MockAnswer> Read(string json) =>
        [.. JsonElement.Parse(json).EnumerateArray().Select(ReadAnswer)];

    private static MockAnswer ReadAnswer(JsonElement entry)
    {
        MockAnswer answer = ReadKind(entry);
        return entry.TryGetProperty("inputTokens", out JsonElement tokens)
            ? answer with { InputTokens = tokens.GetInt64() }
            : answer;
    }

    private static MockAnswer ReadKind(JsonElement entry)
    {
        if (entry.TryGetProperty("text", out JsonElement text))
        {
            return new TextAnswer(text.ToString());
        }

        if (entry.TryGetProperty("tool", out JsonElement tool))
        {
            return new ToolAnswer(tool.GetProperty("name").ToString(), tool.GetProperty("input").GetRawText());
        }

        return entry.TryGetProperty("error", out JsonElement error)
            ? new ErrorAnswer(
                (HttpStatusCode)error.GetProperty("status").GetInt32(),
                error.GetProperty("message").ToString())
            : throw new FormatException($"Not an answer of a script: {entry}");
    }
}
