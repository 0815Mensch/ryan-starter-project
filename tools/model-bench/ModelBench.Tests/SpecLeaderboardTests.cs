using ModelBench.Copies;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class SpecLeaderboardTests : IDisposable
{
    private const string Heading = "### Spec leaderboard";

    private const string HaikuId = "claude-haiku-5-5";

    private const string Haiku = "haiku@low+skills-continuous";

    private const string Opus = "opus@low+skills-continuous";

    private const string Sonnet = "sonnet@low+skills-continuous";

    private const int Repeats = 3;

    private readonly MockScoring _scoring = new MockScoring();

    public void Dispose() => _scoring.Dispose();

    [Fact]
    public async Task Assert_setups_are_ordered_by_the_mean_score_over_all_45_runs()
    {
        Ticket[] tickets =
        [
            _scoring.Ticket,
            .. Enumerable.Range(1, 14).Select(number => _scoring.AddTicket($"3-{number:00}-sample")),
        ];
        foreach ((Ticket ticket, int index) in tickets.Select((ticket, index) => (ticket, index)))
        {
            AddRunsOfTicket(Haiku, ticket, points: index < 10 ? 5 : 1);
            AddRunsOfTicket(Sonnet, ticket, points: 4);
        }

        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["1", "2"], ReportColumns.Read(board, "Rank"));
        Assert.Equal([Sonnet, Haiku], ReportColumns.Read(board, "Setup"));
        Assert.Equal(["4.00", "3.67"], ReportColumns.Read(board, "Mean score"));
        Assert.Equal(["45 of 45", "45 of 45"], ReportColumns.Read(board, "Runs"));
    }

    [Fact]
    public async Task Assert_a_run_without_a_spec_or_a_finished_spec_review_counts_0()
    {
        AddRuns(Haiku, points: 5, count: 2);
        AddRun(Haiku, repeat: 3, points: 5, run => run with { HasFinishedSpecReview = false });
        AddRuns(Sonnet, points: 4, count: 2);
        AddRun(Sonnet, repeat: 3, points: 4, run => run with { Reason = FailReason.NoSpec });
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["1", "2"], ReportColumns.Read(board, "Rank"));
        Assert.Equal([Haiku, Sonnet], ReportColumns.Read(board, "Setup"));
        Assert.Equal(["3.33", "2.67"], ReportColumns.Read(board, "Mean score"));
    }

    [Fact]
    public async Task Assert_a_tie_goes_to_fewer_tokens()
    {
        AddRuns(Haiku, points: 4, count: Repeats, run => SetTokens(run, TokenCount.Zero with { CacheRead = 400 }));
        AddRuns(
            Sonnet,
            points: 4,
            count: Repeats,
            run => SetTokens(run, new TokenCount(100, 100, 50, 50, CostUsd: 0, IsCostComplete: true)));
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal([Sonnet, Haiku], ReportColumns.Read(board, "Setup"));
        Assert.Equal(["300", "400"], ReportColumns.Read(board, "Tokens per run"));
    }

    [Fact]
    public async Task Assert_means_within_0_3_of_the_best_left_tie_and_ties_do_not_chain()
    {
        AddRanked(Haiku, lastMarks: "4/4/4", tokens: 300);
        AddRanked(Opus, lastMarks: "4/3/3", tokens: 200);
        AddRanked(Sonnet, lastMarks: "3/3/2", tokens: 100);
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal([Opus, Haiku, Sonnet], ReportColumns.Read(board, "Setup"));
        Assert.Equal(["3.78", "4.00", "3.56"], ReportColumns.Read(board, "Mean score"));
    }

    [Fact]
    public async Task Assert_tied_setups_with_equal_tokens_go_by_name()
    {
        AddRanked(Haiku, lastMarks: "4/3/3", tokens: 100);
        AddRanked(Opus, lastMarks: "4/4/4", tokens: 100);
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal([Haiku, Opus], ReportColumns.Read(board, "Setup"));
    }

    [Fact]
    public async Task Assert_thirds_do_not_break_a_tie()
    {
        foreach (int repeat in Enumerable.Range(1, Repeats))
        {
            AddRun(Haiku, repeat, "1/1/2", run => SetTokens(run, TokenCount.Zero with { Output = 100 }));
            AddRun(
                Sonnet,
                repeat,
                points: repeat == Repeats ? 2 : 1,
                run => SetTokens(run, TokenCount.Zero with { Output = 200 }));
        }

        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal([Haiku, Sonnet], ReportColumns.Read(board, "Setup"));
        Assert.Equal(["1.33", "1.33"], ReportColumns.Read(board, "Mean score"));
    }

    [Fact]
    public async Task Assert_a_setup_with_a_run_missing_or_unscored_gets_no_rank()
    {
        AddRuns(Haiku, points: 2, count: Repeats);
        AddRuns(Opus, points: 5, count: 2);
        AddRuns(Sonnet, points: 5, count: 2);
        await _scoring.RunCommandAsync("--judge");
        AddRun(Sonnet, repeat: 3, points: 3, run => run);

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["1", "-", "-"], ReportColumns.Read(board, "Rank"));
        Assert.Equal([Haiku, Opus, Sonnet], ReportColumns.Read(board, "Setup"));
        Assert.Equal(["2.00", "-", "-"], ReportColumns.Read(board, "Mean score"));
        Assert.Equal(["3 of 3", "2 of 3", "3 of 3"], ReportColumns.Read(board, "Runs"));
        Assert.Equal(["0", "0", "1"], ReportColumns.Read(board, "Specs not scored"));
    }

    [Fact]
    public async Task Assert_a_failed_run_counts_0()
    {
        AddRuns(Haiku, points: 3, count: 2);
        AddRun(Haiku, repeat: 3, points: 3, run => run with { Reason = FailReason.TurnCap });
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["1"], ReportColumns.Read(board, "Rank"));
        Assert.Equal(["2.00"], ReportColumns.Read(board, "Mean score"));
        Assert.Equal(["0"], ReportColumns.Read(board, "Specs not scored"));
    }

    [Fact]
    public async Task Assert_a_run_that_counts_0_needs_no_score_for_a_rank()
    {
        AddRuns(Haiku, points: 5, count: 2);
        await _scoring.RunCommandAsync("--judge");
        AddRun(Haiku, repeat: 3, points: 3, run => run with { HasFinishedSpecReview = false });

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["1"], ReportColumns.Read(board, "Rank"));
        Assert.Equal(["3.33"], ReportColumns.Read(board, "Mean score"));
        Assert.Equal(["0"], ReportColumns.Read(board, "Specs not scored"));
    }

    [Fact]
    public async Task Assert_a_further_repeat_adds_nothing()
    {
        AddRuns(Haiku, points: 2, count: Repeats);
        AddRun(Haiku, repeat: 4, points: 5, run => SetTokens(run, TokenCount.Zero with { Output = 900 }));
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["1"], ReportColumns.Read(board, "Rank"));
        Assert.Equal(["2.00"], ReportColumns.Read(board, "Mean score"));
        Assert.Equal(["3 of 3"], ReportColumns.Read(board, "Runs"));
        Assert.Equal(["0"], ReportColumns.Read(board, "Tokens per run"));
    }

    [Fact]
    public async Task Assert_runs_of_different_keys_are_not_added_up()
    {
        AddRuns(Haiku, points: 2, count: 2);
        AddRun(Haiku, repeat: 3, points: 2, run => run with { Key = run.Key with { Shared = "newer" } });
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["-", "-"], ReportColumns.Read(board, "Rank"));
        Assert.Equal(["1 of 3", "2 of 3"], ReportColumns.Read(board, "Runs"));
    }

    [Fact]
    public async Task Assert_a_run_of_a_changed_ticket_is_not_in_the_leaderboard()
    {
        AddRuns(Haiku, points: 2, count: 2);
        AddRun(Haiku, repeat: 3, points: 2, run => run with { Key = run.Key with { Ticket = "older ticket" } });
        await _scoring.RunCommandAsync("--judge");

        string board = await ReadLeaderboardAsync();

        Assert.Equal(["-"], ReportColumns.Read(board, "Rank"));
        Assert.Equal(["2 of 3"], ReportColumns.Read(board, "Runs"));
    }

    [Fact]
    public async Task Assert_the_approved_specs_mean_score_stands_under_the_leaderboard()
    {
        _scoring.Sessions.ReferencePoints = 3;
        _scoring.AddTicket("3-1-sample");
        AddRuns(Haiku, points: 5, count: Repeats);
        await _scoring.RunCommandAsync("--judge");

        string report = await ReadReportAsync();

        int approved = report.IndexOf(
            "Approved specs: mean score 3.00 (1 of 2 scored)",
            StringComparison.Ordinal);
        Assert.InRange(
            approved,
            report.IndexOf(Heading, StringComparison.Ordinal),
            report.IndexOf("| Setup | Tier |", StringComparison.Ordinal));
    }

    private static SpecResult SetTokens(SpecResult run, TokenCount tokens) => run with
    {
        Usage = [new RoleUsage(Role.Writer, HaikuId, tokens)],
    };

    private void AddRuns(string setup, int points, int count, Func<SpecResult, SpecResult>? change = null)
    {
        foreach (int repeat in Enumerable.Range(1, count))
        {
            AddRun(setup, repeat, points, change ?? (run => run));
        }
    }

    private void AddRanked(string setup, string lastMarks, int tokens)
    {
        Func<SpecResult, SpecResult> spend = run => SetTokens(run, TokenCount.Zero with { Output = tokens });
        AddRuns(setup, points: 4, count: Repeats - 1, spend);
        AddRun(setup, Repeats, lastMarks, spend);
    }

    private void AddRun(string setup, int repeat, int points, Func<SpecResult, SpecResult> change) =>
        AddRun(setup, repeat, $"{points}", change);

    private void AddRun(string setup, int repeat, string marks, Func<SpecResult, SpecResult> change) =>
        _scoring.AddSpec(
            MockScoring.CreateSpecWorth(marks, "sample"),
            run => change(run with { Setup = setup, Repeat = repeat, HasFinishedSpecReview = true }));

    private void AddRunsOfTicket(string setup, Ticket ticket, int points)
    {
        string hash = RunKey.HashSpecTestTicket(_scoring.Files, ticket);
        AddRuns(
            setup,
            points,
            Repeats,
            run => run with { Ticket = ticket.Name, Key = run.Key with { Ticket = hash } });
    }

    private async Task<string> ReadLeaderboardAsync()
    {
        string report = await ReadReportAsync();
        return report[report.IndexOf(Heading, StringComparison.Ordinal)..];
    }

    private async Task<string> ReadReportAsync()
    {
        _scoring.Output.GetStringBuilder().Clear();
        await _scoring.RunCommandAsync("--report");
        return _scoring.Output.ToString();
    }
}
