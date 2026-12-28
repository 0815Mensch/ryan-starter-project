using System.Diagnostics;
using System.Text.RegularExpressions;
using static Starter.Tests.GitCommand;

namespace Starter.Tests;

public sealed partial class CheckOpenPrsTests
{
    private const string UpdateOption = "--update";

    private const string HookFile = ".githooks/pre-push";

    private const string SettingsFile = "global.json";

    private const string Bread = "bread.txt";

    private string Origin => Path.Combine(_folder, "acme", "menu.git");

    private string CheckRuns => Path.Combine(_markers, "checks");

    private string CountingCheck => $"""
        echo run >> "{CheckRuns}"
        {Check}
        """;

    private string CheckThatAlsoPrintsARefusal => $"""
        echo "pre-push: refused, x does not merge with origin/main" >&2
        {CountingCheck}
        """;

    private string CheckThatRefusesCompany => $$"""
        mkdir "{{_markers}}/running" || exit 1
        sleep {{SecondsACheckLingers}}
        rmdir "{{_markers}}/running"

        """;

    private string InstalledHook => Path.Combine(_clone, ".git", "hooks", "pre-push");

    [Fact]
    public void Assert_an_update_merges_main_and_pushes_after_one_check()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        string head = ReadShortHead(4);
        _comments.Add(pullNumber: 4, body: MockComments.CreateReview(head), authorAssociation: "MEMBER");
        _comments.Add(pullNumber: 4, body: MockComments.CreateProof(head), authorAssociation: "OWNER");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        File.WriteAllText(Path.Combine(_clone, "note.txt"), "not committed");
        string before = DescribeCheckout();
        string parents = $"{RunGit(_clone, "rev-parse", "pull-4").Trim()} {RunGit(_clone, "rev-parse", "main")}";

        ProgramRun run = RunUpdate(UpdateOption, "4");

        string pushed = RunGit(Origin, "rev-parse", "pull-4")[..ShortCommitLength];
        Assert.Equal(
            $"#4 {head} check:passed review:yes proof:yes pushed {pushed}\n"
            + $"Checked 1 of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
        Assert.Equal(parents, RunGit(Origin, "log", "-1", "--format=%P", "pull-4"));
        Assert.Single(ReadCheckRuns());
        Assert.Equal(before, DescribeCheckout());
        Assert.Empty(Directory.EnumerateDirectories(_temporary, "check-open-prs-*"));
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_conflicting_branch_is_neither_checked_nor_pushed()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Menu, content: "stew\n");
        ChangeMain(file: Menu, content: "salad\n");
        string before = ReadOriginRefs();

