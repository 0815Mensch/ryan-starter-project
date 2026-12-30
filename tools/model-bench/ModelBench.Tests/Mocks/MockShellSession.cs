using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockShellSession(
    Action<SessionRequest> work,
    IReadOnlyList<string> commands,
    IReadOnlyDictionary<string, string> userVariables) : ISessionRunner
{
    public const string CallId = "toolu_build";

    private readonly List<ProcessOutcome> _commandOutcomes = [];

    public IReadOnlyList<ProcessOutcome> CommandOutcomes => _commandOutcomes;

    public async Task<SessionRun> RunAsync(SessionRequest request)
    {
        work(request);
        foreach (string command in commands)
        {
            string answered = await AskGuardAsync(request, command);
            _commandOutcomes.Add(await UserShell.RunAsync(request.Folder, answered, userVariables, input: ""));
        }

        MockSessions.LogRecordedCalls(request);
        return MockSessions.CreateRun(MockSessions.ReadFixture("session.jsonl"));
    }

    private async Task<string> AskGuardAsync(SessionRequest request, string command)
    {
        string settings = await File.ReadAllTextAsync(request.SettingsFile);
        JsonElement hook = JsonElement
            .Parse(settings)
            .GetProperty("hooks")
            .GetProperty("PreToolUse")[0]
            .GetProperty("hooks")[0];
        string call = JsonSerializer.Serialize(
            new { tool_use_id = CallId, tool_name = "Bash", tool_input = new { command } });
        ProcessOutcome answer = await UserShell.RunAsync(
            request.Folder,
            hook.GetProperty("command").GetString() ?? "",
            userVariables,
            input: call);
        return JsonElement
            .Parse(answer.Output)
            .GetProperty("hookSpecificOutput")
            .GetProperty("updatedInput")
            .GetProperty("command")
            .GetString() ?? "";
    }
}
