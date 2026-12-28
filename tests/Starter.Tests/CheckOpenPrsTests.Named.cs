namespace Starter.Tests;

public sealed partial class CheckOpenPrsTests
{
    [Fact]
    public void Assert_only_the_named_pull_requests_are_checked()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        OpenPullRequest(number: 9, file: FileThatFailsTheCheck, content: "");
        OpenPullRequest(number: 12, file: "pie.txt", content: "apple\n");
        _comments.RemoveAnswer(pullNumber: 9);

        ProgramRun run = RunScriptFor("12", "4", "12");

        Assert.Equal(
            $"#4 {ReadShortHead(4)} check:passed review:no proof:no\n"
            + $"#12 {ReadShortHead(12)} check:passed review:no proof:no\n"
            + $"Checked 2 of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_number_that_is_not_open_and_ready_is_said_and_the_others_are_checked()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n");
        OpenPullRequest(number: 9, file: "pie.txt", content: "apple\n", isDraft: true);

        ProgramRun run = RunScriptFor("4", "9", "99");

        Assert.Equal(
            "#9 is not an open ready pull request: not checked\n"
            + "#99 is not an open ready pull request: not checked\n"
            + $"#4 {ReadShortHead(4)} check:passed review:no proof:no\n"
            + $"Checked 1 of the open pull requests against main {ReadMain()}: 2 not checked.\n",
            run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_failed_check_and_a_missing_number_are_counted_apart()
    {
        OpenPullRequest(number: 4, file: FileThatFailsTheCheck, content: "");

        ProgramRun run = RunScriptFor("4", "99");

        Assert.EndsWith(": 1 failed, 1 not checked.\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_named_fork_is_skipped()
    {
        OpenPullRequest(number: 4, file: "bread.txt", content: "rye\n", headRepository: "stranger/menu");

        ProgramRun run = RunScriptFor("4");

        Assert.Equal(
            $"#4 skipped: from a fork\nChecked 0 of the open pull requests against main {ReadMain()}: all pass.\n",
            run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_an_argument_that_is_no_number_checks_nothing()
    {
        ProgramRun run = ProgramRun.Start(PrepareRun("4", "abc", "0"));

        Assert.Equal("Not a pull request number: abc, 0\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    private ProgramRun RunScriptFor(params string[] numbers)
    {
        _pulls.Answer(page: 1, _pulls.All);
        return ProgramRun.Start(PrepareRun(numbers));
    }
}
