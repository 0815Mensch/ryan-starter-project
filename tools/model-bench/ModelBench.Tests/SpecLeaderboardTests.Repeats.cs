using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class SpecLeaderboardTests
{
    [Fact]
    public async Task Assert_further_runs_count_and_each_ticket_weighs_as_3()
    {
        Ticket second = _scoring.AddTicket("3-01-sample");
        AddPaidRuns(Haiku, _scoring.Ticket, points: 4, count: 2 * Repeats, tokens: 100);
        AddPaidRuns(Haiku, second, points: 1, count: Repeats, tokens: 400);
        AddPaidRuns(Sonnet, _scoring.Ticket, points: 3, count: Repeats, tokens: 220);
        AddPaidRuns(Sonnet, second, points: 2, count: Repeats, tokens: 220);
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal([Sonnet, Haiku], ReportColumns.Read(board, "Setup"));
        Assert.Equal(["2.50", "2.50"], ReportColumns.Read(board, "Mean score"));
        Assert.Equal(["220", "200"], ReportColumns.Read(board, "Tokens per run"));
        Assert.Equal(["6 of 6", "6 of 6, +3"], ReportColumns.Read(board, "Runs"));
        Assert.Contains(
            "Rows with further repeats: order, score and tie tokens weigh each ticket as 3 runs of it",
            board,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_a_further_repeat_does_not_stand_in_for_repeat_3()
    {
        AddRuns(Haiku, points: 4, count: Repeats - 1);
        AddRun(Haiku, repeat: 4, points: 4, run => run);
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["-"], ReportColumns.Read(board, "Rank"));
        Assert.Equal(["2 of 3, +1"], ReportColumns.Read(board, "Runs"));
    }

    [Fact]
    public async Task Assert_a_further_run_not_yet_scored_takes_the_rank()
    {
        AddRuns(Haiku, points: 2, count: Repeats);
        await _scoring.RunCommandAsync("--judge");
        AddRun(Haiku, repeat: 4, points: 3, run => run);

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["-"], ReportColumns.Read(board, "Rank"));
        Assert.Equal(["1"], ReportColumns.Read(board, "Specs not scored"));
    }

    private void AddPaidRuns(string setup, Ticket ticket, int points, int count, int tokens)
    {
        string hash = RunKey.HashSpecTestTicket(_scoring.Files, ticket);
        AddRuns(setup, points, count, run => SetTokens(
            run with { Ticket = ticket.Name, Key = run.Key with { Ticket = hash } },
            TokenCount.Zero with { Output = tokens }));
    }
}
