namespace Starter.Tests;

public sealed class SideBySideTests
{
    private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(3);

    private static readonly TaskCompletionSource FirstStarted = new TaskCompletionSource();

    private static readonly TaskCompletionSource SecondStarted = new TaskCompletionSource();

    [Fact]
    public Task Assert_a_test_runs_beside_another_test_of_its_class() => Meet(FirstStarted, SecondStarted);

    [Fact]
    public Task Assert_the_other_test_of_the_class_runs_beside_it() => Meet(SecondStarted, FirstStarted);

    private static Task Meet(TaskCompletionSource own, TaskCompletionSource other)
    {
        own.SetResult();
        return other.Task.WaitAsync(LongestWait, TestContext.Current.CancellationToken);
    }
}
