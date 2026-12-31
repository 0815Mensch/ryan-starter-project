using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class WorkflowFollowedTests
{
    [Fact]
    public async Task Assert_a_run_that_lost_a_criterion_did_not_follow()
    {
        string ticked = MockRepository.Criterion.Replace("[ ]", "[x]", StringComparison.Ordinal);
        string reworded = MockRepository.Criterion.Replace("50 cents", "a fee", StringComparison.Ordinal);

        Assert.True(await IsFollowedAfterAsync(spec => File.WriteAllText(spec, ticked)));
        Assert.False(await IsFollowedAfterAsync(spec => File.WriteAllText(spec, reworded)));
        Assert.False(await IsFollowedAfterAsync(File.Delete));
    }

    private static async Task<bool> IsFollowedAfterAsync(Action<string> changeSpec)
    {
        using MockReviewedRun run = new MockReviewedRun
        {
            Setup = Continuous,
            FirstReply = "READY",
            ApprovedSpec = MockRepository.Criterion,
            SubagentPrompts = [$"{AskForReview} Kind: combined."],
            SubagentAnswer = "Verdict: Clean",
            Write = request => changeSpec(
                Path.Combine(request.Folder, "specs", MockRepository.TicketName, "spec.md")),
        };

        return (await run.RunToResultAsync()).WorkflowFollowed;
    }
}
