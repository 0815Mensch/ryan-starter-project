using System.Diagnostics;

namespace Starter.Tests;

public sealed class CheckSuperpowersTests : IDisposable
{
    private const string Debugging = "skills/systematic-debugging/SKILL.md";

    private const string Brainstorming = "skills/brainstorming/SKILL.md";

    private const string Planning = "skills/writing-plans/SKILL.md";

    private const string Reviewing = "skills/requesting-code-review/code-reviewer.md";

    private const string UpToDate = "up to date";

    private readonly string _upstream = Directory.CreateTempSubdirectory().FullName;

    private readonly string _reviewed;

    public CheckSuperpowersTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "The check is a shell script.");
        RunGit("init", "-q", "-b", "main");
        foreach (string file in new[] { Brainstorming, Debugging, Planning, Reviewing })
        {
            WriteUpstreamFile(file, $"{file}\n");
        }

        _reviewed = CommitAll();
    }

    public void Dispose()
    {
        foreach (string file in Directory.EnumerateFiles(_upstream, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(_upstream, recursive: true);
    }

    [Fact]
    public void Assert_the_copies_are_up_to_date_when_only_other_files_changed()
    {
        WriteUpstreamFile("README.md", "new\n");
        CommitAll();

        ProgramRun run = RunScript(_upstream, _reviewed);

        Assert.Equal(0, run.ExitCode);
        Assert.Contains(UpToDate, run.Output);
    }

    [Theory]
    [InlineData(Brainstorming)]
    [InlineData(Debugging)]
    [InlineData(Planning)]
    [InlineData(Reviewing)]
    public void Assert_a_changed_watched_file_is_listed(string file)
    {
        WriteUpstreamFile(file, "changed\n");
        string latest = CommitAll();

        ProgramRun run = RunScript(_upstream, _reviewed);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains(file, run.Output);
        Assert.Contains($"/compare/{_reviewed}...{latest}", run.Output);
        Assert.Contains("Review these changes", run.Output);
        Assert.Contains("set reviewed", run.Output);
    }

    [Fact]
    public void Assert_an_added_file_is_listed()
    {
        WriteUpstreamFile("skills/writing-plans/new.md", "new\n");
        CommitAll();

        ProgramRun run = RunScript(_upstream, _reviewed);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains("skills/writing-plans/new.md", run.Output);
    }

    [Fact]
    public void Assert_a_removed_file_is_listed()
    {
        RunGit("rm", "-q", Debugging);
        CommitAll();

        ProgramRun run = RunScript(_upstream, _reviewed);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains(Debugging, run.Output);
    }

    [Fact]
    public void Assert_both_names_of_a_renamed_file_are_listed()
    {
        RunGit("mv", Planning, "skills/writing-plans/PLAN.md");
        CommitAll();

        ProgramRun run = RunScript(_upstream, _reviewed);

        Assert.Equal(1, run.ExitCode);
        Assert.Contains(Planning, run.Output);
        Assert.Contains("skills/writing-plans/PLAN.md", run.Output);
    }

    [Fact]
    public void Assert_an_unreadable_upstream_is_not_up_to_date()
    {
        ProgramRun run = RunScript(Path.Combine(_upstream, "missing"), _reviewed);

        Assert.NotEqual(0, run.ExitCode);
        Assert.DoesNotContain(UpToDate, run.Output);
        Assert.Contains("does not exist", run.Errors);
    }

    [Fact]
    public void Assert_a_missing_reviewed_commit_is_not_up_to_date()
    {
        ProgramRun run = RunScript(_upstream, new string('1', 40));

        Assert.NotEqual(0, run.ExitCode);
        Assert.DoesNotContain(UpToDate, run.Output);
        Assert.Contains("bad object", run.Errors);
    }

    private static ProgramRun RunScript(string upstream, string reviewed)
    {
        string script = Path.Combine(Repository.FindRoot(), ".github", "check-superpowers.sh");
        return ProgramRun.Start(new ProcessStartInfo("sh", [script, upstream, reviewed]));
    }

    private void WriteUpstreamFile(string file, string content)
    {
        string path = Path.Combine(_upstream, file);
        Directory.CreateDirectory(Path.Combine(path, ".."));
        File.WriteAllText(path, content);
    }

    private string CommitAll()
    {
        RunGit("add", "-A");
        RunGit(
            "-c",
            "user.name=test",
            "-c",
            "user.email=test@example.com",
            "-c",
            "commit.gpgsign=false",
            "commit",
            "-q",
            "--no-verify",
            "-m",
            "change");
        return RunGit("rev-parse", "HEAD");
    }

    private string RunGit(params string[] arguments)
    {
        ProgramRun run = ProgramRun.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = _upstream });
        Assert.True(run.ExitCode == 0, run.Errors);
        return run.Output.Trim();
    }
}
