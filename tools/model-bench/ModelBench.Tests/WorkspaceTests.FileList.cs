using ModelBench.Copies;

namespace ModelBench.Tests;

public sealed partial class WorkspaceTests
{
    private const string GitFolderAlias = "src/git~1";

    private const string AliasIsTheGitFolder = "On Windows this name is the .git folder itself.";

    // Enough that the list, and git's complaints about it, each overflow a pipe.
    private const int ManyFiles = 2000;

    private const int LongNameLength = 80;

    [Fact]
    public void Assert_every_file_of_a_long_list_git_would_leave_out_is_named()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), AliasIsTheGitFolder);
        Workspace workspace = CreateWorkspace();
        string[] files = WriteManyInCopy(workspace, folder: GitFolderAlias);

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(() => workspace.DiffFromStart());

        Assert.All(files, file => Assert.Contains(file, refusal.Message, StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_the_diff_shows_every_file_of_a_long_list()
    {
        Workspace workspace = CreateWorkspace();
        string[] files = WriteManyInCopy(workspace, folder: "src/many");

        string diff = workspace.DiffFromStart();

        Assert.All(files, file => Assert.Contains($"+++ b/{file}", diff, StringComparison.Ordinal));
    }

    [Fact]
    public void Assert_the_diff_shows_a_file_with_a_name_outside_ascii()
    {
        Workspace workspace = CreateWorkspace();
        WriteInCopy(workspace, file: "src/Gr\u00fc\u00dfe \u65e5.cs", text: "// text under that name\n");

        string diff = workspace.DiffFromStart();

        Assert.Contains("+// text under that name", diff, StringComparison.Ordinal);
    }

    private static string[] WriteManyInCopy(Workspace workspace, string folder)
    {
        string[] files =
        [
            .. Enumerable.Range(0, ManyFiles)
                .Select(number => $"{folder}/{new string('a', LongNameLength)}{number}.cs"),
        ];
        foreach (string file in files)
        {
            WriteInCopy(workspace, file: file, text: "// one of many\n");
        }

        return files;
    }
}
