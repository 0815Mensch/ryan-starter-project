using ModelBench.Copies;
using ModelBench.Guard;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed class GuardTemporaryFolderTests : IDisposable
{
    private readonly GuardedCopy _guarded = new GuardedCopy();

    private readonly TemporaryFolder _folder = TemporaryFolder.Create("test-guard");

    public GuardTemporaryFolderTests() => GuardHook.WriteSettings(_folder.Path, _guarded.Scope);

    public void Dispose()
    {
        _guarded.Dispose();
        _folder.Dispose();
    }

    [Theory]
    [InlineData("Read", "file_path", "push.txt")]
    [InlineData("Write", "file_path", "push.txt")]
    [InlineData("Edit", "file_path", "next.md")]
    [InlineData("Glob", "path", "")]
    [InlineData("Grep", "path", "")]
    [InlineData("Glob", "pattern", "**/*")]
    [InlineData("Glob", "pattern", "*.txt")]
    [InlineData("Read", "file_path", "clone/.claude/skills/review-pass/SKILL.md")]
    public async Task Assert_the_started_guard_allows_a_file_tool_in_the_temporary_folder(
        string tool,
        string field,
        string name)
    {
        string path = Path.Combine(_guarded.Workspace.TempFolder, name);

        Finished finished = await StartGuardAsync(FormatCall(tool, field, path));

        Assert.Contains("\"permissionDecision\":\"allow\"", finished.Output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("*/push.txt")]
    [InlineData("/../*/../tmp/push.txt")]
    public async Task Assert_the_started_guard_leaves_a_search_starting_outside_the_temporary_folder_to_Claude_Code(
        string afterTheFolder)
    {
        string pattern = _guarded.Workspace.TempFolder + afterTheFolder;

        Finished finished = await StartGuardAsync(FormatCall("Glob", "pattern", pattern));

        Assert.Equal("", finished.Output.Trim());
    }

    [Fact]
    public async Task Assert_the_started_guard_still_refuses_to_write_settings_in_the_temporary_folder()
    {
        string path = Path.Combine(_guarded.Workspace.TempFolder, "clone", ".claude", "settings.json");

        Finished finished = await StartGuardAsync(FormatCall("Write", "file_path", path));

        Assert.Contains("\"permissionDecision\":\"deny\"", finished.Output, StringComparison.Ordinal);
    }

    private static string FormatCall(string tool, string field, string value) =>
        GuardProgram.FormatToolCall(tool, new Dictionary<string, string> { [field] = value });

    private Task<Finished> StartGuardAsync(string input) =>
        GuardProgram.StartAsync(input, _folder.Path, _guarded.Scope);
}
