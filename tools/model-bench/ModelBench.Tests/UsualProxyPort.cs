namespace ModelBench.Tests;

internal sealed class UsualProxyPort : IDisposable
{
    private static readonly SemaphoreSlim OneListener = new SemaphoreSlim(1, 1);

    private UsualProxyPort()
    {
    }

    public static async Task<UsualProxyPort> TakeAsync()
    {
        await OneListener.WaitAsync(TestContext.Current.CancellationToken);
        return new UsualProxyPort();
    }

    public void Dispose() => OneListener.Release();
}
