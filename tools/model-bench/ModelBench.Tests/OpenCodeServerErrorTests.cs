using System.Net;
using ModelBench.Running;
using ModelBench.Sandbox;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class OpenCodeServerErrorTests
{
    private const string OpenCodeWriter = $"{MockModelServer.Model}~opencode";

    private static readonly ErrorAnswer ServerError =
        new ErrorAnswer(HttpStatusCode.InternalServerError, "error parsing tool call: raw='{'");

    [Fact]
    public async Task Assert_a_server_error_that_keeps_coming_ends_the_run_as_a_model_error()
    {
        MockAnswer[] onlyErrors = [.. Enumerable.Repeat(ServerError, MockReviewedRun.UsualLimits.Turns)];
        await using MockLocalRun run = await MockLocalRun.StartAsync(OpenCodeWriter, onlyErrors);
        run.Work = AskAgainAfterServerErrorsAsync;

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(FailReason.ModelError, result.Reason);
        Assert.Equal(5, result.ServerRequests);
    }

    [Fact]
    public async Task Assert_a_run_goes_on_after_one_server_error()
    {
        await using MockLocalRun run = await MockLocalRun.StartAsync(OpenCodeWriter, ServerError);
        run.Work = AskAgainAfterServerErrorsAsync;

        RunResult result = await run.RunToResultAsync();

        Assert.True(result.IsPassed);
        Assert.Equal(2, result.ServerRequests);
    }

    private static async Task<SandboxRun> AskAgainAfterServerErrorsAsync(MockWrapperCall call)
    {
        HttpStatusCode status = await call.AskModelAsync();
        while (status >= HttpStatusCode.InternalServerError)
        {
            status = await call.AskModelAsync();
        }

        return MockWrapperCall.EndWith(status == HttpStatusCode.OK
            ? MockWrapperSession.End(Fixture.Read("opencode.jsonl"))
            : new Finished(ExitCode: 1, Output: Fixture.Read("opencode-refused.jsonl"), Errors: ""));
    }
}
