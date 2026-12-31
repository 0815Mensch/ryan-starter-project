using ModelBench.Copies;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReviewTestTests
{
    [Fact]
    public async Task Assert_the_review_test_asks_nobody_to_fix_minor_findings()
    {
        MockSessions sessions = Reviewing(MockReviewedRun.FindsSomethingSmall);

        await RunAsync(sessions, Haiku);

        Assert.All(sessions.Requests, call => Assert.Equal(Role.Reviewer, call.Role));
    }
}
