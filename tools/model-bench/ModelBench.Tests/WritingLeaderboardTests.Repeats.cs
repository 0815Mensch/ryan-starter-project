using ModelBench.Judging;
using ModelBench.Running;

namespace ModelBench.Tests;

public sealed partial class WritingLeaderboardTests
{
    private const string Note =
        "Rows with further repeats: order, score and tie tokens weigh each ticket as 3 runs of it; "
        + "the counts and the token figure are of all runs.";

    [Fact]
    public void Assert_further_repeats_count_and_each_ticket_weighs_as_3_runs()
    {
        RunResult[] further =
        [
            .. OfTicket(Sonnet, ticket: 1, runs: 6, failed: 3).Select(run => Using(run, input: 100)),
            .. OfTicket(Sonnet, ticket: 2, runs: 3, failed: 1).Select(run => Using(run, input: 400)),
            .. OfTicket(Sonnet, ticket: 3, runs: 3, failed: 0).Select(run => Using(run, input: 400)),
        ];
        RunResult[] usual = [.. Tier(1, Haiku, passed: 7)];
        RunScore[] scores =
        [
            .. ScoreRuns(further.Where(run => run.Ticket == "1-1-ticket"), points: 5),
            .. ScoreRuns(further.Where(run => run.Ticket != "1-1-ticket"), points: 2),
            .. ScoreRuns(usual, points: 4),
        ];

        string board = Write([.. further, .. usual], scores);

        Assert.Equal([Haiku, Sonnet], Read(board, "Setup"));
        Assert.Equal(["7 of 9", "8 of 12"], Read(board, "Counted runs"));
        Assert.Equal(["4.00", "2.69"], Read(board, "Score of counted runs"));
        Assert.Equal(["0", "250"], Read(board, "Tokens per run"));
        Assert.Contains(Note, board, StringComparison.Ordinal);
        Assert.DoesNotContain("further repeats", Write(usual), StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_tie_tokens_weigh_each_ticket_as_3_runs()
    {
        RunResult[] further =
        [
            .. OfTicket(Haiku, ticket: 1, runs: 6, failed: 0).Select(run => Using(run, input: 100)),
            .. OfTicket(Haiku, ticket: 2, runs: 3, failed: 0).Select(run => Using(run, input: 400)),
            .. OfTicket(Haiku, ticket: 3, runs: 3, failed: 2).Select(run => Using(run, input: 400)),
        ];
        RunResult[] usual = [.. Tier(1, Sonnet, passed: 7).Select(run => Using(run, input: 270))];

        string board = Write([.. further, .. usual], ScoreRuns([.. further, .. usual], points: 3));

        Assert.Equal([Sonnet, Haiku], Read(board, "Setup"));
        Assert.Equal(["7 of 9", "10 of 12"], Read(board, "Counted runs"));
    }

    [Fact]
    public void Assert_a_further_repeat_does_not_stand_in_for_repeat_3()
    {
        RunResult[] runs =
        [
            .. Tier(1, Haiku, passed: 9).Select(run =>
                run is { Ticket: "1-1-ticket", Repeat: 3 } ? run with { Repeat = 4 } : run),
        ];

        string board = Write(runs);

        Assert.Equal(["-"], Read(board, "Rank"));
        Assert.Equal(["9 of 9"], Read(board, "Counted runs"));
    }

    [Fact]
    public void Assert_a_further_run_not_yet_scored_takes_the_rank()
    {
        RunResult[] runs = [.. Tier(1, Haiku, passed: 7)];

        string board = Write([.. runs, runs[0] with { Repeat = 4 }], ScoreRuns(runs, points: 4));

        Assert.Equal(["-"], Read(board, "Rank"));
        Assert.Equal(["- (7 of 8 scored)"], Read(board, "Score of counted runs"));
    }

    [Fact]
    public void Assert_further_runs_without_skills_bring_no_note()
    {
        RunResult[] runs = [.. Tier(1, "haiku@low", passed: 9)];

        string board = Write([.. runs, runs[0] with { Repeat = 4 }]);

        Assert.DoesNotContain("further repeats", board, StringComparison.Ordinal);
    }

    private static IEnumerable<RunResult> OfTicket(string setup, int ticket, int runs, int failed) =>
        Enumerable.Range(1, runs).Select(repeat =>
            Tier(1, setup, passed: repeat > failed ? Ladder.RunsPerTier : 0)
                .ElementAt(Ladder.RunsPerTicket * (ticket - 1)) with { Repeat = repeat });
}
