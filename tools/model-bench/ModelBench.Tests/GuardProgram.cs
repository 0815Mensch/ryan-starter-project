using System.Text.Json;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

internal static class GuardProgram
{
    public const string LoggedId = "toolu_logged";

    private const string SessionTranscript = "/sessions/this-one.jsonl";

    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);

    public static async Task<Finished> StartAsync(string input, string settingsFolder, ShellScope scope)
    {
        ProcessRequest request = new ProcessRequest(
            FileName: "dotnet",
            Arguments:
            [
                typeof(GuardHook).Assembly.Location,
                "--guard",
                Path.Combine(settingsFolder, GuardHook.ScopeFileName),
                Path.Combine(settingsFolder, GuardHook.LogFileName),
            ],
            Environment: Environment.GetEnvironmentVariables().Keys.Cast<string>().ToDictionary(
                name => name,
                name => Environment.GetEnvironmentVariable(name) ?? ""),
            Folder: scope.Copy,
            Input: input,
            TimeLimit: LongestWait);
        return Assert.IsType<Finished>(await ProcessRunner.RunAsync(request));
    }

    public static string FormatFileCall(string tool, string path, string transcriptFile = SessionTranscript) =>
        FormatToolCall(tool, new Dictionary<string, string> { ["file_path"] = path }, transcriptFile);

    public static string FormatToolCall(
        string tool,
        Dictionary<string, string> input,
        string transcriptFile = SessionTranscript) =>
        JsonSerializer.Serialize(new
        {
            tool_use_id = LoggedId,
            tool_name = tool,
            tool_input = input,
            transcript_path = transcriptFile,
        });
}
