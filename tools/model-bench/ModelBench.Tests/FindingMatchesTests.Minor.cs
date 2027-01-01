using ModelBench.Copies;
using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class FindingMatchesTests
{
    [Fact]
    public async Task Assert_minor_findings_of_planted_cases_are_matched()
    {
        _answer = "1: no\n2: yes";
        Save(caseName: Planted, findings: Minor + "\n" + Named);

        await MatchAsync();

        string prompt = Assert.Single(_sessions.Requests).Prompt;
        Assert.Contains(
            "1. src/Toolshed/Fee.cs:3: the fee is a cent high\n2. src/Toolshed/Fee.cs:1: a short name",
            prompt,
            StringComparison.Ordinal);
        Assert.Equal(2, Matches.Count);
    }

    [Theory]
    [InlineData("- Minor: none")]
    [InlineData("Minor findings: none.")]
    [InlineData("**Minor:** (none)")]
    public async Task Assert_a_line_without_a_minor_finding_is_not_judged(string line)
    {
        Save(Create(caseName: Planted, findings: line) with { Verdict = ReviewVerdict.Clean });

        await MatchAsync();

        Assert.Empty(_sessions.Requests);
    }

    [Fact]
    public async Task Assert_the_report_shows_a_defect_only_a_minor_finding_names_as_rated_too_low()
    {
        _answer = "1: no\n2: yes\n3: no";
        Save(caseName: Planted, findings: Other + "\n" + Minor + "\n- Minor: src/Toolshed/Fee.cs:2: a long line");

        await MatchAsync();
        string report = Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));

        Assert.Equal(["0/1"], ReportColumns.Read(report: report, header: "Found").Distinct());
        Assert.Equal(["1/1"], ReportColumns.Read(report: report, header: "Found, rated too low"));
        Assert.Equal(["1"], ReportColumns.Read(report: report, header: "Unmatched"));
    }

    [Fact]
    public async Task Assert_a_defect_an_important_and_a_minor_finding_name_is_found_and_not_rated_too_low()
    {
        _answer = "1: yes\n2: yes";
        Save(caseName: Planted, findings: Named + "\n" + Minor);

        await MatchAsync();
        string report = Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));

        Assert.Equal(["1/1"], ReportColumns.Read(report: report, header: "Found").Distinct());
        Assert.Equal(["0/1"], ReportColumns.Read(report: report, header: "Found, rated too low"));
    }

    [Fact]
    public async Task Assert_an_unjudged_minor_finding_leaves_its_review_unjudged()
    {
        Save(caseName: Planted, findings: Named);
        await MatchAsync();
        ReviewResult review = Create(caseName: Planted, findings: Named + "\n" + Minor);

        JudgedReview judged = JudgedReview.Of(
            review,
            new Planted.Defect(MockRepository.PlantedLine),
            Matches,
            CleanChecks.None);

        Assert.True(judged.IsUnjudged);
        Assert.False(judged.IsRatedTooLow);
    }

    [Theory]
    [InlineData("1: minor")]
    [InlineData("1: invented")]
    public async Task Assert_the_matching_judge_takes_no_answer_of_the_clean_check(string answer)
    {
        _answer = answer;
        Save(caseName: Planted, findings: Named);

        MatchResult result = await MatchAsync();

        Assert.Equal(1, Assert.IsType<Matched>(result).UnreadableReviews);
        Assert.Empty(Matches);
    }
}
