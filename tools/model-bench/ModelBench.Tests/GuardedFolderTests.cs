using System.Text.Json;
using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class GuardedFolderTests : IDisposable
{
    private const string CallId = "toolu_logged";

    private readonly GuardedCopy _guarded = new GuardedCopy(CopyKind.WithSkills);

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-guard");

    private readonly GuardFiles _files;

    public GuardedFolderTests() => _files = GuardHook.WriteSettings(_folder.Path, _guarded.Scope);

    public void Dispose()
    {
        _guarded.Dispose();
        _folder.Dispose();
    }

    [Theory]
    [InlineData("Write")]
    [InlineData("Edit")]
    public async Task Assert_the_started_guard_refuses_to_write_settings_without_a_flag(string tool)
    {
        string file = Path.Combine(_guarded.Scope.Copy, ".claude", "settings.json");

        string answer = await AskGuardAsync(tool, new { file_path = file }, _guarded.Scope.Copy);

        Assert.Contains("\"deny\"", answer, StringComparison.Ordinal);
        Assert.Empty(FindFlags(GuardedCalls.FormatFileCall(CallId, tool, file)));
    }

    [Fact]
    public async Task Assert_a_path_is_read_from_the_folder_the_shell_was_left_in()
    {
        const string command = "cat ../../tmp/notes.txt";

        string answer = await AskGuardAsync("Bash", new { command }, Path.Combine(_guarded.Scope.Copy, "src"));

        Assert.Contains("\"allow\"", answer, StringComparison.Ordinal);
        Assert.Empty(FindFlags(GuardedCalls.FormatCommand(CallId, command)));
    }

    [Fact]
    public async Task Assert_a_path_that_only_the_shells_folder_leads_outside_is_flagged()
    {
        const string command = "cat ../../notes.txt";

        string answer = await AskGuardAsync("Bash", new { command }, _guarded.Scope.Copy);

        Assert.Contains("\"deny\"", answer, StringComparison.Ordinal);
        Assert.Equal(["Bash: ../../notes.txt"], FindFlags(GuardedCalls.FormatCommand(CallId, command)));
    }

    private IReadOnlyList<string> FindFlags(string transcript) =>
        GuardHook.FindOutsideCalls(
            Transcript.Read(transcript),
            _files.LogFile,
            _guarded.Scope.WorkFolder,
            ShellWrapper.None).Stopped;

    private async Task<string> AskGuardAsync<T>(string tool, T input, string currentFolder)
    {
        ProcessRequest request = new ProcessRequest(
            FileName: "dotnet",
            Arguments:
            [
                typeof(GuardHook).Assembly.Location,
                GuardHook.Option,
                Path.Combine(_folder.Path, GuardHook.ScopeFileName),
                _files.LogFile,
            ],
            Environment: UserEnvironment.Read(),
            Folder: _guarded.Scope.Copy,
            Input: JsonSerializer.Serialize(
                new { tool_use_id = CallId, tool_name = tool, tool_input = input, cwd = currentFolder }),
            TimeLimit: TimeSpan.FromMinutes(1));
        Finished finished = Assert.IsType<Finished>(await ProcessRunner.RunAsync(request));
        Assert.True(finished.ExitCode == 0, finished.Errors);
        return finished.Output;
    }
}
