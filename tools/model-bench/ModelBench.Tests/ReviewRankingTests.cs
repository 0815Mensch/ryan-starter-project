using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class ReviewRankingTests
{
    private const string SpecPart = "## Spec review test";

    private const string WithoutSkillsPart = "## Reviews without skills";

    private const string PlantedCase = "planted-1";

    private const string CleanCase = "clean";

    private const string Named = "Fee.cs:3: the fee is a cent high";

    private const string NamedAsMinor = "Fee.cs:3: the fee could be a cent lower";

    private const string Extra = "Fee.cs:9: the due day is charged";

    private const int ReviewsDue = 6;

    private static readonly Answer Found = new Answer(PlantedCase, $"- Important: {Named}");

    private static readonly Answer RatedTooLow = new Answer(PlantedCase, $"- Minor: {NamedAsMinor}");

    private static readonly Answer Missed = new Answer(PlantedCase, Findings: "");

    private static readonly Answer MissedWithExtra = new Answer(PlantedCase, $"- Critical: {Extra}");

    private static readonly Answer Unjudged = new Answer(PlantedCase, "- Important: Fee.cs:5: never judged");

    private static readonly Answer Quiet = new Answer(CleanCase, Findings: "") { Verdict = ReviewVerdict.Clean };

    private static readonly Answer Alarm = new Answer(CleanCase, Findings: "");

    private static readonly Answer AlarmWithFinding = new Answer(CleanCase, $"- Critical: {Extra}");

    private static readonly Answer Failed = new Answer(CleanCase, Findings: "") { Reason = FailReason.TurnCap };

    private static readonly CurrentCases Cases = new CurrentCases(
    [
        new CurrentCase(
            new CaseName(Ticket: MockRepository.TicketName, Case: CleanCase),
            Key: CleanCase,
            new Planted.None()),
        new CurrentCase(
            new CaseName(Ticket: MockRepository.TicketName, Case: PlantedCase),
            Key: PlantedCase,
            new Planted.Defect(MockRepository.PlantedLine)),
    ]);

    [Fact]
    public void Assert_the_review_leaderboard_is_ordered_by_score_rejected_failed_extra_findings_and_tokens()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@high+skills", tokens: 0, Found, Found, Found, Quiet, Quiet, Failed),
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Found, Found, Quiet, Quiet, Alarm),
            .. CreateReviews("opus@high+skills", tokens: 0, Found, Found, MissedWithExtra, Quiet, Quiet, Quiet),
            .. CreateReviews("opus@low+skills", tokens: 200, Found, Found, Missed, Quiet, Quiet, Quiet),
            .. CreateReviews("sonnet@high+skills", tokens: 100, Found, Found, Missed, Quiet, Quiet, Quiet),
            .. CreateReviews("sonnet@low+skills", tokens: 900, Found, Found, Found, Quiet, Quiet, Quiet),
        ]);

        Assert.Equal(
            [
                "sonnet@low+skills",
                "sonnet@high+skills",
                "opus@low+skills",
                "opus@high+skills",
                "haiku@low+skills",
                "haiku@high+skills",
            ],
            ReportColumns.Read(report, "Setup"));
        Assert.Equal(["1", "2", "3", "4", "5", "6"], ReportColumns.Read(report, "Rank"));
        Assert.Equal(["3.0", "2.0", "2.0", "2.0", "2.0", "2.0"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["900", "100", "200", "0", "0", "0"], ReportColumns.Read(report, "Tokens per review"));
    }

    [Fact]
    public void Assert_fewer_found_with_fewer_false_alarms_can_rank_ahead()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Found, Found, Alarm, Alarm, Quiet),
            .. CreateReviews("sonnet@low+skills", tokens: 0, Found, Found, Missed, Quiet, Quiet, Quiet),
        ]);

        Assert.Equal(["sonnet@low+skills", "haiku@low+skills"], ReportColumns.Read(report, "Setup"));
        Assert.Equal(["2.0", "1.0"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["2/3", "3/3"], ReportColumns.Read(report, "Found"));
    }

    [Fact]
    public void Assert_reviews_without_skills_stand_apart_without_a_rank()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Missed, Missed, Missed, Quiet, Quiet, Quiet),
            .. CreateReviews("haiku@low", tokens: 100, Found, Found, Found, Quiet, Quiet, Quiet),
            .. CreateReviews("sonnet@low", tokens: 0, Missed, Missed, Missed, Quiet, Quiet, Quiet),
        ]);

        string apart = report[report.IndexOf(WithoutSkillsPart, StringComparison.Ordinal)..];
        Assert.Equal(["haiku@low+skills"], ReportColumns.Read(report, "Setup"));
        Assert.Equal(["1"], ReportColumns.Read(report, "Rank"));
        Assert.Equal(["haiku@low", "sonnet@low"], ReportColumns.Read(apart, "Setup"));
        Assert.Equal(["100", "0"], ReportColumns.Read(apart, "Tokens per review"));
        Assert.DoesNotContain("| Rank |", apart, StringComparison.Ordinal);
        Assert.DoesNotContain("| Score |", apart, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_failed_review_ranks_behind_a_false_alarm_with_a_finding()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Missed, Missed, Quiet, Quiet, Failed),
            .. CreateReviews("sonnet@low+skills", tokens: 0, Found, Missed, Missed, Quiet, Quiet, AlarmWithFinding),
        ]);

        Assert.Equal(["sonnet@low+skills", "haiku@low+skills"], ReportColumns.Read(report, "Setup"));
        Assert.Equal(["0.0", "0.0"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["1", "0"], ReportColumns.Read(report, "Unmatched"));
    }

    [Fact]
    public void Assert_a_reviewer_with_a_review_missing_or_unjudged_gets_no_rank()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Found, Found, Quiet, Quiet),
            .. CreateReviews("opus@low+skills", tokens: 0, Found, Found, Unjudged, Quiet, Quiet, Quiet),
            .. CreateReviews("sonnet@low+skills", tokens: 0, Missed, Missed, Missed, Quiet, Quiet, Quiet),
        ]);

        Assert.Equal(
            ["sonnet@low+skills", "haiku@low+skills", "opus@low+skills"],
            ReportColumns.Read(report, "Setup"));
        Assert.Equal(["1", "-", "-"], ReportColumns.Read(report, "Rank"));
        Assert.Equal(["0.0", "-", "-"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["6 of 6", "5 of 6", "6 of 6"], ReportColumns.Read(report, "Reviews"));
        Assert.DoesNotContain(WithoutSkillsPart, report, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_the_reviews_due_are_three_of_every_case_of_every_review_ticket()
    {
        using MockRepository repository = MockRepository.Create("\n");
        Ticket reviewed = repository.AddPlantedChanges(MockRepository.TicketName);
        repository.AddTicket("1-2-second");
        repository.AddPlantedChanges("1-2-second");
        string resultsFolder = Path.Combine(repository.Files.Root, ResultStore.FolderName);
        foreach (string caseName in new[] { CleanCase, PlantedCase, "planted-2" })
        {
            ReviewResult review = MockReviewResults.Create(repository.Files, reviewed, caseName, findings: "");
            foreach (int repeat in Enumerable.Range(1, 3))
            {
                new ReviewStore(resultsFolder).Save(
                    review with { Setup = "haiku@low+skills", Repeat = repeat, Verdict = ReviewVerdict.Clean });
            }
        }

        string report = Report.Write(ReportInputs.Read(repository.Files, resultsFolder));

        Assert.Equal(["9 of 18"], ReportColumns.Read(report, "Reviews"));
        Assert.Equal(["-"], ReportColumns.Read(report, "Rank"));
    }

    [Fact]
    public void Assert_both_review_tests_are_ordered_alike()
    {
        ReviewResult[] reviews =
        [
            .. CreateReviews("haiku@high+skills", tokens: 0, Found, Missed, Missed, Quiet, Quiet, Failed),
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Missed, Missed, Quiet, Quiet, AlarmWithFinding),
            .. CreateReviews("opus@low+skills", tokens: 200, RatedTooLow, Missed, Missed, Quiet, Quiet, Quiet),
            .. CreateReviews("sonnet@low+skills", tokens: 100, RatedTooLow, Missed, Missed, Quiet, Quiet, Quiet),
        ];

        string report = Write(reviews, specReviews: [.. reviews.Select(review => review with { IsOfSpec = true })]);

        string spec = report[report.IndexOf(SpecPart, StringComparison.Ordinal)..];
        string[] order = ["sonnet@low+skills", "opus@low+skills", "haiku@low+skills", "haiku@high+skills"];
        Assert.Equal(order, ReportColumns.Read(report, "Setup"));
        Assert.Equal(order, ReportColumns.Read(spec, "Setup"));
        Assert.Equal(ReportColumns.Read(report, "Rank"), ReportColumns.Read(spec, "Rank"));
        Assert.Equal(ReportColumns.Read(report, "Score"), ReportColumns.Read(spec, "Score"));
    }

    [Fact]
    public void Assert_a_defect_rated_too_low_counts_half_a_point_and_is_not_found()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Missed, Missed, Quiet, Quiet, Quiet),
            .. CreateReviews(
                "sonnet@low+skills",
                tokens: 0,
                RatedTooLow,
                RatedTooLow,
                RatedTooLow,
                Quiet,
                Quiet,
                Quiet),
        ]);

        Assert.Equal(["sonnet@low+skills", "haiku@low+skills"], ReportColumns.Read(report, "Setup"));
        Assert.Equal(["1.5", "1.0"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["0/3", "1/3"], ReportColumns.Read(report, "Found"));
        Assert.Equal(["3/3", "0/3"], ReportColumns.Read(report, "Found, rated too low"));
    }

    [Fact]
    public void Assert_further_repeats_count_in_the_leaderboard_and_keep_the_rank()
    {
        ReviewResult[] reviews =
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Found, Found, Quiet, Quiet, Quiet, Alarm, Alarm),
            .. CreateReviews("haiku@low", tokens: 0, Found, Found, Found, Quiet, Quiet, Quiet, Quiet),
        ];

        string report = Write(reviews, specReviews: [.. reviews.Select(review => review with { IsOfSpec = true })]);

        string spec = report[report.IndexOf(SpecPart, StringComparison.Ordinal)..];
        Assert.Equal(["6 of 6, +1", "6 of 6, +2"], ReportColumns.Read(spec, "Reviews"));
        string apart = report[report.IndexOf(WithoutSkillsPart, StringComparison.Ordinal)..];
        Assert.Equal(["1"], ReportColumns.Read(report, "Rank"));
        Assert.Equal(["2/5"], ReportColumns.Read(report, "False alarms"));
        Assert.Equal(["6 of 6, +2"], ReportColumns.Read(report, "Reviews"));
        Assert.Equal(["1.8"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["6 of 6, +1"], ReportColumns.Read(apart, "Reviews"));
    }

    [Fact]
    public void Assert_a_case_reviewed_more_often_weighs_no_more_in_the_score_and_the_tie_breaks()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 100, Found, Found, Found, Quiet, Quiet, Quiet),
            .. CreateReviews(
                "opus@low+skills", tokens: 0, Found, Missed, Missed, Quiet, Quiet, Quiet, Found, Found, Found),
            .. CreateReviews(
                "sonnet@low+skills", tokens: 90, Found, Found, Found, Quiet, Quiet, Quiet, Found, Found, Found),
        ]);

        Assert.Equal(
            ["sonnet@low+skills", "haiku@low+skills", "opus@low+skills"],
            ReportColumns.Read(report, "Setup"));
        Assert.Equal(["3.0", "3.0", "2.0"], ReportColumns.Read(report, "Score"));
    }

    [Fact]
    public void Assert_a_further_repeat_does_not_stand_in_for_a_missing_one()
    {
        ReviewResult[] reviews =
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Found, Found, Quiet, Quiet, Quiet),
        ];
        reviews[^1] = reviews[^1] with { Repeat = 4 };

        string report = Write(reviews);

        Assert.Equal(["-"], ReportColumns.Read(report, "Rank"));
        Assert.Equal(["5 of 6, +1"], ReportColumns.Read(report, "Reviews"));
    }

    private static IEnumerable<ReviewResult> CreateReviews(string setup, long tokens, params Answer[] answers) =>
        answers.Select((answer, index) => new ReviewResult(
            Ticket: MockRepository.TicketName,
            Case: answer.Case,
            Setup: setup,
            Repeat: answers.Take(index + 1).Count(earlier => earlier.Case == answer.Case),
            Key: new RunKey(Ticket: answer.Case, Shared: "shared"),
            Verdict: answer.Verdict,
            Findings: answer.Findings,
            Reason: answer.Reason,
            Usage:
            [
                new RoleUsage(Role.Reviewer, "claude-haiku-5-5", TokenCount.Zero with { CacheRead = tokens }),
            ],
            ServerRequests: 1,
            Versions: [],
            Place: BuildPlace.Sandbox));

    private static string Write(ReviewResult[] reviews) => Write(reviews, specReviews: []);

    private static string Write(ReviewResult[] reviews, ReviewResult[] specReviews) => Report.Write(
        new ReportInputs(
            Results: [],
            CurrentTicketKeys: new Dictionary<string, string>(StringComparer.Ordinal),
            Scores: [],
            reviews,
            [
                CreateMatch(Named, isMatch: true),
                CreateMatch(NamedAsMinor, isMatch: true),
                CreateMatch(Extra, isMatch: false),
            ],
            Cases)
        {
            Checks = new CleanChecks([CreateInventedCheck(Extra)]),
            ReviewsDue = ReviewsDue,
            SpecReviews = specReviews,
            SpecReviewsDue = ReviewsDue,
        });

    private static FindingMatch CreateMatch(string finding, bool isMatch) => new FindingMatch(
        Finding: finding,
        DefectLine: MockRepository.PlantedLine,
        JudgeModel: "judge",
        JudgeSession: "session",
        IsMatch: isMatch);

    private static FindingCheck CreateInventedCheck(string finding) => new FindingCheck(
        Finding: finding,
        CaseKey: CleanCase,
        RulesHash: CodeChange.HashText(""),
        JudgeModel: "judge",
        JudgeSession: "session",
        Validity: FindingValidity.Invented);

    private sealed record Answer(string Case, string Findings)
    {
        public ReviewVerdict Verdict { get; init; } = ReviewVerdict.NotClean;

        public FailReason Reason { get; init; }
    }
}
