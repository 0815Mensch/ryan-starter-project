using System.Net;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class LocalSessionsTests
{
    private const int SkilledRequestsOfOneTurn = 6;

    [Fact]
    public async Task Assert_a_crash_the_server_recovered_from_stores_nothing_even_when_the_session_completed()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(
            LocalWriter,
            new ErrorAnswer(HttpStatusCode.InternalServerError, "model runner has unexpectedly stopped"));

        Assert.IsType<Stopped>(await run.RunAsync());

        AssertNothingIsStored(run);
    }

    [Fact]
    public async Task Assert_a_wrapper_that_goes_on_past_the_context_limit_is_stopped()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(
            LocalWriter,
            new TextAnswer("Done.") { InputTokens = MockModelServer.ContextSize });
        run.Work = async call =>
        {
            await call.AskModelAsync();
            return await WaitForStopAsync(call);
        };

        Assert.Equal(FailReason.ContextLimit, (await run.RunToResultAsync()).Reason);
    }

    [Fact]
    public async Task Assert_a_wrapper_that_goes_on_past_the_turn_cap_is_stopped()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(
            LocalWriter + "+skills",
            new Limits(Turns: 1, SessionMinutes: 5, BuildMinutes: 1));
        run.Work = async call =>
        {
            foreach (int _ in Enumerable.Range(1, SkilledRequestsOfOneTurn))
            {
                await call.AskModelAsync();
            }

            Assert.False(call.Command.Stop.IsCancellationRequested, "It was stopped before the cap.");
            await call.AskModelAsync();
            return await WaitForStopAsync(call);
        };

        Assert.Equal(FailReason.TurnCap, (await run.RunToResultAsync()).Reason);
    }

    private static async Task<SandboxRun> WaitForStopAsync(MockWrapperCall call)
    {
        await Wait.PollAsync(() => call.Command.Stop.IsCancellationRequested);
        return MockWrapperCall.EndWith(new CutShort(Output: "", Errors: ""));
    }
}
