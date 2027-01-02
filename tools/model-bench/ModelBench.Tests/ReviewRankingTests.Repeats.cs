using ModelBench.Running;
using ModelBench.Sessions;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReviewRankingTests
{
    private static readonly Answer FailedOnPlanted =
        new Answer(PlantedCase, Findings: "") { Reason = FailReason.TurnCap };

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

    [Fact]
    public void Assert_the_rejected_cases_that_break_a_tie_weigh_each_case_the_same() => AssertRanksAhead(
        ahead: [.. Enumerable.Repeat(Found, 8), Missed, .. Enumerable.Repeat(Quiet, 7), Alarm, Alarm],
        behind: [Found, Found, Found, Alarm, Quiet, Quiet],
        score: "2.0");

    [Fact]
    public void Assert_the_failed_reviews_that_break_a_tie_weigh_each_case_the_same() => AssertRanksAhead(
        ahead: [.. Enumerable.Repeat(Found, 6), Missed, FailedOnPlanted, FailedOnPlanted, Quiet, Quiet, Quiet],
        behind: [Found, Found, FailedOnPlanted, Quiet, Quiet, Quiet],
        score: "2.0");

    [Fact]
    public void Assert_the_unmatched_findings_that_break_a_tie_weigh_each_case_the_same() => AssertRanksAhead(
        ahead: [.. Enumerable.Repeat(Found, 6), Missed, MissedWithExtra, MissedWithExtra, Quiet, Quiet, Quiet],
        behind: [Found, Found, MissedWithExtra, Quiet, Quiet, Quiet],
        score: "2.0");

    [Fact]
    public void Assert_equal_scores_made_of_sevenths_are_ordered_by_the_tie_breaks() => AssertRanksAhead(
        ahead: [Found, Found, .. Enumerable.Repeat(Missed, 5), Alarm, .. Enumerable.Repeat(Quiet, 6)],
        behind: [Found, Found, Found, .. Enumerable.Repeat(Alarm, 6), Quiet],
        score: "0.43");

    [Fact]
    public void Assert_a_score_between_two_halves_is_shown_with_both_places()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Found, Found, Alarm, Quiet, Quiet, Quiet),
        ]);

        Assert.Equal(["2.25"], ReportColumns.Read(report, "Score"));
    }

    [Fact]
    public void Assert_a_further_repeat_not_yet_judged_takes_the_rank_away()
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Found, Found, Quiet, Quiet, Quiet, Unjudged),
        ]);

        Assert.Equal(["-"], ReportColumns.Read(report, "Rank"));
        Assert.Equal(["6 of 6, +1"], ReportColumns.Read(report, "Reviews"));
    }

    [Fact]
    public void Assert_scores_within_0_3_tie_in_both_review_leaderboards()
    {
        ReviewResult[] reviews =
        [
            .. CreateReviews(
                "haiku@low+skills", tokens: 100, Found, Found, Found, Found, Found, Quiet, Quiet, Quiet),
            .. CreateReviews(
                "sonnet@low+skills", tokens: 0, Found, Found, Found, Found, RatedTooLow, Quiet, Quiet, Quiet),
            .. CreateReviews(
                "opus@low+skills", tokens: 0, Found, Found, Found, RatedTooLow, RatedTooLow, Quiet, Quiet, Quiet),
        ];

        string report = Write(reviews, specReviews: [.. reviews.Select(review => review with { IsOfSpec = true })]);

        string spec = report[report.IndexOf(SpecPart, StringComparison.Ordinal)..];
        string[] order = ["sonnet@low+skills", "haiku@low+skills", "opus@low+skills"];
        Assert.Equal(order, ReportColumns.Read(report, "Setup"));
        Assert.Equal(order, ReportColumns.Read(spec, "Setup"));
        Assert.Equal(["2.7", "3.0", "2.4"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["2.7", "3.0", "2.4"], ReportColumns.Read(spec, "Score"));
    }

    [Fact]
    public void Assert_a_further_review_brings_the_note()
    {
        const string note = "Rows with further repeats: order, score and tie tokens weigh each case as 3 reviews";
        ReviewResult[] further =
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, Found, Found, Found, Quiet, Quiet, Quiet, Quiet),
        ];

        string report = Write(further, specReviews: [.. further.Select(review => review with { IsOfSpec = true })]);
        string usual = Write(further[..^1]);

        string[] parts = report.Split(SpecPart);
        Assert.Contains(note, parts[0], StringComparison.Ordinal);
        Assert.Contains(note, parts[1], StringComparison.Ordinal);
        Assert.DoesNotContain(note, usual, StringComparison.Ordinal);
    }

    private static void AssertRanksAhead(Answer[] ahead, Answer[] behind, string score)
    {
        string report = Write(
        [
            .. CreateReviews("haiku@low+skills", tokens: 0, behind),
            .. CreateReviews("sonnet@low+skills", tokens: 0, ahead),
        ]);

        Assert.Equal(["sonnet@low+skills", "haiku@low+skills"], ReportColumns.Read(report, "Setup"));
        Assert.Equal([score, score], ReportColumns.Read(report, "Score"));
    }
}
