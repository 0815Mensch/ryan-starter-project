using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[Collection(ProcessEnvironment.Name)]
public sealed class WorkspaceTests : IDisposable
{
    private const string Lf = "\n";

    private const string Crlf = "\r\n";

    private static readonly string[] CopiedFiles =
    [
        ".editorconfig",
        ".gitattributes",
        ".gitignore",
        "CodeMetricsConfig.txt",
        "Directory.Build.props",
        "SonarLint.xml",
        "global.json",
        MockRepository.CodeFile,
    ];

    private readonly MockRepository _repository = MockRepository.Create(Lf);

    private readonly TemporaryFolder _work = TemporaryFolder.Create("test-work");

    private readonly TemporaryFolder _other = TemporaryFolder.Create("test-other");

    public void Dispose()
    {
        _repository.Dispose();
        _work.Dispose();
        _other.Dispose();
    }

    [Fact]
    public void Assert_the_copy_holds_one_commit_with_start_and_build_rules()
    {
        Workspace workspace = CreateWorkspace();

        Assert.Equal("1", RunGit(workspace.Root, "rev-list", "--count", "HEAD"));
        string[] tracked = RunGit(workspace.Root, "ls-files").Split('\n');
        Assert.Equal(CopiedFiles, tracked);
    }

    [Fact]
    public void Assert_the_copy_has_no_ticket_hidden_tests_or_reference()
    {
        Workspace workspace = CreateWorkspace();

        IEnumerable<string?> names = Directory
            .EnumerateFiles(workspace.Root, "*", SearchOption.AllDirectories)
            .Select(Path.GetFileName);
        Assert.Empty(names.Intersect(["ticket.md", "start.diff", "reference.diff", MockRepository.HiddenFile]));
    }

    [Fact]
    public void Assert_a_bare_copy_has_no_claude_md_agents_md_claude_folder_or_origin()
    {
        Workspace workspace = CreateWorkspace();

        Assert.False(Path.Exists(Path.Combine(workspace.Root, "CLAUDE.md")));
        Assert.False(Path.Exists(Path.Combine(workspace.Root, "AGENTS.md")));
        Assert.False(Path.Exists(Path.Combine(workspace.Root, ".claude")));
        Assert.Equal("", RunGit(workspace.Root, "remote"));
    }

    [Fact]
    public void Assert_the_work_folder_has_a_temporary_folder_beside_the_copy()
    {
        Workspace workspace = CreateWorkspace();

        Assert.Equal(_work.Path, workspace.WorkFolder);
        Assert.Equal(Path.Combine(_work.Path, "copy"), workspace.Root);
        Assert.Equal(Path.Combine(_work.Path, "tmp"), workspace.TempFolder);
        Assert.True(Directory.Exists(workspace.TempFolder));
    }

