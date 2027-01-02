using ModelBench.Running;
using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed partial class WritingLeaderboardTests
{
    [Fact]
    public void Assert_setups_are_ordered_by_counted_runs_then_tokens_over_all_runs()
    {
        RunResult[] fewer = [.. Tier(1, Haiku, passed: 6)];
        RunResult[] dearer = [.. Tier(1, Opus, passed: 7).Select(run => Using(run, input: 900))];
        RunResult[] cheaper =
        [
            .. Tier(1, Sonnet, passed: 7).Select(run => Using(run, input: run.IsPassed ? 200 : 90_000)),
        ];

        string board = Write([.. fewer, .. dearer, .. cheaper]);

        Assert.Equal([Opus, Sonnet, Haiku], Read(board, "Setup"));
        Assert.Equal(["1", "2", "3"], Read(board, "Rank"));
        Assert.Equal(["7 of 9", "7 of 9", "6 of 9"], Read(board, "Counted runs"));
        Assert.Equal(["900", "20,155", "0"], Read(board, "Tokens per run"));
    }

    [Fact]
    public void Assert_tied_setups_are_ordered_by_tokens_per_run_not_by_their_sum()
    {
        RunResult[] shorter =
        [
            .. Tier(1, Haiku, passed: 9).Concat(Tier(2, Haiku, passed: 7)).Select(run => Using(run, input: 100)),
        ];
        RunResult[] longer =
        [
            .. Tier(1, Sonnet, passed: 8)
                .Concat(Tier(2, Sonnet, passed: 8))
                .Concat(Tier(3, Sonnet, passed: 0))
                .Select(run => Using(run, input: 90)),
        ];

        string board = Write([.. shorter, .. longer]);

        Assert.Equal([Sonnet, Haiku], Read(board, "Setup"));
        Assert.Equal(["16 of 27", "16 of 18"], Read(board, "Counted runs"));
    }

    [Fact]
    public void Assert_a_row_without_a_run_on_its_ladder_shows_no_tokens()
    {
        string board = Write([.. Tier(3, Haiku, passed: 9).Select(run => Using(run, input: 900))]);

        Assert.Equal(["-"], Read(board, "Tokens per run"));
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

        Assert.Equal(["8,642"], Read(board, "Tokens per run"));
    }
}
