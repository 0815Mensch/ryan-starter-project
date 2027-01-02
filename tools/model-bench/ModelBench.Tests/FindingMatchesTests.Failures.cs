using ModelBench.Judging;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class FindingMatchesTests
{
    [Fact]
    public async Task Assert_findings_that_make_the_judge_session_fail_stop_no_other_review()
    {
        Save(caseName: Planted, findings: Named);
        Save(caseName: "planted-2", findings: Other);

        MatchResult result = await MatchAsync(new MockSessions(request => MockLaunch.NameMissingLists(
            request,
            request.Prompt.Contains("Fee.cs:3:", StringComparison.Ordinal)
                ? MockJudgeSessions.Fail()
                : MockReviewedRun.Finish("judge", _judgeModel, MockJudgeSessions.AddReasons("1: yes")))));

        Assert.Equal(new Matched(Findings: 1, UnreadableReviews: 1), result);
    }

    [Fact]
    public async Task Assert_a_judge_that_answers_nothing_any_more_stops_the_matching()
    {
        Save(caseName: Planted, findings: Named);
        Save(caseName: "planted-2", findings: Other);
        MockSessions failing = new MockSessions(_ => MockJudgeSessions.Fail());

        Assert.IsType<MatchStopped>(await MatchAsync(failing));

        Assert.Equal(2, failing.Requests.Count);
    }
}
