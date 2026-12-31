using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class FinalsFixture : IAsyncLifetime
{
    public static readonly Wrapper[] Wrappers = [Wrapper.ClaudeCode, Wrapper.OpenCode];

    public static readonly ModelChoice[] OneModel = [ModelChoice.Parse("gpt-oss:20b")];

    private readonly MockFinals _screened = new MockFinals(OneModel);

    private readonly MockFinals _finished = new MockFinals(OneModel);

    public async ValueTask InitializeAsync()
    {
        await _screened.ScreenFollowedAsync(Wrappers);
        _finished.CopyResultsOf(_screened);
        FinalsDone done = Assert.IsType<FinalsDone>(await _finished.RunAsync(Wrappers, Wrapper.OpenCode));
        Assert.True(done.HasEveryRun);
    }

    public ValueTask DisposeAsync()
    {
        _screened.Dispose();
        _finished.Dispose();
        return ValueTask.CompletedTask;
    }

    internal void CopyScreenTo(MockFinals finals) => finals.CopyResultsOf(_screened);

    internal void CopyFinalsTo(MockFinals finals) => finals.CopyResultsOf(_finished);
}
