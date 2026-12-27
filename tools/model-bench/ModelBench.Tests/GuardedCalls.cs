using System.Text.Json;

namespace ModelBench.Tests;

internal static class GuardedCalls
{
    public const string ValidationError =
        "<tool_use_error>InputValidationError: Bash failed due to the following issues:\n"
        + "The required parameter `command` is missing</tool_use_error>";

    public static string FormatCall(string id) =>
        FormatEvent(
            "assistant",
            new { type = "tool_use", id, name = "Bash", input = new { command = "dotnet build" } });

    public static string FormatResult(string id, string content) =>
        FormatEvent("user", new { type = "tool_result", tool_use_id = id, content });

    private static string FormatEvent<T>(string type, T block) =>
        JsonSerializer.Serialize(new { type, message = new { content = new[] { block } } });
}
