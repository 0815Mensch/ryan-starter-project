using ModelBench.Copies;

namespace ModelBench.Tests;

public sealed partial class WorkspaceTests
{
    private const string GitFolderAlias = "src/git~1";

    private const string AliasIsTheGitFolder = "On Windows this name is the .git folder itself.";

    // Enough that the list, and git's complaints about it, each overflow a pipe.
    private const int ManyFiles = 2000;

    private const int LongNameLength = 80;

    [Theory]
    [InlineData("src/Obj/Toolshed.csproj.old.props", "src/obj/Toolshed.csproj.old.props")]
    [InlineData("src/BIN/Toolshed.dll", "src/bin/Toolshed.dll")]
    public void Assert_a_folder_is_left_out_when_a_left_out_name_opens_it(string written, string opened)
    {
        Workspace workspace = CreateWorkspace();

        WriteInCopy(workspace, file: written, text: "written by the model");

        bool isOpened = File.Exists(Path.Combine(workspace.Root, opened));
        Assert.Equal(!isOpened, workspace.ListModelFiles().Contains(written, StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(".GIT/config")]
    [InlineData("src/.Git/config")]
    public void Assert_a_git_folder_is_left_out_in_any_case(string file)
    {
        Workspace workspace = CreateWorkspace();

        WriteInCopy(workspace, file: file, text: "written by the model");

        Assert.DoesNotContain(file, workspace.ListModelFiles());
        Assert.Empty(workspace.DiffFromStart());
    }

    [Fact]
    public void Assert_a_folder_beside_build_output_is_listed_where_names_keep_both_apart()
    {
        const string source = "src/Bin/Shelf.cs";
        Workspace workspace = CreateWorkspace();

        WriteInCopy(workspace, file: "src/bin/built.txt", text: "output");
        WriteInCopy(workspace, file: source, text: "public static class Shelf;");

        bool isBuildOutput = File.Exists(Path.Combine(workspace.Root, "src/bin/Shelf.cs"));
        Assert.Equal(!isBuildOutput, workspace.ListModelFiles().Contains(source, StringComparer.Ordinal));
    }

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

    [Fact]
    public void Assert_a_copy_that_became_a_link_is_not_listed()
    {
        Workspace workspace = CreateWorkspace();
        Directory.Delete(workspace.Root, recursive: true);
        LinkOrSkip.CreateFolderLink(link: workspace.Root, target: _other.Path);

        InvalidOperationException refusal = Assert.Throws<InvalidOperationException>(workspace.ListModelFiles);

        Assert.Contains(workspace.Root, refusal.Message, StringComparison.Ordinal);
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
