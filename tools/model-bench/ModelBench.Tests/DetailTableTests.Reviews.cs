using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;

namespace ModelBench.Tests;

public sealed partial class DetailTableTests
{
    [Fact]
    public void Assert_both_review_tests_list_every_review()
    {
        ReviewResult[] reviews = CreateReviews();
        ReportInputs inputs = new ReportInputs(
            [],
            CurrentKeys,
            Scores: [],
            reviews,
            [CreateMatch(Named), CreateMatch(NamedAsMinor)],
            Cases)
        {
            ReviewsDue = Due,
            SpecReviews = [.. reviews.Select(review => review with { IsOfSpec = true })],
            SpecReviewsDue = Due,
        };

        string report = Report.Write(inputs);

        Assert.Equal(ListReviewLines(), ReadTable(report, "## Every review"));
        Assert.Equal(ListReviewLines(), ReadTable(report, "### Every spec review"));
    }

    private static string[] ListReviewLines()
    {
        string start = $"| haiku@low | {Ticket}";
        return
        [
            "| Setup | Ticket | Case | Run | Result | Score | Minutes | Tokens | Judge | Built | Key |",
            "| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |",
            $"{start} | clean | 1 | not clean | -1.0 | 1.5 | 100 | none | local | shared |",
            $"{start} | clean | 2 | clean | 0.0 | 1.5 | 100 | none | local | shared |",
            $"{start} | planted-1 | 1 | not clean | 1.0 | 1.5 | 100 | judge-a | local | shared |",
            $"{start} | planted-1 | 2 | not clean | 0.5 | 1.5 | 100 | judge-a | local | shared |",
            $"{start} | planted-1 | 3 | not clean | - | 1.5 | 100 | none | local | shared |",
            $"{start} | planted-1 | 4 | failed: TurnCap | 0.0 | 1.5 | 100 | none | local | shared |",
            $"{start} | planted-1 | 5 | failed: Unreadable | 0.0 | 1.5 | 100 | none | local | shared |",
        ];
    }

    private static ReviewResult[] CreateReviews() =>
    [
        CreateReview(PlantedCase, repeat: 5, findings: "") with { Verdict = ReviewVerdict.Unreadable },
        CreateReview(PlantedCase, repeat: 4, findings: "") with { Reason = FailReason.TurnCap },
        CreateReview(PlantedCase, repeat: 3, "- Important: Fee.cs:5: never judged"),
        CreateReview(PlantedCase, repeat: 2, $"- Minor: {NamedAsMinor}"),
        CreateReview(PlantedCase, repeat: 1, $"- Important: {Named}"),
        CreateReview(CleanCase, repeat: 2, findings: "") with { Verdict = ReviewVerdict.Clean },
        CreateReview(CleanCase, repeat: 1, findings: ""),
    ];

    private static ReviewResult CreateReview(string reviewCase, int repeat, string findings) => new ReviewResult(
        Ticket: Ticket,
        Case: reviewCase,
        Setup: "haiku@low",
        Repeat: repeat,
        Key: new RunKey(Ticket: reviewCase, Shared: "shared"),
        Verdict: ReviewVerdict.NotClean,
        Findings: findings,
        Reason: FailReason.None,
        Usage: [new RoleUsage(Role.Reviewer, "claude-haiku-5-5", TokenCount.Zero with { CacheRead = 100 })],
        ServerRequests: 1,
        Versions: [],
        Place: BuildPlace.Local)
    {
        WallTime = TimeSpan.FromSeconds(90),
    };

    private static FindingMatch CreateMatch(string finding) => new FindingMatch(
        Finding: finding,
        DefectLine: PlantedLine,
        JudgeModel: "judge-a",
        JudgeSession: "session",
        IsMatch: true);
}
