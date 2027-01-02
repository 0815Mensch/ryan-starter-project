using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class ReviewRankingTests
{
    [Fact]
    public void Assert_a_defect_found_by_a_review_that_says_Clean_counts_half_a_point_in_both_review_tests()
    {
        Answer foundButClean = Found with { Verdict = ReviewVerdict.Clean };
        ReviewResult[] reviews =
        [
            .. CreateReviews(
                "haiku@low+skills",
                tokens: 0,
                foundButClean,
                foundButClean,
                foundButClean,
                Quiet,
                Quiet,
                Quiet),
            .. CreateReviews("sonnet@low+skills", tokens: 9, Found, Found, Missed, Quiet, Quiet, Quiet),
        ];

        string report = Write(reviews, specReviews: [.. reviews.Select(review => review with { IsOfSpec = true })]);

        string spec = report[report.IndexOf(SpecPart, StringComparison.Ordinal)..];
        Assert.Equal(["sonnet@low+skills", "haiku@low+skills"], ReportColumns.Read(report, "Setup"));
        Assert.Equal(["2.0", "1.5"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["2.0", "1.5"], ReportColumns.Read(spec, "Score"));
        Assert.Equal(["2/3", "3/3"], ReportColumns.Read(report, "Found"));
    }

    [Fact]
    public void Assert_the_report_names_a_finding_it_could_not_read_in_both_review_tests()
    {
        Answer halfRead = Found with { Findings = $"Findings:\n{Found.Findings}\n- Major: the day is wrong" };
        ReviewResult[] reviews = [.. CreateReviews("haiku@low+skills", tokens: 0, halfRead, Quiet)];
        string named = $"- haiku@low+skills, {MockRepository.TicketName} {PlantedCase}, repeat 1: "
            + "`- Major: the day is wrong`";

        string report = Write(reviews);
        string specReport = Write([], specReviews: [.. reviews.Select(review => review with { IsOfSpec = true })]);

        Assert.Contains(named, report, StringComparison.Ordinal);
        Assert.Contains(named, specReport, StringComparison.Ordinal);
    }

    [Fact]
    public void Assert_a_reply_judged_whole_names_no_unread_finding()
    {
        Answer whole = new Answer(PlantedCase, "Findings:\n- the day is wrong");

        string report = Write([.. CreateReviews("haiku@low+skills", tokens: 0, whole)]);

        Assert.DoesNotContain("could not be read", report, StringComparison.Ordinal);
    }
}
