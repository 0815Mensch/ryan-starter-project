namespace ModelBench.Tests;

public sealed class BubblewrapOrSkipTests
{
    private const string Needed = "yes";

    [Fact]
    public void Assert_a_needed_bubblewrap_that_cannot_start_fails_the_test() =>
        Assert.Equal(BubblewrapTest.Fail, BubblewrapOrSkip.Decide(hasStarted: false, Needed));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Assert_a_bubblewrap_that_is_not_needed_skips_the_test(string? needed) =>
        Assert.Equal(BubblewrapTest.Skip, BubblewrapOrSkip.Decide(hasStarted: false, needed));

    [Theory]
    [InlineData(null)]
    [InlineData(Needed)]
    public void Assert_a_bubblewrap_that_starts_runs_the_test(string? needed) =>
        Assert.Equal(BubblewrapTest.Run, BubblewrapOrSkip.Decide(hasStarted: true, needed));

    [Fact]
    public void Assert_the_ci_workflow_needs_bubblewrap()
    {
        string workflow = File.ReadAllText(Fixture.Locate("../../../../.github/workflows/ci.yml"))
            .ReplaceLineEndings("\n");

        Assert.Contains($"\n  {BubblewrapOrSkip.NeededVariable}: {Needed}\n", workflow, StringComparison.Ordinal);
    }
}
