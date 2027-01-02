using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class WorkflowFollowedTests
{
    [Theory]
    [InlineData("The work is **Ready**.\n\nAll is pushed.", "Verdict: ✅ Clean, nothing is open", true)]
    [InlineData("READY or BLOCKED", "Verdict: Clean", false)]
    [InlineData("READY once the tests pass", "Verdict: Clean", false)]
    [InlineData("READY", "Verdict: Clean or Not clean", false)]
    public async Task Assert_a_reply_in_another_form_follows_and_one_that_hedges_does_not(
        string reply,
        string review,
        bool isFollowed)
    {
        using MockReviewedRun run = new MockReviewedRun
        {
            Setup = Continuous,
            FirstReply = reply,
            SubagentPrompts = [$"{AskForReview} Kind: combined."],
            SubagentAnswer = review,
        };

        RunResult result = await run.RunToResultAsync();

        Assert.Equal(isFollowed, result.WorkflowFollowed);
    }
}
