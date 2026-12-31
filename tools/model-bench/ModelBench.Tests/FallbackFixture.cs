using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class FallbackFixture : IAsyncLifetime
{
    public static readonly ModelChoice[] TwoModels =
        [FinalsFixture.OneModel[0], ModelChoice.Parse("qwen3:8b")];

    private static readonly Wrapper[] Wrappers = FinalsFixture.Wrappers;

    private readonly FinalsFixture _passing = new FinalsFixture();

    private readonly MockFinals _twoModelScreen = new MockFinals(TwoModels);

    private FinalsDone? _claudeFailedDone;

    private FinalsDone? _claudeFailedOnQwensScreenDone;

    internal MockFinals ClaudeFailed { get; } = new MockFinals(FinalsFixture.OneModel);

    internal FinalsDone ClaudeFailedDone => _claudeFailedDone ?? throw NotRun();

    internal MockFinals ClaudeFailedOnQwensScreen { get; } = new MockFinals(TwoModels);

    internal FinalsDone ClaudeFailedOnQwensScreenDone => _claudeFailedOnQwensScreenDone ?? throw NotRun();

    public async ValueTask InitializeAsync() =>
        await Task.WhenAll(Task.Run(RunOneModelAsync), Task.Run(RunTwoModelsAsync));

    public async ValueTask DisposeAsync()
    {
        await _passing.DisposeAsync();
        _twoModelScreen.Dispose();
        ClaudeFailed.Dispose();
        ClaudeFailedOnQwensScreen.Dispose();
    }

    internal static async Task<FinalsDone> RunFinalsAsync(MockFinals finals) =>
        Assert.IsType<FinalsDone>(await finals.RunAsync(Wrappers, Wrapper.OpenCode));

    internal static void FailHandoff(MockFinals finals, Wrapper wrapper) =>
        finals.Fail(run => run.Is(wrapper, ReviewMethod.Handoff)
            && !(run.Repeat == 1 && ScreenTickets.Names.Take(2).Contains(run.Ticket, StringComparer.Ordinal)));

    internal static bool IsQwen(RunResult run) => run.Setup.StartsWith("qwen3=8b", StringComparison.Ordinal);

    internal void CopyScreenTo(MockFinals finals) => _passing.CopyScreenTo(finals);

    internal void CopyFinalsTo(MockFinals finals) => _passing.CopyFinalsTo(finals);

    internal void CopyTwoModelScreenTo(MockFinals finals) => finals.CopyResultsOf(_twoModelScreen);

    private static InvalidOperationException NotRun() =>
        new InvalidOperationException("The fixture has not made its runs yet.");

    private async Task RunOneModelAsync()
    {
        await _passing.InitializeAsync();
        _passing.CopyFinalsTo(ClaudeFailed);
        FailHandoff(ClaudeFailed, Wrapper.ClaudeCode);
        _claudeFailedDone = await RunFinalsAsync(ClaudeFailed);
    }

    private async Task RunTwoModelsAsync()
    {
        await _twoModelScreen.ScreenFollowedAsync(Wrappers);
        CopyTwoModelScreenTo(ClaudeFailedOnQwensScreen);
        ClaudeFailedOnQwensScreen.Fail(run => IsQwen(run) && run.Is(Wrapper.ClaudeCode, ReviewMethod.Handoff));
        await ClaudeFailedOnQwensScreen.ScreenAsync(Wrappers);
        _claudeFailedOnQwensScreenDone = await RunFinalsAsync(ClaudeFailedOnQwensScreen);
    }
}
