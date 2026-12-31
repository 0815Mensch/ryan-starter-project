using System.Net;
using ModelBench.Copies;
using ModelBench.Local;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Sessions.Wrappers;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class LocalLoadTests
{
    private const string TooLong = "prompt is too long: 70000 tokens > 64000 maximum";

    [Fact]
    public async Task Assert_a_local_run_stores_its_largest_prompt_context_size_and_graphics_share()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(
            MockModelServer.Model,
            new TextAnswer("Done.") { InputTokens = 700, CachedTokens = 300 });

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(
            new LocalLoad(
                Role.Writer,
                MockModelServer.Model,
                MockModelServer.ContextSize,
                LargestPromptTokens: 1000,
                new ModelShare(MockModelServer.Bytes, MockModelServer.GraphicsBytes),
                IsPromptRefused: false),
            Assert.Single(result.LocalLoads));
    }

    [Fact]
    public async Task Assert_a_session_still_runs_when_its_model_cannot_be_loaded_for_the_share()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync("gone:1b");

        SessionRun session = await run.RunSessionAsync(Wrapper.ClaudeCode);

        Assert.Null(Assert.IsType<LocalRun>(session).Loaded.Share);
    }

    public static TheoryData<MockAnswer, bool> FullContexts => new TheoryData<MockAnswer, bool>
    {
        { new ErrorAnswer(HttpStatusCode.BadRequest, TooLong), true },
        { new TextAnswer("Cut") { StopReason = "model_context_window_exceeded" }, false },
    };

    [Theory]
    [MemberData(nameof(FullContexts))]
    public async Task Assert_a_refused_prompt_is_recorded_and_a_full_window_is_not(MockAnswer answer, bool isRefused)
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(MockModelServer.Model, answer);

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.ContextLimit, result.Reason);
        Assert.Equal(isRefused, Assert.Single(result.LocalLoads).IsPromptRefused);
    }
}
