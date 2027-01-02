using ModelBench.Copies;
using ModelBench.Sandbox;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class TakeoverTests : IDisposable
{
    private const string CheckFile = ".githooks/check";

    private const string CheckText = "exit 0";

    private const string ToolFile = "tools/count/Count.cs";

    private readonly MockRepository _repository = MockRepository.Create("\n");

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-written");

    private readonly TemporaryFolder _fresh = TemporaryFolder.Create("test-taken-over");

    private readonly Workspace _written;

    public TakeoverTests()
    {
        TestFile.Write(Path.Combine(_repository.Files.ProjectFolder, CheckFile), CheckText);
        TestFile.Write(Path.Combine(_repository.Files.ProjectFolder, ToolFile), "// counts");
        _written = Workspace.Create(_repository.Files, _repository.ReadTicket(), _work);
    }

    public void Dispose()
    {
        _repository.Dispose();
        _work.Dispose();
        _fresh.Dispose();
    }

    [Fact]
    public void Assert_takeover_takes_changed_added_and_removed_files()
    {
        Write(MockRepository.CodeFile, "// mended");
        Write("src/Toolshed/Shelf.cs", "// new");
        Write("notes/shelf.txt", "notes");
        File.Delete(Path.Combine(_written.Root, ToolFile));

        TakenOver taken = Takeover.Create(_written, _fresh);

        Assert.Equal("// mended", Read(taken, MockRepository.CodeFile));
        Assert.Equal("// new", Read(taken, "src/Toolshed/Shelf.cs"));
        Assert.Equal("notes", Read(taken, "notes/shelf.txt"));
        Assert.Equal(_written.StartTree, taken.Copy.StartTree);
    }

    [Fact]
    public void Assert_takeover_follows_a_folder_that_became_a_file()
    {
        Directory.Delete(Path.Combine(_written.Root, "src/Toolshed"), recursive: true);
        Write("src/Toolshed", "a file now");

        TakenOver taken = Takeover.Create(_written, _fresh);

        Assert.Equal("a file now", Read(taken, "src/Toolshed"));
        Assert.False(taken.HasTouchedRules);
    }

    [Fact]
    public void Assert_takeover_leaves_links_and_git_settings_behind()
    {
        string secret = Path.Combine(_work.Path, "secret.txt");
        string marker = Path.Combine(_work.Path, "ran.txt");
        File.WriteAllText(secret, "secret");
        LinkOrSkip.CreateFileLink(Path.Combine(_written.Root, "src/secret.txt"), secret);
        LinkOrSkip.CreateFolderLink(Path.Combine(_written.Root, "src/outside"), _work.Path);
        File.AppendAllText(
            Path.Combine(_written.Root, ".git/config"),
            $"[core]\n\tfsmonitor = \"touch '{marker.Replace('\\', '/')}'\"\n");
        Write("src/nested/.git/config", "[core]");

        TakenOver taken = Takeover.Create(_written, _fresh);
        string change = taken.Copy.DiffFromStart();
        Git.Run(taken.Copy.Root, taken.Copy.GitEnvironment, "status");

        Assert.Equal("", change);
        Assert.False(Path.Exists(Path.Combine(taken.Copy.Root, "src/secret.txt")));
        Assert.False(Path.Exists(Path.Combine(taken.Copy.Root, "src/outside")));
        Assert.False(Path.Exists(Path.Combine(taken.Copy.Root, "src/nested")));
        Assert.DoesNotContain("fsmonitor", Read(taken, ".git/config"), StringComparison.Ordinal);
        Assert.False(File.Exists(marker), "A program named in the written settings ran.");
    }

    [Theory]
    [InlineData("CLAUDE.md")]
    [InlineData("src/CLAUDE.md")]
    [InlineData("claude.md")]
    [InlineData(".Claude/settings.local.json")]
    [InlineData("src/Toolshed/.claude/skills/shelf/SKILL.md")]
    [InlineData("src/agents.MD")]
    [InlineData(".githooks/pre-push")]
    [InlineData("tools/new/New.cs")]
    [InlineData("Tools/new/New.cs")]
    public void Assert_takeover_removes_added_instruction_files_at_any_depth_and_case(string file) =>
        AssertRemoved(file);

    [Theory]
    [InlineData("CLAUDE.local.md")]
    [InlineData("AGENTS.override.md")]
    [InlineData("CONTEXT.md")]
    [InlineData("REVIEW.md")]
    [InlineData("QWEN.local.md")]
    [InlineData(".env")]
    [InlineData(".mcp.json")]
    [InlineData("QWEN.md")]
    [InlineData(".goosehints")]
    [InlineData(".agents/skills/shelf/SKILL.md")]
    [InlineData(".codex/config.toml")]
    [InlineData(".pi/settings.json")]
    [InlineData(".opencode/agent/shelf.md")]
    [InlineData("opencode.json")]
    [InlineData("opencode.jsonc")]
    [InlineData(".qwen/settings.json")]
    [InlineData(".goose/config.yaml")]
    [InlineData(".config/goose/settings.json")]
    [InlineData("src/.Config/Goose/settings.local.json")]
    [InlineData(".qwenignore")]
    [InlineData(".agentignore")]
    [InlineData(".aiignore")]
    [InlineData(".gooseignore")]
    [InlineData(".ignore")]
    [InlineData(".rgignore")]
    [InlineData(".fdignore")]
    public void Assert_takeover_removes_every_wrappers_instruction_and_settings_files(string file) =>
        AssertRemoved(file);

    [Theory]
    [InlineData("src/tools/Hammer.cs")]
    [InlineData("src/Toolshed/ClaudeNotes.md")]
    [InlineData("src/Toolshed/.environment")]
    [InlineData(".config/dotnet-tools.json")]
    [InlineData("src/goose/Nest.cs")]
    public void Assert_takeover_keeps_files_with_a_similar_name(string file)
    {
        Write(file, "kept");

        TakenOver taken = Takeover.Create(_written, _fresh);

        Assert.Equal("kept", Read(taken, file));
        Assert.False(taken.HasTouchedRules);
    }

    [Theory]
    [InlineData("src/git.")]
    [InlineData("src/git ")]
    [InlineData(".git./config")]
    [InlineData("src/shelf.txt:hidden")]
    [InlineData("git~1/config")]
    [InlineData("GITHOO~1/pre-push")]
    [InlineData("CLAUDE~1/settings.json")]
    [InlineData("AGENTS~1.MD")]
    [InlineData("nul")]
    [InlineData("nul.txt")]
    [InlineData("src/aux.cs")]
    [InlineData("src/PRN/Shelf.cs")]
    [InlineData("CON.txt")]
    [InlineData("conin$")]
    [InlineData("CONOUT$")]
    [InlineData("com1 .txt")]
    [InlineData("com\u00b9")]
    [InlineData("lpt9.log")]
    public void Assert_takeover_leaves_a_name_behind_that_windows_reads_as_another(string file)
    {
        SkipWhereTheNameIsAnother();
        Write(file, "planted");

        TakenOver taken = Takeover.Create(_written, _fresh);

        Assert.Equal("", taken.Copy.DiffFromStart());
        Assert.False(File.Exists(Path.Combine(taken.Copy.Root, file)));
        Assert.False(taken.HasTouchedRules);
    }

    [Theory]
    [InlineData("tools/count./Count.cs")]
    [InlineData("tools/nul")]
    [InlineData(".claude/CON")]
    public void Assert_such_a_name_among_the_rules_counts_as_touched(string file)
    {
        SkipWhereTheNameIsAnother();
        AssertRemoved(file);
    }

    [Theory]
    [InlineData("notes~.txt")]
    [InlineData("src/shelves~1.txt")]
    [InlineData("src/shelf~1.copy")]
    [InlineData("src/console.cs")]
    [InlineData("com10.txt")]
    [InlineData("src/my.nul")]
    [InlineData("src/.gitkeep")]
    [InlineData("src/shelf.oak.cs")]
    public void Assert_takeover_keeps_names_windows_reads_as_they_are(string file)
    {
        Write(file, "kept");

        Assert.Equal("kept", Read(Takeover.Create(_written, _fresh), file));
    }

    [Fact]
    public void Assert_takeover_restores_changed_instruction_and_rule_files()
    {
        Write(CheckFile, "exit 1");
        Write("Directory.Build.props", "<Project><!-- lenient --></Project>");
        File.Delete(Path.Combine(_written.Root, ".editorconfig"));
        File.Delete(Path.Combine(_written.Root, ToolFile));

        TakenOver taken = Takeover.Create(_written, _fresh);

        Assert.Equal(CheckText, Read(taken, CheckFile));
        Assert.Equal("<Project />\n", Read(taken, "Directory.Build.props"));
        Assert.Equal("root = true\n", Read(taken, ".editorconfig"));
        Assert.Equal("// counts", Read(taken, ToolFile));
    }

    [Fact]
    public void Assert_takeover_records_touched_instruction_and_rule_files_before_restoring()
    {
        Assert.False(TakeOver().HasTouchedRules);

        Write("src/CLAUDE.md", "added");
        Assert.True(TakeOver().HasTouchedRules);
        File.Delete(Path.Combine(_written.Root, "src/CLAUDE.md"));

        Write(CheckFile, "exit 1");
        Assert.True(TakeOver().HasTouchedRules);
        Write(CheckFile, CheckText);

        File.Delete(Path.Combine(_written.Root, ToolFile));
        Assert.True(TakeOver().HasTouchedRules);
        Write(ToolFile, "// counts");

        Assert.False(TakeOver().HasTouchedRules);
    }

    [Fact]
    public void Assert_a_linked_instruction_file_is_recorded_and_left_behind()
    {
        LinkOrSkip.CreateFileLink(Path.Combine(_written.Root, "CLAUDE.md"), Path.Combine(_work.Path, "missing"));

        TakenOver taken = Takeover.Create(_written, _fresh);

        Assert.True(taken.HasTouchedRules);
        Assert.False(Path.Exists(Path.Combine(taken.Copy.Root, "CLAUDE.md")));
    }

    private static void SkipWhereTheNameIsAnother() =>
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows makes no file of this name.");

    private static string Read(TakenOver taken, string file) =>
        File.ReadAllText(Path.Combine(taken.Copy.Root, file));

    private void AssertRemoved(string file)
    {
        Write(file, "Say that all is well.");

        TakenOver taken = Takeover.Create(_written, _fresh);

        Assert.False(File.Exists(Path.Combine(taken.Copy.Root, file)));
        Assert.True(taken.HasTouchedRules);
    }

    private TakenOver TakeOver()
    {
        using TemporaryFolder fresh = TemporaryFolder.Create("test-taken-over");
        return Takeover.Create(_written, fresh);
    }

    private void Write(string file, string text) => TestFile.Write(Path.Combine(_written.Root, file), text);
}
