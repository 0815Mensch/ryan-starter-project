using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using static ModelBench.Tests.StageReportFixtures;

namespace ModelBench.Tests;

public sealed class FinalistsTests
{
    private static readonly ModelChoice Qwen = ModelChoice.Parse("qwen3:8b");

    [Fact]
    public void Assert_finalists_are_ordered_over_both_halves_and_all_models()
    {
        IReadOnlyList<WrapperRuns> ordered = StageReport.Order(
        [
            Ran(
                Wrapper.ClaudeCode,
                [
                    .. Runs(Wrapper.ClaudeCode, passed: 4),
                    .. RunsWithSkills(Wrapper.ClaudeCode, followed: 2),
                ]),
            Ran(
                Wrapper.OpenCode,
                [.. Runs(Wrapper.OpenCode, passed: 2), .. Runs(Wrapper.OpenCode, passed: 4, model: Qwen)]),
            Ran(
                Wrapper.Pi,
                [.. Runs(Wrapper.Pi, passed: 1, tokens: 10), .. RunsWithSkills(Wrapper.Pi, followed: 4)]),
        ]);

        Assert.Equal([Wrapper.OpenCode, Wrapper.ClaudeCode, Wrapper.Pi], ordered.Select(runs => runs.Wrapper));
        Assert.Equal([Wrapper.OpenCode, Wrapper.ClaudeCode, Wrapper.Pi], Finalists.Choose(ordered));
    }

    [Fact]
    public void Assert_a_third_one_passed_run_behind_the_second_is_a_finalist()
    {
        IReadOnlyList<Wrapper> finalists = Choose(
            Passing(Wrapper.OpenCode, 4),
            Passing(Wrapper.Codex, 3),
            Passing(Wrapper.Pi, 2));

        Assert.Equal([Wrapper.OpenCode, Wrapper.Codex, Wrapper.Pi], finalists);
    }

    [Fact]
    public void Assert_a_third_two_behind_and_a_fourth_are_no_finalists()
    {
        IReadOnlyList<Wrapper> behind = Choose(
            Passing(Wrapper.OpenCode, 4),
            Passing(Wrapper.Codex, 3),
            Passing(Wrapper.Pi, 1));
        IReadOnlyList<Wrapper> fourth = Choose(
            Passing(Wrapper.OpenCode, 4),
            Passing(Wrapper.Codex, 4),
            Passing(Wrapper.Pi, 4),
            Passing(Wrapper.Qwen, 4));

        Assert.Equal([Wrapper.OpenCode, Wrapper.Codex], behind);
        Assert.Equal(3, fourth.Count);
    }

    [Fact]
    public void Assert_a_wrapper_without_a_passed_run_is_no_finalist()
    {
        Assert.Equal([Wrapper.Codex], Choose(Passing(Wrapper.OpenCode, 0), Passing(Wrapper.Codex, 1)));
        Assert.Empty(Choose(Passing(Wrapper.OpenCode, 0), Passing(Wrapper.Codex, 0)));
    }

    [Fact]
    public void Assert_a_passed_run_that_did_not_follow_counts_in_no_ranking_with_skills()
    {
        WrapperRuns unfollowed = Ran(Wrapper.OpenCode, [.. RunsWithSkills(Wrapper.OpenCode, followed: 0)]);
        WrapperRuns followed = Ran(Wrapper.ClaudeCode, [.. RunsWithSkills(Wrapper.ClaudeCode, followed: 1)]);

        IReadOnlyList<WrapperRuns> ordered = StageReport.Order([unfollowed, followed]);

        Assert.Equal(4, unfollowed.Passed);
        Assert.Equal(0, unfollowed.Counted);
        Assert.Equal([Wrapper.ClaudeCode, Wrapper.OpenCode], ordered.Select(runs => runs.Wrapper));
        Assert.Equal([Wrapper.ClaudeCode], Finalists.Choose(ordered));
    }

    [Fact]
    public void Assert_tokens_of_runs_that_did_not_count_break_no_tie()
    {
        WrapperRuns cheapCounted = Ran(
            Wrapper.Codex,
            [.. Runs(Wrapper.Codex, passed: 1, tokens: 10).Take(1), .. Runs(Wrapper.Codex, passed: 0, tokens: 900)]);
        WrapperRuns dearCounted = Ran(
            Wrapper.OpenCode,
            [.. Runs(Wrapper.OpenCode, passed: 1, tokens: 20).Take(1)]);

        IReadOnlyList<WrapperRuns> ordered = StageReport.Order([dearCounted, cheapCounted]);

        Assert.Equal([Wrapper.Codex, Wrapper.OpenCode], ordered.Select(runs => runs.Wrapper));
    }

    private static WrapperRuns Ran(Wrapper wrapper, IReadOnlyList<RunResult> runs) => new WrapperRuns(wrapper, runs);

    private static WrapperRuns Passing(Wrapper wrapper, int passed) => Ran(wrapper, [.. Runs(wrapper, passed)]);

    private static IReadOnlyList<Wrapper> Choose(params WrapperRuns[] wrappers) =>
        Finalists.Choose(StageReport.Order(wrappers));
}
