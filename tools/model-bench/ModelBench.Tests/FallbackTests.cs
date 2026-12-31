using ModelBench.Running;

namespace ModelBench.Tests;

public sealed class FallbackTests
{
    [Theory]
    [InlineData(0, 4, true)]
    [InlineData(1, 4, false)]
    [InlineData(1, 9, true)]
    [InlineData(2, 9, false)]
    [InlineData(2, 12, true)]
    [InlineData(3, 12, false)]
    [InlineData(4, 24, true)]
    [InlineData(5, 24, false)]
    [InlineData(0, 0, false)]
    public void Assert_fewer_than_1_in_5_is_due(int successes, int attempts, bool isDue) =>
        Assert.Equal(isDue, Fallback.IsDue(successes, attempts));
}
