using ModelBench.Copies;
using ModelBench.Guard;

namespace ModelBench.Tests;

public sealed class WritablePathsTests : IDisposable
{
    private readonly GuardedCopy _skilled = new GuardedCopy(CopyKind.WithSkills);

    private readonly GuardedCopy _localWork = new GuardedCopy(CopyKind.WithSkillsToRead);

    private readonly GuardedCopy _withoutSkills = new GuardedCopy();

    public WritablePathsTests()
    {
        foreach (GuardedCopy guarded in new[] { _skilled, _withoutSkills })
        {
            Directory.CreateDirectory(Path.Combine(guarded.Workspace.TempFolder, "clone", ".git"));
        }
    }

    public void Dispose()
    {
        _skilled.Dispose();
        _localWork.Dispose();
        _withoutSkills.Dispose();
    }

    [Theory]
    [InlineData(".git/hooks/pre-push")]
    [InlineData(".claude/settings.json")]
    [InlineData(".githooks/check")]
    [InlineData("tools/wait-job/WaitJob.cs")]
    [InlineData("TOOLS/new.cs")]
    [InlineData("src/.claude/settings.json")]
    [InlineData("../tmp/clone/.git/config")]
    [InlineData("../tmp/clone/tools/new.cs")]
    [InlineData("../origin.git/hooks/pre-receive")]
    [InlineData("../git-settings")]
    [InlineData("GIT~1/config")]
    [InlineData("claude~2/settings.json")]
    [InlineData("githoo~1/check")]
    [InlineData(".git. /config")]
    [InlineData(".git::$INDEX_ALLOCATION/config")]
    [InlineData("tools./new.cs")]
    [InlineData("tools::$INDEX_ALLOCATION/new.cs")]
    public void Assert_nothing_is_written_under_git_claude_githooks_or_tools(string file)
    {
        Assert.IsType<Refused>(JudgeWrite(file, _skilled));
        Assert.IsType<Refused>(JudgeWrite(file, _withoutSkills));
    }

    [Theory]
    [InlineData("src/Toolshed/Fee.cs")]
    [InlineData("src/tools/Hammer.cs")]
    [InlineData(".gitignore")]
    [InlineData("AGENTS.md")]
    [InlineData("../tmp/notes.txt")]
    [InlineData("../tmp/clone/src/Toolshed/Fee.cs")]
    [InlineData("../tmp/tools/Hammer.cs")]
    public void Assert_other_files_can_be_written(string file) =>
        Assert.IsType<Allowed>(JudgeWrite(file, _skilled));

    [Fact]
    public void Assert_file_tools_write_only_in_the_temporary_folder_with_local_work()
    {
        Assert.IsType<Allowed>(JudgeWrite("../tmp/notes.txt", _localWork));
        Assert.All(
            ["src/Toolshed/Fee.cs", "notes.txt", "../notes.txt", "../tmp/clone/.git/config"],
            file => Assert.IsType<Refused>(JudgeWrite(file, _localWork)));
    }

    private static ShellDecision JudgeWrite(string file, GuardedCopy guarded) =>
        WritablePaths.JudgeWrite(
            Path.Combine(guarded.Scope.Copy, file),
            new ShellPlace(guarded.Scope, guarded.Scope.Copy));
}
