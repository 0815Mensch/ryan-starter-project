using System.Text.Json;

namespace ModelBench.Tests;

internal static class GuardedCalls
{
    public const string ValidationError =
        "<tool_use_error>InputValidationError: Bash failed due to the following issues:\n"
        + "The required parameter `command` is missing</tool_use_error>";

    public const string TextNotFound =
        "<tool_use_error>String to replace not found in file.\nString: seven</tool_use_error>";

    public static string FormatCall(string id) => FormatCommand(id, "dotnet build");

    public static string FormatCommand(string id, string command) => FormatCall(id, "Bash", new { command });

    public static string FormatFileCall(string id, string tool, string path) =>
        FormatCall(id, tool, new { file_path = path });

    public static string FormatResult(string id, string content) =>
        FormatEvent("user", new { type = "tool_result", tool_use_id = id, content });

    public static string FormatRefusal(string id) => JsonSerializer.Serialize(new
    {
        type = "user",
        message = new
        {
            content = new[] { new { type = "tool_result", tool_use_id = id, content = "Outside your folder" } },
        },
        tool_result_meta = new[] { new { id, non_execution_kind = "permission-rule" } },
    });

    private static string FormatCall<T>(string id, string tool, T input) =>
        FormatEvent("assistant", new { type = "tool_use", id, name = tool, input });

    private static string FormatEvent<T>(string type, T block) =>
        JsonSerializer.Serialize(new { type, message = new { content = new[] { block } } });
}
