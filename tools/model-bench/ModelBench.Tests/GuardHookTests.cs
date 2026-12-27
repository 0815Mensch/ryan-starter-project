using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class GuardHookTests : IDisposable
{
    private const string LoggedId = "toolu_logged";

    private const int BlockingExitCode = 2;

    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan TimeForAStart = TimeSpan.FromSeconds(1);

    private readonly GuardedCopy _guarded = new GuardedCopy();

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-guard");

    private readonly GuardFiles _files;

    public GuardHookTests() => _files = GuardHook.WriteSettings(_folder.Path, _guarded.Scope);

    public void Dispose()
    {
        _guarded.Dispose();
        _folder.Dispose();
    }

    [Theory]
    [InlineData("ls", "deny")]
    [InlineData("dotnet build", "allow")]
    public async Task Assert_the_started_guard_logs_and_answers(string command, string decision)
    {
        Finished finished = await StartGuardAsync(FormatCall(LoggedId, command));

        Assert.True(finished.ExitCode == 0, finished.Errors);
        JsonElement answer = JsonElement.Parse(finished.Output).GetProperty("hookSpecificOutput");
        Assert.Equal("PreToolUse", answer.GetProperty("hookEventName").GetString());
        Assert.Equal(decision, answer.GetProperty("permissionDecision").GetString());
        JsonElement logged = JsonElement.Parse(Assert.Single(await ReadLogAsync()));
        Assert.Equal(LoggedId, logged.GetProperty("tool_use_id").GetString());
        Assert.Equal("Bash", logged.GetProperty("tool_name").GetString());
        Assert.Equal(command, logged.GetProperty("tool_input").GetProperty("command").GetString());
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("")]
    [InlineData("{}")]
    public async Task Assert_a_crashing_guard_exits_2(string input)
    {
        Finished finished = await StartGuardAsync(input);

        Assert.Equal(BlockingExitCode, finished.ExitCode);
        Assert.Equal("", finished.Output);
        Assert.NotEqual("", finished.Errors);
    }

    [Fact]
    public async Task Assert_a_guard_without_its_scope_exits_2()
    {
        File.Delete(ScopeFile);

        Finished finished = await StartGuardAsync(FormatCall(LoggedId, "dotnet build"));

        Assert.Equal(BlockingExitCode, finished.ExitCode);
    }

    [Fact]
    public async Task Assert_the_guard_waits_while_another_one_writes_the_log()
    {
        Task<Finished> waiting;
        await using (FileStream other = File.Open(_files.LogFile, FileMode.Append, FileAccess.Write, FileShare.None))
        {
            waiting = StartGuardAsync(FormatCall(LoggedId, "ls"));
            await Task.Delay(TimeForAStart, TestContext.Current.CancellationToken);
            other.Write("the other call\n"u8);
        }

        Assert.Equal(0, (await waiting).ExitCode);
        string[] lines = await ReadLogAsync();
        Assert.Equal(2, lines.Length);
        Assert.Equal("the other call", lines[0]);
        Assert.Contains(LoggedId, lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_settings_block_each_shell_call_when_the_guard_fails()
    {
        string settings = await File.ReadAllTextAsync(_files.SettingsFile, TestContext.Current.CancellationToken);

        JsonElement entry = Assert.Single(
            JsonElement.Parse(settings).GetProperty("hooks").GetProperty("PreToolUse").EnumerateArray());
        JsonElement hook = Assert.Single(entry.GetProperty("hooks").EnumerateArray());
        Assert.Equal("Bash", entry.GetProperty("matcher").GetString());
        Assert.Equal("command", hook.GetProperty("type").GetString());
        Assert.Equal("block", hook.GetProperty("onFailure").GetString());
        string command = hook.GetProperty("command").GetString() ?? "";
        Assert.DoesNotContain('\\', command);
        Assert.Matches("""^dotnet "[^"]+ModelBench\.dll" --guard "[^"]+" "[^"]+"$""", command);
    }

    [Fact]
    public void Assert_a_call_with_a_result_that_is_not_logged_is_unguarded()
    {
        File.WriteAllText(_files.LogFile, $$"""{"tool_use_id":"{{LoggedId}}"}""" + "\n");
        Transcript transcript = ReadTranscript(
            GuardedCalls.FormatCall(LoggedId),
            GuardedCalls.FormatResult(LoggedId, "built"),
            GuardedCalls.FormatCall("toolu_missed"),
            GuardedCalls.FormatResult("toolu_missed", "built"));

        Assert.Equal(["toolu_missed"], GuardHook.FindUnguarded(transcript, _files.LogFile));
    }

    [Fact]
    public void Assert_every_answered_call_is_unguarded_without_a_log()
    {
        Transcript transcript = ReadTranscript(
            GuardedCalls.FormatCall("toolu_missed"),
            GuardedCalls.FormatResult("toolu_missed", "built"));

        Assert.Equal(["toolu_missed"], GuardHook.FindUnguarded(transcript, _files.LogFile));
    }

    private static Transcript ReadTranscript(params string[] lines) => Transcript.Read(string.Join('\n', lines));

    private static string FormatCall(string id, string command) =>
        JsonSerializer.Serialize(new { tool_use_id = id, tool_name = "Bash", tool_input = new { command } });

    private async Task<Finished> StartGuardAsync(string input)
    {
        ProcessRequest request = new ProcessRequest(
            FileName: "dotnet",
            Arguments: [typeof(GuardHook).Assembly.Location, "--guard", ScopeFile, _files.LogFile],
            Environment: Environment.GetEnvironmentVariables().Keys.Cast<string>().ToDictionary(
                name => name,
                name => Environment.GetEnvironmentVariable(name) ?? ""),
            Folder: _guarded.Scope.Copy,
            Input: input,
            TimeLimit: LongestWait);
        return Assert.IsType<Finished>(await ProcessRunner.RunAsync(request));
    }

    private string ScopeFile => Path.Combine(_folder.Path, GuardHook.ScopeFileName);

    private Task<string[]> ReadLogAsync() =>
        File.ReadAllLinesAsync(_files.LogFile, TestContext.Current.CancellationToken);
}
