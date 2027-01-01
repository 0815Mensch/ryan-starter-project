using ModelBench.Copies;
using ModelBench.Sessions;

namespace ModelBench.Running;

public sealed class SpecReviewTest
{
    private readonly ReviewRuns _runs;

    public SpecReviewTest(ReviewBench bench)
    {
        ReplyKeepingSessions reviewer = new ReplyKeepingSessions(bench.Sessions);
        SpecReview review =
            new SpecReview(bench.Files, new RoleSessions(reviewer, bench.LoadModelAsync, bench.Options));
        _runs = new ReviewRuns(bench, new ReviewRunSteps(
            Reviewer: reviewer,
            Store: ReviewStore.OfSpecReviews(bench.ResultsFolder),
            IsOfSpec: true,
            CasesOf: SpecReviewCases.Of,
            CreateKey: (setupKey, planned) => SpecReview.CreateKey(setupKey, planned.Case),
            ReadJudgedBy: _ => ReviewRules.ReadForSpec(bench.Files),
            ReviewAsync: (planned, record) =>
                review.RunAsync(planned.Ticket, planned.Case, planned.Setup, record)));
    }

    public async Task<ReviewTestResult> RunAsync(IReadOnlyList<ModelChoice> reviewers)
    {
        List<ReviewResult> results = [];
        foreach (Setup setup in _runs.ListSkilledSetups(reviewers))
        {
            ReviewsMade made = await _runs.FinishAllAsync(setup);
            if (made.Result is not ReviewTestResult.Done done)
            {
                return made.Result;
            }

            results.AddRange(done.Results);
        }

        return new ReviewTestResult.Done(results);
    }
}
