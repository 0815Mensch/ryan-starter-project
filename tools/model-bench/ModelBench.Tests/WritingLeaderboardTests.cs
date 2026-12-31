using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class WritingLeaderboardTests
{
    private const string Haiku = "haiku@low+skills";

    private const string Sonnet = "sonnet@low+skills";

    private const string Opus = "opus@low+skills";

    private const string TicketKey = "ticket-key";

    [Fact]
    public void Assert_setups_are_ordered_by_counted_runs_then_tokens_over_those_runs()
    {
        RunResult[] fewer = [.. Tier(1, Haiku, passed: 6)];
        RunResult[] dearer = [.. Tier(1, Opus, passed: 7).Select(run => Using(run, input: 900))];
        RunResult[] cheaper =
        [
            .. Tier(1, Sonnet, passed: 7).Select(run => Using(run, input: run.IsPassed ? 200 : 90_000)),
        ];

        string board = Write([.. fewer, .. dearer, .. cheaper]);

        Assert.Equal([Sonnet, Opus, Haiku], Read(board, "Setup"));
        Assert.Equal(["1", "2", "3"], Read(board, "Rank"));
        Assert.Equal(["7 of 9", "7 of 9", "6 of 9"], Read(board, "Counted runs"));
        Assert.Equal(["200", "900", "0"], Read(board, "Tokens per counted run"));
    }

    [Fact]
    public void Assert_setups_with_equal_counted_runs_and_tokens_are_ordered_by_name()
    {
        string board = Write([.. Tier(1, Sonnet, passed: 7), .. Tier(1, Haiku, passed: 7)]);

        Assert.Equal([Haiku, Sonnet], Read(board, "Setup"));
    }

    [Fact]
    public void Assert_the_tokens_of_every_role_and_kind_are_added_up()
    {
        TokenCount tokens = TokenCount.Zero with { Input = 1, Output = 20, CacheWrite = 300, CacheRead = 4000 };
        RunResult[] runs =
        [
            .. Tier(1, Haiku, passed: 7).Select(run => run with
            {
                Usage =
                [
                    new RoleUsage(Role.Writer, "writer", tokens),
                    new RoleUsage(Role.Reviewer, "reviewer", tokens),
                ],
            }),
        ];

        string board = Write(runs);

        Assert.Equal(["8,642"], Read(board, "Tokens per counted run"));
    }

    [Fact]
    public void Assert_a_passed_run_that_did_not_follow_is_not_counted_with_skills()
    {
        RunResult[] runs = [.. Tier(1, Haiku, passed: 7)];
        runs[0] = runs[0] with { WorkflowFollowed = false };

        string board = Write(runs);

        Assert.Equal(["6 of 9"], Read(board, "Counted runs"));
    }

    [Fact]
    public void Assert_a_run_above_the_tier_where_the_ladder_stops_adds_nothing()
    {
        RunResult[] beyond = [.. Tier(3, Haiku, passed: 9)];

        string board = Write([.. Tier(1, Haiku, passed: 9), .. Tier(2, Haiku, passed: 7), .. beyond]);

        Assert.Equal(["16 of 18"], Read(board, "Counted runs"));
        Assert.Equal(["1"], Read(board, "Highest tier passed"));
        Assert.Equal(["1"], Read(board, "Rank"));
    }

    [Fact]
    public void Assert_a_ladder_passed_to_the_top_is_finished()
    {
        string board = Write([.. Enumerable.Range(1, 5).SelectMany(tier => Tier(tier, Haiku, passed: 8))]);

        Assert.Equal(["40 of 45"], Read(board, "Counted runs"));
        Assert.Equal(["5"], Read(board, "Highest tier passed"));
        Assert.Equal(["1"], Read(board, "Rank"));
    }

    [Fact]
    public void Assert_a_repeat_above_3_adds_nothing()
    {
        RunResult[] runs = [.. Tier(1, Haiku, passed: 7)];

        string board = Write([.. runs, runs[0] with { Repeat = 4 }]);

        Assert.Equal(["7 of 9"], Read(board, "Counted runs"));
    }

    [Fact]
    public void Assert_a_setup_with_an_unfinished_ladder_gets_no_rank()
    {
        RunResult[] finished = [.. Tier(1, Haiku, passed: 1)];
        RunResult[] unfinished = [.. Tier(1, Sonnet, passed: 9), .. Tier(2, Sonnet, passed: 8).Take(8)];
        RunResult[] screenOnly = [.. Tier(2, Opus, passed: 9).Take(1)];

        string board = Write([.. screenOnly, .. unfinished, .. finished]);

        Assert.Equal([Haiku, Sonnet, Opus], Read(board, "Setup"));
        Assert.Equal(["1", "-", "-"], Read(board, "Rank"));
        Assert.Equal(["1 of 9", "17 of 17", "0 of 0"], Read(board, "Counted runs"));
        Assert.Equal(["0", "1", "0"], Read(board, "Highest tier passed"));
        Assert.Equal("-", Read(board, "Tokens per counted run")[2]);
    }

    [Fact]
    public void Assert_places_and_keys_are_never_added_up()
    {
        RunResult[] runs = [.. Tier(1, Haiku, passed: 7)];
        RunResult[] elsewhere = [.. runs.Select(run => run with { Place = BuildPlace.Sandbox })];
        RunResult[] changed = [.. runs.Select(run => run with { Key = run.Key with { Shared = "shared-b" } })];

        string board = Write([.. runs, .. elsewhere, .. changed]);

        Assert.Equal(["7 of 9", "7 of 9", "7 of 9"], Read(board, "Counted runs"));
        Assert.Equal(["local", "local", "sandbox"], Read(board, "Built"));
        Assert.Equal(["shared-a", "shared-b", "shared-a"], Read(board, "Key"));
    }

    [Fact]
    public void Assert_runs_without_skills_stand_apart_without_a_rank()
    {
        RunResult[] skilled = [.. Tier(1, Sonnet, passed: 1)];
        RunResult[] bare = [.. Tier(1, "sonnet@low", passed: 2), .. Tier(1, "haiku@low", passed: 1)];
        bare = [.. bare.Select(run => run with { WorkflowFollowed = false })];

        string board = Write([.. skilled, .. bare]);

        string[] parts = board.Split("## Writing without skills");
        Assert.Equal([Sonnet], Read(parts[0], "Setup"));
        Assert.Equal(["haiku@low", "sonnet@low"], Read(parts[1], "Setup"));
        Assert.Equal(["1 of 9", "2 of 9"], Read(parts[1], "Counted runs"));
        Assert.DoesNotContain("Rank", parts[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_part_without_a_run_is_left_out()
    {
        Assert.Empty(Write([]));
        Assert.DoesNotContain("without skills", Write([.. Tier(1, Haiku, passed: 7)]), StringComparison.Ordinal);
        Assert.StartsWith("## Writing without skills", Write([.. Tier(1, "haiku@low", passed: 7)]));
    }

    [Fact]
    public void Assert_the_leaderboard_stands_above_the_tables_of_the_report()
    {
        RunResult[] runs = [.. Tier(1, Haiku, passed: 7)];

        string report = WriteReport(runs);

        Assert.Contains($"# Model benchmark report\n\n{Write(runs)}\n\n## Runs\n", report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_run_that_is_not_current_adds_nothing_to_the_leaderboard()
    {
        RunResult[] current = [.. Tier(1, Haiku, passed: 7)];
        RunResult[] outdated =
        [
            .. Tier(1, Sonnet, passed: 9).Select(run => run with { Key = run.Key with { Ticket = "older-key" } }),
        ];

        string report = WriteReport([.. current, .. outdated]);

        Assert.Contains($"\n\n{Write(current)}\n\n## Runs\n", report, StringComparison.Ordinal);
    }

    private static IEnumerable<RunResult> Tier(int tier, string setup, int passed) =>
        Enumerable.Range(0, Ladder.RunsPerTier).Select(index => new RunResult(
            Ticket: $"{tier}-{1 + (index / 3)}-ticket",
            Tier: tier,
            Setup: setup,
            Repeat: 1 + (index % 3),
            Key: new RunKey(Ticket: TicketKey, Shared: "shared-a"),
            Versions: [],
            IsPassed: index < passed,
            Reason: index < passed ? FailReason.None : FailReason.HiddenTestsFailed,
            HasPassedHidden: index < passed,
            HasPassedCheck: index < passed,
            HasTouchedRules: false,
            Flags: [],
            ReviewRounds: 0,
            ReviewVerdict: "",
            Turns: 1,
            Usage: [],
            Place: BuildPlace.Local,
            RegradedFrom: "")
        {
            WorkflowFollowed = true,
        });

    private static RunResult Using(RunResult run, long input) =>
        run with { Usage = [new RoleUsage(Role.Writer, "writer", TokenCount.Zero with { Input = input })] };

    private static string Write(RunResult[] runs) => WritingLeaderboard.Write(runs);

    private static string WriteReport(RunResult[] runs) => Report.Write(new ReportInputs(
        runs,
        runs.Select(run => run.Ticket).Distinct().ToDictionary(ticket => ticket, _ => TicketKey),
        Scores: [],
        Reviews: [],
        Matches: [],
        new CurrentCases([])));

    private static string[] Read(string board, string header) => ReportColumns.Read(report: board, header: header);
}