    [Fact]
    public void Assert_the_start_diff_is_applied()
    {
        Workspace workspace = CreateWorkspace();

        Assert.Contains(MockRepository.StartLine, ReadCode(workspace), StringComparison.Ordinal);
        string committed = RunGit(workspace.Root, "show", $"HEAD:{MockRepository.CodeFile}");
        Assert.Contains(MockRepository.StartLine, committed, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_crlf_sources_give_the_same_tree_as_lf_sources()
    {
        using MockRepository windows = MockRepository.Create(Crlf);
        using TemporaryFolder windowsWork = TemporaryFolder.Create("test-crlf");

        Workspace lf = CreateWorkspace();
        Workspace crlf = Workspace.Create(windows.Files, windows.ReadTicket(), windowsWork);

        Assert.Equal(lf.StartTree, crlf.StartTree);
        Assert.DoesNotContain('\r', ReadCode(crlf));
    }

    [Fact]
    public void Assert_build_output_and_git_folders_are_neither_copied_nor_model_files()
    {
        Workspace workspace = CreateWorkspace();
        Assert.False(Path.Exists(Path.Combine(workspace.Root, "src", "Toolshed", "bin")));
        Assert.False(Path.Exists(Path.Combine(workspace.Root, "src", "Toolshed", "obj")));
        Assert.False(Path.Exists(Path.Combine(workspace.Root, "src", ".git")));

        Write(workspace, "src/bin/built.txt", "output");
        Write(workspace, "src/obj/built.txt", "output");
        Write(workspace, "src/.git/config", "[core]");

        Assert.Equal(CopiedFiles, workspace.ModelFiles());
    }

    [Fact]
    public void Assert_a_ticket_is_read_from_its_folder()
    {
        Ticket ticket = _repository.ReadTicket();

        Assert.Equal(MockRepository.TicketName, ticket.Name);
        Assert.Equal(2, ticket.Tier);
        Assert.StartsWith(MockRepository.TicketTitle, ticket.Text, StringComparison.Ordinal);
        Assert.True(File.Exists(ticket.StartDiff));
        Assert.True(File.Exists(ticket.ReferenceDiff));
        Assert.True(File.Exists(Path.Combine(ticket.HiddenFolder, MockRepository.HiddenFile)));
    }

    [Fact]
    public void Assert_git_variables_of_the_caller_are_ignored()
    {
        RunGit(_other.Path, "init", "--quiet");

        ProcessEnvironment.With("GIT_DIR", Path.Combine(_other.Path, ".git"), () => CreateWorkspace());

        Assert.Equal("0", RunGit(_other.Path, "rev-list", "--all", "--count"));
    }

    [Fact]
    public void Assert_a_user_git_config_cannot_sign_or_convert()
    {
        string config = Path.Combine(_other.Path, ".gitconfig");
        File.WriteAllText(config, "[commit]\n\tgpgSign = true\n[core]\n\tautocrlf = true\n");
        Workspace? workspace = null;

        ProcessEnvironment.With("HOME", _other.Path, () =>
            ProcessEnvironment.With("GIT_CONFIG_GLOBAL", config, () => workspace = CreateWorkspace()));

        Assert.NotNull(workspace);
        Assert.DoesNotContain('\r', ReadCode(workspace));
    }

    [Fact]
    public void Assert_the_branch_is_main()
    {
        Workspace workspace = CreateWorkspace();

        Assert.Equal("main", RunGit(workspace.Root, "branch", "--show-current"));
    }

    [Fact]
    public void Assert_an_untouched_copy_has_an_empty_diff()
    {
        Workspace workspace = CreateWorkspace();

        Assert.Equal("", workspace.DiffFromStart());
    }

    [Fact]
    public void Assert_the_diff_shows_files_the_model_ignores_or_marks_binary()
    {
        Workspace workspace = CreateWorkspace();
        Write(workspace, "src/.gitignore", "Hidden.cs\n");
        Write(workspace, "src/Hidden.cs", "// hidden text\n");
        Write(workspace, ".gitattributes", "*.cs -diff\n");
        Write(workspace, MockRepository.CodeFile, "// marked binary\n");
        Write(workspace, "src/Zero.cs", "// a \0 byte\n// text after it\n");

        string diff = workspace.DiffFromStart();

        Assert.Contains("+// hidden text", diff, StringComparison.Ordinal);
        Assert.Contains("+// marked binary", diff, StringComparison.Ordinal);
        Assert.Contains("+// text after it", diff, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_diff_shows_a_deleted_file()
    {
        Workspace workspace = CreateWorkspace();
        File.Delete(Path.Combine(workspace.Root, MockRepository.CodeFile));

        string diff = workspace.DiffFromStart();

        Assert.Contains("-" + MockRepository.StartLine, diff, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_file_git_would_leave_out_stops_the_diff()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "On Windows this name is the .git folder itself.");
        Workspace workspace = CreateWorkspace();
        Write(workspace, "src/git~1/Hidden.cs", "// hidden text\n");

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => workspace.DiffFromStart());

        Assert.Contains("src/git~1/Hidden.cs", refusal.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_git_settings_of_the_model_do_not_change_the_diff()
    {
        Workspace workspace = CreateWorkspace();
        Write(workspace, ".gitattributes", "* ident\n");
        Write(workspace, ".git/info/attributes", "*.cs filter=planted\n");
        File.AppendAllText(
            Path.Combine(workspace.Root, ".git", "config"),
            "[filter \"planted\"]\n\tclean = echo replaced\n");
        Write(workspace, MockRepository.CodeFile, "// $Id: kept text $\n");

        string diff = workspace.DiffFromStart();

        Assert.Contains("+// $Id: kept text $", diff, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(".git")]
    [InlineData("Directory.Build.props")]
    [InlineData("Directory.Build.targets")]
    [InlineData("Directory.Packages.props")]
    [InlineData(".editorconfig")]
    [InlineData("global.json")]
    [InlineData("NuGet.config")]
    public void Assert_a_copy_inside_a_repository_or_under_rule_files_is_refused(string name)
    {
        string marker = Path.Combine(_other.Path, name);
        File.WriteAllText(marker, "");
        using TemporaryFolder below = CreateBelow(_other.Path);

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(
            () => Workspace.Create(_repository.Files, _repository.ReadTicket(), below));

        Assert.Contains(marker, refusal.Message, StringComparison.Ordinal);
    }

    private static TemporaryFolder CreateBelow(string temp)
    {
        TemporaryFolder? folder = null;
        ProcessEnvironment.With(
            ProcessEnvironment.TempVariable,
            temp,
            () => folder = TemporaryFolder.Create("test-below"));
        Assert.NotNull(folder);
        return folder;
    }

    private static string ReadCode(Workspace workspace) =>
        File.ReadAllText(Path.Combine(workspace.Root, MockRepository.CodeFile));

    private static void Write(Workspace workspace, string file, string text)
    {
        string path = Path.Combine(workspace.Root, file);
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, text);
    }

    private string RunGit(string folder, params string[] arguments) =>
        Git.Run(folder, Git.BenchEnvironment(_work), arguments).Trim();

    private Workspace CreateWorkspace() => Workspace.Create(_repository.Files, _repository.ReadTicket(), _work);
}
