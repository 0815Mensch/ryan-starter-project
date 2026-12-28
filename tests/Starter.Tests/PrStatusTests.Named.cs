namespace Starter.Tests;

public sealed partial class PrStatusTests
{
    [Fact]
    public void Assert_only_the_named_pull_requests_get_a_line()
    {
        ListPullRequests(Pull(number: 4, "Add soup"), Pull(number: 9, "Add pie", isDraft: true), Pull(12, "Add tea"));
        AnswerPullRequest(number: 9, mergeable: true);
        AnswerPullRequest(number: 12, mergeable: true);

        ProgramRun run = RunScript("12", "9", "12");

        Assert.Equal(
            "#9 draft mergeable:yes checks:none review:no proof:no Add pie\n"
            + "#12 mergeable:yes checks:none review:no proof:no Add tea\n",
            run.Output);
        Assert.Equal(0, run.ExitCode);
    }

    [Fact]
    public void Assert_a_number_that_is_not_open_is_said_before_the_others()
    {
        ListPullRequests(Pull(number: 4, "Add soup"));
        AnswerPullRequest(number: 4, mergeable: true);

        ProgramRun run = RunScript("99", "4", "98");

        Assert.Equal(
            "#99 is not an open pull request: not listed\n"
            + "#98 is not an open pull request: not listed\n"
            + "#4 mergeable:yes checks:none review:no proof:no Add soup\n",
            run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Assert_only_missing_numbers_give_only_their_lines(int otherOpen)
    {
        ListPullRequests(Enumerable.Range(1, otherOpen).Select(number => Pull(number, "Add soup")).ToArray());

        ProgramRun run = RunScript("99");

        Assert.Equal("#99 is not an open pull request: not listed\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_an_argument_that_is_no_number_reads_nothing()
    {
        ProgramRun run = RunScript("4", "abc", "-3", "0", "99999999999");

        Assert.Equal("Not a pull request number: abc, -3, 0, 99999999999\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }

    [Fact]
    public void Assert_a_failed_read_gives_only_its_reason_also_with_a_missing_number()
    {
        ListPullRequests(Pull(number: 4, "Add soup"));

        ProgramRun run = RunScript("4", "99");

        Assert.Equal($"gh failed: gh: Not Found: {_comments.BuildPagePath(pullNumber: 4, page: 1)}\n", run.Output);
        Assert.Equal(1, run.ExitCode);
    }
}
