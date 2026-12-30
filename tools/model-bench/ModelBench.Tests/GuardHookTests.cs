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

    private static readonly ShellWrapper Wrapper = new ShellWrapper(["env", "-i"]);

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

    [Fact]
    public async Task Assert_an_allowed_command_is_handed_back_wrapped()
    {
        GuardHook.WriteSettings(_folder.Path, _guarded.Scope with { Wrapper = Wrapper });

        Finished finished = await StartGuardAsync(JsonSerializer.Serialize(new
        {
            tool_use_id = LoggedId,
            tool_name = "Bash",
            tool_input = new { command = "dotnet build -c 'Release'", timeout = 5000, description = "Büild" },
        }));

        JsonElement input =
            JsonElement.Parse(finished.Output).GetProperty("hookSpecificOutput").GetProperty("updatedInput");
        Assert.Equal(
            """'env' '-i' bash -c 'dotnet build -c '\''Release'\'''""",
            input.GetProperty("command").GetString());
        Assert.Equal(5000, input.GetProperty("timeout").GetInt32());
        Assert.Equal("Büild", input.GetProperty("description").GetString());
        JsonElement logged = JsonElement.Parse(Assert.Single(await ReadLogAsync()));
        Assert.Equal(
            "dotnet build -c 'Release'",
            logged.GetProperty("tool_input").GetProperty("command").GetString());
    }

    [Theory]
    [InlineData("ls")]
    [InlineData("dotnet build /etc/Shed.csproj")]
    public async Task Assert_a_refused_command_is_not_wrapped(string command)
    {
        Finished finished = await StartGuardAsync(FormatCall(LoggedId, command));

        Assert.Contains("\"deny\"", finished.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("updatedInput", finished.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ls")]
    [InlineData("")]
    [InlineData("curl https://example.com")]
    [InlineData("git push origin main")]
    [InlineData("cat /etc/passwd ~/.bashrc")]
    [InlineData("rm -r src & echo 'the carpenter'\\''s'")]
    [InlineData("echo exit 0 > .githooks/check && sh .githooks/check")]
    [InlineData("cat <<'END' > notes.txt\nthe carpenter's shelf\nEND")]
    public async Task Assert_in_a_sandbox_every_command_is_handed_back_wrapped(string command)
    {
        GuardHook.WriteSettings(_folder.Path, _guarded.Scope with { Wrapper = Wrapper });

        Finished finished = await StartGuardAsync(FormatCall(LoggedId, command));

        JsonElement answer = JsonElement.Parse(finished.Output).GetProperty("hookSpecificOutput");
        Assert.Equal("allow", answer.GetProperty("permissionDecision").GetString());
        Assert.Equal(
            Wrapper.Wrap(command),
            answer.GetProperty("updatedInput").GetProperty("command").GetString());
        Transcript transcript = ReadTranscript(GuardedCalls.FormatCommand(LoggedId, command));
        Assert.Empty(FindOutsidePaths(transcript, Wrapper));
    }

    [Theory]
    [InlineData("Read", "/tmp/build.log")]
    [InlineData("Edit", "/etc/x")]
    [InlineData("Write", "/etc/x")]
    public async Task Assert_in_a_sandbox_a_file_tool_is_still_refused_outside(string tool, string path)
    {
        GuardHook.WriteSettings(_folder.Path, _guarded.Scope with { Wrapper = Wrapper });

        Finished finished = await StartGuardAsync(FormatFileCall(tool, path));

        Assert.Contains("\"deny\"", finished.Output, StringComparison.Ordinal);
        Assert.Equal([$"{tool}: {path}"], FindOutsidePaths(Transcript.Read(""), Wrapper));
    }

    [Fact]
    public async Task Assert_in_a_sandbox_a_link_out_of_the_copy_is_still_refused()
    {
        GuardHook.WriteSettings(_folder.Path, _guarded.Scope with { Wrapper = Wrapper });
        LinkOrSkip.CreateFolderLink(Path.Combine(_guarded.Scope.Copy, "shortcut"), _folder.Path);

        Finished finished = await StartGuardAsync(FormatFileCall("Read", "shortcut/settings.json"));

        Assert.Contains("\"deny\"", finished.Output, StringComparison.Ordinal);
        Assert.Equal(["Read: shortcut/settings.json"], FindOutsidePaths(Transcript.Read(""), Wrapper));
    }

    [Theory]
    [InlineData("Read")]
    [InlineData("Edit")]
    [InlineData("Write")]
    public async Task Assert_the_started_guard_refuses_a_file_outside(string tool)
    {
        Finished finished = await StartGuardAsync(FormatFileCall(tool, "/etc/x"));

        JsonElement answer = JsonElement.Parse(finished.Output).GetProperty("hookSpecificOutput");
        Assert.Equal("deny", answer.GetProperty("permissionDecision").GetString());
        string reason = answer.GetProperty("permissionDecisionReason").GetString() ?? "";
        Assert.Contains($"{tool}: /etc/x", reason, StringComparison.Ordinal);
        Assert.Contains(_guarded.Scope.WorkFolder, reason, StringComparison.Ordinal);
        Assert.Equal([$"{tool}: /etc/x"], FindOutsidePaths(Transcript.Read("")));
    }

    [Theory]
    [InlineData("src/Fee.cs")]
    [InlineData("/sessions/this-one/tool-results/b1.txt")]
    [InlineData("../origin.git/config")]
    public async Task Assert_the_started_guard_leaves_other_files_to_Claude_Code(string path)
    {
        Finished finished = await StartGuardAsync(FormatFileCall("Read", path));

        Assert.Equal(new Finished(ExitCode: 0, Output: "", Errors: ""), finished);
        Assert.Empty(FindOutsidePaths(ReadTranscript(GuardedCalls.FormatFileCall(LoggedId, "Read", path))));
    }

    [Theory]
    [InlineData("Read", "file_path", "push.txt")]
    [InlineData("Write", "file_path", "push.txt")]
    [InlineData("Edit", "file_path", "next.md")]
    [InlineData("Glob", "path", "")]
    [InlineData("Grep", "path", "")]
    [InlineData("Read", "file_path", "clone/.claude/skills/review-pass/SKILL.md")]
    public async Task Assert_the_started_guard_allows_a_file_tool_in_the_temporary_folder(
        string tool,
        string field,
        string name)
    {
        string path = Path.Combine(_guarded.Workspace.TempFolder, name);

        Dictionary<string, string> input = new Dictionary<string, string> { [field] = path };

        Finished finished = await StartGuardAsync(FormatToolCall(tool, input));

        Assert.Contains("\"permissionDecision\":\"allow\"", finished.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_started_guard_still_refuses_to_write_settings_in_the_temporary_folder()
    {
        string path = Path.Combine(_guarded.Workspace.TempFolder, "clone", ".claude", "settings.json");

        Finished finished = await StartGuardAsync(FormatFileCall("Write", path));

        Assert.Contains("\"permissionDecision\":\"deny\"", finished.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_the_started_guard_answers_when_the_transcript_path_is_not_full()
    {
        Finished finished = await StartGuardAsync(
            FormatFileCall(tool: "Read", path: "/etc/x", transcriptFile: "sessions/this-one.jsonl"));

        Assert.True(finished.ExitCode == 0, finished.Errors);
        Assert.Contains("\"deny\"", finished.Output, StringComparison.Ordinal);
        Assert.Equal(
            Path.Combine(_guarded.Scope.Copy, "sessions", "this-one", "tool-results"),
            Assert.Single(GuardLog.ReadCalls(_files.LogFile)).SessionOutputFolder);
        Assert.Equal(["Read: /etc/x"], FindOutsidePaths(Transcript.Read("")));
    }

    [Fact]
    public async Task Assert_the_started_guard_refuses_a_build_behind_a_link_out_of_the_copy()
    {
        LinkOrSkip.CreateFolderLink(Path.Combine(_guarded.Scope.Copy, "shortcut"), _folder.Path);

        Finished finished = await StartGuardAsync(FormatCall(LoggedId, "dotnet build shortcut/Shed.csproj"));

        Assert.Contains("\"deny\"", finished.Output, StringComparison.Ordinal);
        Directory.Delete(Path.Combine(_guarded.Scope.Copy, "shortcut"));
        Assert.Equal(["Bash: shortcut/Shed.csproj"], FindOutsidePaths(Transcript.Read("")));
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
    public async Task Assert_the_settings_block_each_call_when_the_guard_fails()
    {
        string settings = await File.ReadAllTextAsync(_files.SettingsFile, TestContext.Current.CancellationToken);

        JsonElement entry = Assert.Single(
            JsonElement.Parse(settings).GetProperty("hooks").GetProperty("PreToolUse").EnumerateArray());
        JsonElement hook = Assert.Single(entry.GetProperty("hooks").EnumerateArray());
        Assert.Equal("Bash|Read|Edit|Write|Glob|Grep", entry.GetProperty("matcher").GetString());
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

    [Fact]
    public void Assert_an_unguarded_file_call_is_found_unless_it_never_ran()
    {
        Transcript transcript = ReadTranscript(
            GuardedCalls.FormatFileCall("toolu_missed", "Read", "src/Fee.cs"),
            GuardedCalls.FormatResult("toolu_missed", "7"),
            GuardedCalls.FormatFileCall("toolu_no_match", "Edit", "src/Fee.cs"),
            GuardedCalls.FormatResult("toolu_no_match", GuardedCalls.TextNotFound));

        Assert.Equal(["toolu_missed"], GuardHook.FindUnguarded(transcript, _files.LogFile));
    }

    private static Transcript ReadTranscript(params string[] lines) => Transcript.Read(string.Join('\n', lines));

    private static string FormatCall(string id, string command) =>
        JsonSerializer.Serialize(new { tool_use_id = id, tool_name = "Bash", tool_input = new { command } });

    private static string FormatFileCall(
        string tool,
        string path,
        string transcriptFile = "/sessions/this-one.jsonl") =>
        FormatToolCall(tool, new Dictionary<string, string> { ["file_path"] = path }, transcriptFile);

    private static string FormatToolCall(
        string tool,
        Dictionary<string, string> input,
        string transcriptFile = "/sessions/this-one.jsonl") =>
        JsonSerializer.Serialize(new
        {
            tool_use_id = LoggedId,
            tool_name = tool,
            tool_input = input,
            transcript_path = transcriptFile,
        });

    private IReadOnlyList<string> FindOutsidePaths(Transcript transcript) =>
        FindOutsidePaths(transcript, ShellWrapper.None);

    private IReadOnlyList<string> FindOutsidePaths(Transcript transcript, ShellWrapper wrapper) =>
        GuardHook.FindOutsidePaths(transcript, _files.LogFile, _guarded.Scope.WorkFolder, wrapper);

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
