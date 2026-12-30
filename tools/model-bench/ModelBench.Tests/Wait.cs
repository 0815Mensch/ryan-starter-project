namespace ModelBench.Tests;

internal static class Wait
{
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan BetweenLooks = TimeSpan.FromMilliseconds(10);

    public static async Task UntilAsync(Func<bool> isThere)
    {
        using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(
            TestContext.Current.CancellationToken);
        limit.CancelAfter(Longest);
        while (!isThere())
        {
            await Task.Delay(BetweenLooks, limit.Token);
        }
    }
}
