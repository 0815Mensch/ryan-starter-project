using ModelBench.Judging;

namespace ModelBench.Tests;

public sealed class HandoffComparisonTests
{
    private const int RunsOfTwoFinalists = 24;

    private const int ContinuousPassed = 20;

    private const decimal ContinuousScore = 4.0m;

    public static TheoryData<int, decimal, Type> Differences => new TheoryData<int, decimal, Type>
    {
        { 2, 0.5m, typeof(AsGood) },
        { 3, 0.0m, typeof(NotAsGood) },
        { 0, 1.0m, typeof(NotAsGood) },
        { -4, -1.0m, typeof(AsGood) },
    };

    [Theory]
    [MemberData(nameof(Differences))]
    public void Assert_as_good_needs_at_most_2_of_24_fewer_and_half_a_point_lower(
        int passedFewer,
        decimal scoreLower,
        Type conclusion)
    {
        MethodFigures continuous = Figures(ContinuousPassed, ContinuousScore);
        MethodFigures handoff = Figures(ContinuousPassed - passedFewer, ContinuousScore - scoreLower);

        Assert.IsType(conclusion, HandoffComparison.Compare(handoff, continuous));
    }

    [Fact]
    public void Assert_another_count_of_runs_allows_the_same_share()
    {
        MethodFigures continuous = new MethodFigures(Runs: 12, Passed: 12, Scored: 12, Points: 48);
        MethodFigures oneFewer = new MethodFigures(Runs: 12, Passed: 11, Scored: 11, Points: 44);
        MethodFigures twoFewer = new MethodFigures(Runs: 12, Passed: 10, Scored: 10, Points: 40);

        Assert.IsType<AsGood>(HandoffComparison.Compare(oneFewer, continuous));
        Assert.IsType<NotAsGood>(HandoffComparison.Compare(twoFewer, continuous));
    }

    [Fact]
    public void Assert_exactly_half_a_point_lower_is_as_good_with_means_of_thirds()
    {
        decimal fourThirds = 4m / 3m;
        MethodFigures handoff = new MethodFigures(Runs: 2, Passed: 2, Scored: 2, Points: fourThirds + fourThirds);
        MethodFigures continuous = new MethodFigures(Runs: 2, Passed: 2, Scored: 2, Points: 1m + (8m / 3m));

        Assert.IsType<AsGood>(HandoffComparison.Compare(handoff, continuous));
    }

    [Fact]
    public void Assert_a_method_without_a_run_gives_no_conclusion()
    {
        MethodFigures none = new MethodFigures(Runs: 0, Passed: 0, Scored: 0, Points: 0);
        MethodFigures some = Figures(ContinuousPassed, ContinuousScore);

        Assert.IsType<NoConclusion>(HandoffComparison.Compare(none, some));
        Assert.IsType<NoConclusion>(HandoffComparison.Compare(some, none));
    }

    private static MethodFigures Figures(int passed, decimal meanScore) => new MethodFigures(
        Runs: RunsOfTwoFinalists,
        Passed: passed,
        Scored: passed,
        Points: passed * meanScore);
}