        ProgramRun run = RunUpdate("4", UpdateOption);

        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:failed review:no proof:no not pushed, conflicts with main: {Menu}\n",
            run.Output);
        Assert.Equal(before, ReadOriginRefs());
        Assert.Empty(ReadCheckRuns());
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_branch_that_fails_the_check_is_not_pushed_and_the_next_one_is()
    {
        PrepareUpdates(CheckThatAlsoPrintsARefusal);
        OpenBranch(number: 4, file: FileThatFailsTheCheck, content: "");
        OpenBranch(number: 9, file: "pie.txt", content: "apple\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        string before = DescribeCheckout();

        ProgramRun run = RunUpdate(UpdateOption, "4", "9");

        string[] lines = run.Output.Split('\n');
        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:failed review:no proof:no not pushed, fails the check with main, ",
            lines[0]);
        string log = lines[0].Split("all output in ")[1].TrimEnd(':');
        Assert.Contains("step 1\n", File.ReadAllText(log));
        Assert.Contains($"\n#9 {ReadShortHead(9)} check:passed review:no proof:no pushed ", run.Output);
        Assert.EndsWith(": 1 failed.\n", run.Output);
        Assert.Equal(RunGit(_clone, "rev-parse", "pull-4"), RunGit(Origin, "rev-parse", "pull-4"));
        Assert.NotEqual(RunGit(_clone, "rev-parse", "pull-9"), RunGit(Origin, "rev-parse", "pull-9"));
        Assert.Equal(2, ReadCheckRuns().Length);
        Assert.Equal(before, DescribeCheckout());
        Assert.Single(Directory.EnumerateDirectories(_temporary, "check-open-prs-*"));
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_branch_that_has_main_is_checked_once_and_not_pushed()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        string before = ReadOriginRefs();

        ProgramRun run = RunUpdate(UpdateOption, "4");

        Assert.StartsWith(
            $"#4 {ReadShortHead(4)} check:passed review:no proof:no has main already, nothing pushed\n",
            run.Output);
        Assert.Single(ReadCheckRuns());
        Assert.Equal(before, ReadOriginRefs());
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_without_the_option_nothing_is_pushed()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        InstallHook();
        string before = ReadOriginRefs();

        RunScriptFor("4");

        Assert.Equal(before, ReadOriginRefs());
    }

    [Fact]
    public void Assert_updates_run_one_at_a_time()
    {
        PrepareUpdates(CheckThatRefusesCompany);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        OpenBranch(number: 9, file: "pie.txt", content: "apple\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        InstallHook();
        _pulls.Answer(page: 1, _pulls.All);
        ProcessStartInfo start = PrepareRun(UpdateOption, "4", "9");
        start.Environment["DOTNET_PROCESSOR_COUNT"] = "2";

        ProgramRun run = ProgramRun.Start(start);

        Assert.Equal(2, Regex.Count(run.Output, " pushed [0-9a-f]{7}\n"));
    }

    [Fact]
    public void Assert_the_option_without_numbers_does_nothing()
    {
        PrepareUpdates(CountingCheck);
        OpenBranch(number: 4, file: Bread, content: "rye\n");
        ChangeMain(file: "drinks.txt", content: "tea\n");
        string before = ReadOriginRefs();

        ProgramRun run = RunUpdate(UpdateOption);

        Assert.Equal("--update needs pull request numbers\n", run.Output);
        Assert.Equal(before, ReadOriginRefs());
        Assert.Empty(ReadCheckRuns());
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_fork_and_a_branch_on_another_base_are_left_alone()
    {
        PrepareUpdates(CountingCheck);
        OpenPullRequest(number: 4, file: Bread, content: "rye\n", headRepository: "stranger/menu");
        OpenPullRequest(number: 9, file: "pie.txt", content: "apple\n");
        _pulls.ChangeBase(number: 9, "lower");
        string before = ReadOriginRefs();

        ProgramRun run = RunUpdate(UpdateOption, "4", "9");

        Assert.Equal(
            "#4 skipped: from a fork\n#9 skipped: its base is lower, not main\n"
            + $"Checked 0 of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
        Assert.Equal(before, ReadOriginRefs());
        Assert.Empty(ReadCheckRuns());
        Assert.Equal(0, run.ExitCode);
    }

    private void PrepareUpdates(string check)
    {
        string hook = File.ReadAllText(Path.Combine(Starter.Tests.Repository.FindRoot(), HookFile));
        Commit(file: SettingsFile, content: "{}\n");
        Commit(file: HookFile, content: hook);
        ChangeMain(file: CheckFile, content: check);
        RunGit(_clone, "config", "user.name", "Cook");
        RunGit(_clone, "config", "user.email", "cook@localhost");
        RunGit(_clone, "config", "commit.gpgsign", "false");
    }

    private void OpenBranch(int number, string file, string content)
    {
        OpenPullRequest(number: number, file: file, content: content);
        RunGit(_clone, "push", "-q", "origin", $"pull-{number}:refs/heads/pull-{number}");
    }

    private void RemoveFromBranch(int number, string file)
    {
        RunGit(_clone, "checkout", "-q", $"pull-{number}");
        RunGit(_clone, "rm", "-q", file);
        RunGit(_clone, "commit", "-q", "-m", file);
        RunGit(_clone, "push", "-q", "origin", $"HEAD:refs/heads/pull-{number}");
        RunGit(_clone, "checkout", "-q", "main");
    }

    // Installed only now: the hook would also run the check for every push that sets a test up.
    private void InstallHook() =>
        WriteExecutable(InstalledHook, File.ReadAllText(Path.Combine(_clone, HookFile)));

    private static void WriteHook(string path, string command) => WriteExecutable(path, $"#!/bin/sh\n{command}\n");

    private static void WriteExecutable(string path, string content)
    {
        File.WriteAllText(path, content);
        SetExecutable(path, isExecutable: true);
    }

    private static void SetExecutable(string path, bool isExecutable)
    {
        if (!OperatingSystem.IsWindows())
        {
            UnixFileMode reading = UnixFileMode.UserRead | UnixFileMode.UserWrite;
            File.SetUnixFileMode(path, isExecutable ? reading | UnixFileMode.UserExecute : reading);
        }
    }

    private ProgramRun RunUpdate(params string[] arguments)
    {
        InstallHook();
        return RunScriptFor(arguments);
    }

    private ProgramRun RunUpdateFromASubfolder(string number)
    {
        _pulls.Answer(page: 1, _pulls.All);
        ProcessStartInfo start = PrepareRun(UpdateOption, number);
        start.WorkingDirectory = Path.Combine(_clone, ".githooks");
        return ProgramRun.Start(start);
    }

    private string ReadOriginRefs() => RunGit(Origin, "for-each-ref");

    private string[] ReadCheckRuns() => File.Exists(CheckRuns) ? File.ReadAllLines(CheckRuns) : [];
}
