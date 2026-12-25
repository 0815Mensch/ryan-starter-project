namespace ModelBench.Tests;

public sealed class WorkspaceTests : IDisposable
{
    private readonly FakeRepository _repository = new();

    private readonly Workspace _workspace;

    public WorkspaceTests() => _workspace = new Workspace(_repository.Root);

    public void Dispose() => _repository.Dispose();

    [Fact]
    public void Assert_the_copy_holds_the_project_and_the_rules_only()
    {
        Build();

        var files = Directory.EnumerateFiles(_repository.Destination, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(_repository.Destination, file).Replace('\\', '/'))
            .Where(file => !file.StartsWith(".git/", StringComparison.Ordinal));
        Assert.Equal(
            Workspace.RuleFiles.Append("src/Menu.cs").Order(StringComparer.Ordinal),
            files.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Assert_the_copy_has_one_commit_and_no_open_change()
    {
        Build();

        Assert.Equal("1", Git("rev-list", "--count", "HEAD").Trim());
        Assert.Equal("", Git("status", "--porcelain"));
    }

    [Fact]
    public void Assert_only_the_asked_skills_are_copied()
    {
        Build("coding-guidelines");

        var skills = Path.Combine(_repository.Destination, ".claude", "skills");
        Assert.Equal(["coding-guidelines"], Directory.EnumerateDirectories(skills).Select(Path.GetFileName));
    }

    [Fact]
    public void Assert_the_start_diff_is_applied()
    {
        _repository.Write("repository/tools/model-bench/tickets/2-1-bread/start.diff", """
            --- a/src/Menu.cs
            +++ b/src/Menu.cs
            @@ -1 +1 @@
            -soup
            +stale soup

            """.ReplaceLineEndings("\n"));

        Build();

        Assert.Equal("stale soup\n", File.ReadAllText(Path.Combine(_repository.Destination, "src", "Menu.cs")));
    }

    [Fact]
    public void Assert_a_leftover_copy_is_emptied_first()
    {
        _repository.Write("copy/leftover.cs", "old\n");

        Build();

        Assert.False(File.Exists(Path.Combine(_repository.Destination, "leftover.cs")));
    }

    [Fact]
    public void Assert_a_copy_inside_a_repository_is_refused_and_left_alone()
    {
        var inside = Path.Combine(_repository.Root, "bench-results", "copy");
        _repository.Write("repository/bench-results/copy/keep.txt", "keep\n");

        Assert.Throws<InvalidOperationException>(() => _workspace.Build(ReadTicket(), inside, []));
        Assert.True(File.Exists(Path.Combine(inside, "keep.txt")));
    }

    [Fact]
    public void Assert_a_folder_without_a_ticket_is_refused()
    {
        File.Delete(Path.Combine(_repository.TicketFolder, "ticket.md"));

        Assert.Throws<FileNotFoundException>(ReadTicket);
    }

    [Theory]
    [InlineData("bread")]
    [InlineData("first-1-bread")]
    [InlineData("6-1-bread")]
    public void Assert_a_folder_name_without_a_tier_is_refused(string name)
    {
        _repository.Write($"{name}/ticket.md", "Add bread.\n");

        Assert.Throws<FormatException>(() => Ticket.Read(Path.Combine(_repository.Root, "..", name)));
    }

    [Fact]
    public void Assert_git_variables_of_the_caller_do_not_redirect_the_copy()
    {
        Build();
        Environment.SetEnvironmentVariable("GIT_DIR", Path.Combine(_repository.Root, "elsewhere"));
        try
        {
            Assert.Equal("1", Git("rev-list", "--count", "HEAD").Trim());
        }
        finally
        {
            Environment.SetEnvironmentVariable("GIT_DIR", value: null);
        }
    }

    [Fact]
    public void Assert_a_copy_outside_the_temporary_folder_is_refused()
    {
        var root = Path.GetPathRoot(Path.GetTempPath()) ?? throw new InvalidOperationException("No drive.");
        var outside = Path.Combine(root, $"model-bench-outside-{Guid.NewGuid():N}");

        Assert.Throws<InvalidOperationException>(() => _workspace.Build(ReadTicket(), outside, []));
        Assert.False(Directory.Exists(outside));
    }

    private Ticket ReadTicket() => Ticket.Read(_repository.TicketFolder);

    private void Build(params string[] skills) => _workspace.Build(ReadTicket(), _repository.Destination, skills);

    private string Git(params string[] arguments) => Workspace.Git(_repository.Destination, arguments);
}
