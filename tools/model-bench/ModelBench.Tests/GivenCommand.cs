using System.Text.Json;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

internal static class GivenCommand
{
    public static ToolCall CreateCall(string command) =>
        new ToolCall(
            Id: "toolu_1",
            Name: nameof(SessionTool.Bash),
            Input: JsonSerializer.SerializeToElement(new { command }));

    public static IReadOnlyList<string> FindOutsidePaths(string command, PathScope scope) =>
        OutsidePaths.FindInCalls([CreateCall(command)], scope);
}
