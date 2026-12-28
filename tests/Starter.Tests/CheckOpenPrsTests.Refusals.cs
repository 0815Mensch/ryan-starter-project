using static Starter.Tests.GitCommand;

namespace Starter.Tests;

public sealed partial class CheckOpenPrsTests
{
    public enum HookDefect
    {
        Missing,
        Changed,
        NotExecutable,
        ReadFromAnotherFolder,
    }

    [Theory]
    [InlineData(HookDefect.Missing)]
    [InlineData(HookDefect.Changed)]
    [InlineData(HookDefect.NotExecutable)]
    [InlineData(HookDefect.ReadFromAnotherFolder)]
    public void Assert_nothing_is_updated_without_the_hook_of_main(HookDefect defect)
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        InstallHook();
        Dictionary<HookDefect, Action> breakHook = new Dictionary<HookDefect, Action>
        {
            [HookDefect.Missing] = () => File.Delete(InstalledHook),
            [HookDefect.Changed] = () => File.AppendAllText(InstalledHook, "true\n"),
            [HookDefect.NotExecutable] = () => SetExecutable(InstalledHook, isExecutable: false),
            [HookDefect.ReadFromAnotherFolder] = () => RunGit(_clone, "config", "core.hooksPath", "elsewhere"),
        };
        breakHook[defect]();
        string before = ReadOriginRefs();

        ProgramRun run = RunUpdateFromASubfolder("4");

        Assert.StartsWith("Nothing updated: ", run.Output);
        Assert.EndsWith("sh .githooks/install\n", run.Output);
        Assert.Single(run.Output.TrimEnd('\n').Split('\n'));
        Assert.Equal(before, ReadOriginRefs());
        Assert.Empty(ReadCheckRuns());
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_the_hook_of_main_is_found_from_a_subfolder()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        InstallHook();

        ProgramRun run = RunUpdateFromASubfolder("4");

        Assert.Contains(" pushed ", run.Output);
        Assert.Single(ReadCheckRuns());
    }

    [Fact]
    public void Assert_a_push_the_server_refuses_is_unknown()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        WriteHook(Path.Combine(Origin, "hooks", "pre-receive"), "exit 1");

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:unknown review:no proof:no not pushed, the push was refused, ",
            run.Output);
        Assert.EndsWith(": 1 failed.\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_branch_without_global_json_is_not_pushed()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        RemoveFromBranch(number: 4, file: SettingsFile);
        ChangeMain(file: "drinks.txt", content: "tea\n");
        string before = ReadOriginRefs();

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.Contains(
            "check:unknown review:no proof:no not pushed, without global.json the pre-push hook would not check it\n",
            run.Output);
        Assert.Equal(before, ReadOriginRefs());
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_failing_branch_that_has_main_is_not_reported_as_passed()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: FileThatFailsTheCheck, content: "");

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:failed review:no proof:no not pushed, fails the check with main, ",
            run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_check_that_fails_in_the_middle_of_a_line_is_read_as_failed()
    {
        PrepareUpdates("printf 'half a line'\nexit 1\n");
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:failed review:no proof:no not pushed, fails the check with main, ",
            run.Output);
    }

    [Fact]
    public void Assert_a_branch_that_moved_during_the_run_is_not_overwritten()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        RunGit(_clone, "checkout", "-q", "-b", "later", "pull-4");
        Commit(file: Menu, content: "salad\n");
        RunGit(_clone, "push", "-q", "origin", "later");
        RunGit(_clone, "checkout", "-q", "main");
        WriteHook(
            Path.Combine(_clone, ".git", "hooks", "post-merge"),
            $"git --git-dir='{Origin}' update-ref refs/heads/pull-4 refs/heads/later");

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:unknown review:no proof:no not pushed, the push was refused, ",
            run.Output);
        Assert.Equal(RunGit(_clone, "rev-parse", "later"), RunGit(Origin, "rev-parse", "pull-4"));
    }

    [Fact]
    public void Assert_main_moving_during_the_run_is_reported_as_a_conflict()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Menu, content: "stew\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        RunGit(_clone, "checkout", "-q", "-b", "later", "main");
        Commit(file: Menu, content: "salad\n");
        RunGit(_clone, "push", "-q", "origin", "later");
        RunGit(_clone, "checkout", "-q", "main");
        WriteHook(
            Path.Combine(_clone, ".git", "hooks", "post-merge"),
            $"git --git-dir='{Origin}' update-ref refs/heads/main refs/heads/later");

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:failed review:no proof:no not pushed, conflicts with main, ",
            run.Output);
        Assert.Equal(RunGit(_clone, "rev-parse", "pull-4"), RunGit(Origin, "rev-parse", "pull-4"));
        Assert.Empty(ReadCheckRuns());
    }

    [Fact]
    public void Assert_a_merge_git_stops_is_unknown()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        WriteHook(Path.Combine(_clone, ".git", "hooks", "pre-merge-commit"), "exit 1");
        string before = ReadOriginRefs();

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:unknown review:no proof:no not pushed, cannot take main: ",
            run.Output);
        Assert.Equal(before, ReadOriginRefs());
    }

    [Fact]
    public void Assert_a_deleted_branch_is_not_created_again()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        RunGit(Origin, "update-ref", "-d", "refs/heads/pull-4");
        string before = ReadOriginRefs();

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.Contains("check:failed review:no proof:no could not be fetched: ", run.Output);
        Assert.Equal(before, ReadOriginRefs());
    }
}
