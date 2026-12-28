using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

[Collection(ProcessEnvironment.Name)]
public sealed partial class WorkspaceTests : IDisposable
{
    private const string Lf = "\n";

    private const string Crlf = "\r\n";

    private static readonly string[] CopiedFiles =
    [
        ".editorconfig",
        ".gitattributes",
        ".gitignore",
        "Analyzers.globalconfig",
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
            .EnumerateFiles(workspace.WorkFolder, "*", SearchOption.AllDirectories)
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
    public void Assert_a_ticket_without_a_start_diff_starts_from_the_project()
    {
        Ticket ticket = _repository.ReadTicket();
        File.Delete(ticket.StartDiff);

        Workspace workspace = Workspace.Create(_repository.Files, ticket, _work);

        Assert.Contains(MockRepository.ProjectLine, ReadCode(workspace), StringComparison.Ordinal);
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
    public void Assert_the_copy_changes_no_byte_but_the_carriage_return_of_a_line_end()
    {
        byte[] source = [0xFF, (byte)'\r', (byte)'\r', (byte)'\n', 0x00, (byte)'\n', (byte)'\r'];
        byte[] expected = [0xFF, (byte)'\r', (byte)'\n', 0x00, (byte)'\n', (byte)'\r'];
        File.WriteAllBytes(Path.Combine(_repository.Files.ProjectFolder, "bytes.bin"), source);

        Workspace workspace = CreateWorkspace();

        Assert.Equal(expected, File.ReadAllBytes(Path.Combine(workspace.Root, "bytes.bin")));
    }

    [Fact]
    public void Assert_build_output_and_git_folders_are_neither_copied_nor_model_files()
    {
        Workspace workspace = CreateWorkspace();
        Assert.False(Path.Exists(Path.Combine(workspace.Root, "src", "Toolshed", "bin")));
        Assert.False(Path.Exists(Path.Combine(workspace.Root, "src", "Toolshed", "obj")));
        Assert.False(Path.Exists(Path.Combine(workspace.Root, "src", ".git")));

        WriteInCopy(workspace, file: "src/bin/built.txt", text: "output");
        WriteInCopy(workspace, file: "src/obj/built.txt", text: "output");
        WriteInCopy(workspace, file: "src/.git/config", text: "[core]");

        Assert.Equal(CopiedFiles, workspace.ListModelFiles());
    }

    [Fact]
    public void Assert_a_file_named_like_a_build_folder_is_a_model_file()
    {
        Workspace workspace = CreateWorkspace();

        WriteInCopy(workspace, file: "src/bin", text: "kept");
        WriteInCopy(workspace, file: "src/obj", text: "kept");
        WriteInCopy(workspace, file: "src/.git", text: "left out");

        IReadOnlyList<string> files = workspace.ListModelFiles();
        Assert.Contains("src/bin", files);
        Assert.Contains("src/obj", files);
        Assert.DoesNotContain("src/.git", files);
    }

    [Fact]
    public void Assert_a_link_in_the_copy_is_listed_and_not_entered()
    {
        Workspace workspace = CreateWorkspace();
        File.WriteAllText(Path.Combine(_other.Path, "outside.txt"), "outside");
        LinkOrSkip.CreateFolderLink(link: Path.Combine(workspace.Root, "src", "link"), target: _other.Path);

        Assert.Contains("src/link", workspace.ListModelFiles());
        Assert.DoesNotContain("src/link/outside.txt", workspace.ListModelFiles());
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

        ProcessEnvironment.RunWith(
            variable: "GIT_DIR",
            value: Path.Combine(_other.Path, ".git"),
            action: () => CreateWorkspace());

        Assert.Equal("0", RunGit(_other.Path, "rev-list", "--all", "--count"));
    }

    [Fact]
    public void Assert_a_user_git_config_cannot_sign_or_convert()
    {
        string config = Path.Combine(_other.Path, ".gitconfig");
        File.WriteAllText(config, "[commit]\n\tgpgSign = true\n[core]\n\tautocrlf = true\n");
        Workspace? workspace = null;

        ProcessEnvironment.RunWith(variable: "HOME", value: _other.Path, action: () =>
            ProcessEnvironment.RunWith(
                variable: "GIT_CONFIG_GLOBAL",
                value: config,
                action: () => workspace = CreateWorkspace()));

        Assert.NotNull(workspace);
        Assert.DoesNotContain('\r', ReadCode(workspace));
    }

    [Fact]
    public void Assert_ignore_and_attribute_files_of_the_user_have_no_say()
    {
        TestFile.Write(path: Path.Combine(_other.Path, "git", "ignore"), text: "*.cs\n");
        TestFile.Write(path: Path.Combine(_other.Path, "git", "attributes"), text: "* ident\n");
        string tracked = "";
        string diff = "";

        ProcessEnvironment.RunWith(variable: "XDG_CONFIG_HOME", value: _other.Path, action: () =>
        {
            Workspace workspace = CreateWorkspace();
            tracked = RunGit(workspace.Root, "ls-files");
            WriteInCopy(workspace, file: "src/Added.cs", text: "// $Id: kept text $\n");
            diff = workspace.DiffFromStart();
        });

        Assert.Equal(CopiedFiles, tracked.Split('\n'));
        Assert.Contains("+// $Id: kept text $", diff, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("GIT_CONFIG_NOSYSTEM")]
    [InlineData("GIT_ATTR_NOSYSTEM")]
    public void Assert_git_files_of_the_system_are_switched_off(string variable)
    {
        IReadOnlyDictionary<string, string> environment = Git.CreateBenchEnvironment(_work);

        Assert.Equal("1", environment[variable]);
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
        WriteInCopy(workspace, file: "src/.gitignore", text: "Hidden.cs\n");
        WriteInCopy(workspace, file: "src/Hidden.cs", text: "// hidden text\n");
        WriteInCopy(workspace, file: ".gitattributes", text: "*.cs -diff\n");
        WriteInCopy(workspace, file: MockRepository.CodeFile, text: "// marked binary\n");
        WriteInCopy(workspace, file: "src/Zero.cs", text: "// a \0 byte\n// text after it\n");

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
    public void Assert_git_settings_of_the_model_do_not_change_the_diff()
    {
        Workspace workspace = CreateWorkspace();
        WriteInCopy(workspace, file: ".gitattributes", text: "* ident\n");
        WriteInCopy(workspace, file: ".git/info/attributes", text: "*.cs filter=planted\n");
        File.AppendAllText(
            Path.Combine(workspace.Root, ".git", "config"),
            "[filter \"planted\"]\n\tclean = echo replaced\n");
        WriteInCopy(workspace, file: MockRepository.CodeFile, text: "// $Id: kept text $\n");

        string diff = workspace.DiffFromStart();

        Assert.Contains("+// $Id: kept text $", diff, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("-text", "// Windows line\r\n", "+// Windows line\n")]
    [InlineData("-crlf", "// Windows line\r\n", "+// Windows line\n")]
    [InlineData("eol=lf", "// a \0 byte\r\n", "+// a \0 byte\r\n")]
    [InlineData("working-tree-encoding=UTF-16LE", "// plain line\n", "+// plain line\n")]
    public void Assert_an_attribute_of_the_model_does_not_change_the_diff(string attribute, string text, string shown)
    {
        Workspace workspace = CreateWorkspace();
        WriteInCopy(workspace, file: "src/.gitattributes", text: $"*.cs {attribute}\n");
        WriteInCopy(workspace, file: MockRepository.CodeFile, text: text);

        string diff = workspace.DiffFromStart();

        Assert.Contains(shown, diff, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_diff_attribute_of_the_model_does_not_change_the_heading_of_a_change()
    {
        const string file = "src/Loan.cs";
        const string start = "class Loan\n{\n    public void Extend()\n    {\n        // one\n\n\n";
        TestFile.Write(path: Path.Combine(_repository.Files.ProjectFolder, file), text: start);
        Workspace workspace = CreateWorkspace();
        WriteInCopy(workspace, file: ".gitattributes", text: "*.cs diff=csharp\n");
        WriteInCopy(workspace, file: file, text: start + "        // added\n");

        string diff = workspace.DiffFromStart();

        Assert.Contains("@@ class Loan\n", diff, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_an_overwritten_start_object_cannot_hide_a_change()
    {
        Workspace workspace = CreateWorkspace();
        string started = RunGit(workspace.Root, "rev-parse", $"HEAD:{MockRepository.CodeFile}");
        WriteInCopy(workspace, file: MockRepository.CodeFile, text: "// planted text\n");
        string changed = RunGit(workspace.Root, "hash-object", "-w", MockRepository.CodeFile);

        CopyOverReadOnly(target: LocateObjectFile(workspace, started), source: LocateObjectFile(workspace, changed));

        Assert.Contains("+// planted text", workspace.DiffFromStart(), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_start_changed_since_the_copy_was_made_stops_the_diff()
    {
        Workspace workspace = CreateWorkspace();
        string source = Path.Combine(_repository.Files.ProjectFolder, "src", "Added.cs");
        File.WriteAllText(source, "// added later\n");

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => workspace.DiffFromStart());

        Assert.Contains("changed", refusal.Message, StringComparison.Ordinal);
    }

    private static string LocateObjectFile(Workspace workspace, string hash) =>
        Path.Combine(workspace.Root, ".git", "objects", hash[..2], hash[2..]);

    private static void CopyOverReadOnly(string target, string source)
    {
        File.SetAttributes(target, FileAttributes.Normal);
        File.Copy(sourceFileName: source, destFileName: target, overwrite: true);
    }

    private static string ReadCode(Workspace workspace) =>
        File.ReadAllText(Path.Combine(workspace.Root, MockRepository.CodeFile));

    private static void WriteInCopy(Workspace workspace, string file, string text) =>
        TestFile.Write(path: Path.Combine(workspace.Root, file), text: text);

    private string RunGit(string folder, params string[] arguments) =>
        Git.Run(folder, Git.CreateBenchEnvironment(_work), arguments).Trim();

    private Workspace CreateWorkspace() => Workspace.Create(_repository.Files, _repository.ReadTicket(), _work);
}
