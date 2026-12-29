using System.Text.Json;
using ModelBench.Sessions;

namespace ModelBench.Tests.Mocks;

internal sealed class MockShellSession(
    Action<SessionRequest> work,
    IReadOnlyList<string> commands,
    IReadOnlyDictionary<string, string> userVariables) : ISessionRunner
{
    private readonly List<ProcessOutcome> _commandOutcomes = [];

    public IReadOnlyList<ProcessOutcome> CommandOutcomes => _commandOutcomes;

    public async Task<SessionRun> RunAsync(SessionRequest request)
    {
        work(request);
        foreach (string command in commands)
        {
            string answered = await AskGuardAsync(request, command);
            _commandOutcomes.Add(await RunInShellAsync(request, answered, input: ""));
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
            new { tool_use_id = "toolu_build", tool_name = "Bash", tool_input = new { command } });
        ProcessOutcome answer =
            await RunInShellAsync(request, hook.GetProperty("command").GetString() ?? "", input: call);
        return JsonElement
            .Parse(answer.Output)
            .GetProperty("hookSpecificOutput")
            .GetProperty("updatedInput")
            .GetProperty("command")
            .GetString() ?? "";
    }

    private Task<ProcessOutcome> RunInShellAsync(SessionRequest request, string shellCommand, string input) =>
        ProcessRunner.RunAsync(new ProcessRequest(
            FileName: "bash",
            Arguments: ["-c", shellCommand],
            Environment: userVariables,
            Folder: request.Folder,
            Input: input,
            TimeLimit: request.TimeLeft));
}
