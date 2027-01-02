using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed partial class CleanFindingChecksTests
{
    [Theory]
    [InlineData("1: yes", FindingValidity.Valid, "0/1", "0")]
    [InlineData("1: minor", FindingValidity.Minor, "1/1", "0")]
    [InlineData("1: invented", FindingValidity.Invented, "1/1", "1")]
    public async Task Assert_each_answer_of_the_clean_check_is_counted(
        string answer,
        FindingValidity validity,
        string falseAlarms,
        string invented)
    {
        _answer = answer;
        Save(caseName: Clean, findings: Finding);

        await CheckAsync();
        string report = Report.Write(ReportInputs.Read(_repository.Files, ResultsFolder));

        FindingCheck check = Assert.Single(Checks);
        Assert.Equal((validity, MockJudgeSessions.Reason), (check.Validity, check.Reason));
        Assert.Equal([falseAlarms], ReportColumns.Read(report: report, header: "False alarms"));
        Assert.Equal([invented], ReportColumns.Read(report: report, header: "Invented"));
    }

    [Fact]
    public async Task Assert_a_check_without_a_reason_stores_nothing()
    {
        Save(caseName: Clean, findings: Finding);
        _explain = answer => answer;

        MatchResult result = await CheckAsync();

        Assert.Equal(1, Assert.IsType<Matched>(result).UnreadableReviews);
        Assert.Empty(Checks);
    }

    [Fact]
    public async Task Assert_a_clean_case_reply_with_no_finding_parsed_is_checked_whole()
    {
        _answer = "1: yes";
        ReviewResult review = Save(caseName: Clean, findings: "The fee is a cent high.");

        await CheckAsync();

        string prompt = Assert.Single(_sessions.Requests).Prompt;
        Assert.Contains("1. The fee is a cent high.", prompt, StringComparison.Ordinal);
        Assert.Contains("A finding may be the reviewer's whole reply", prompt, StringComparison.Ordinal);
        Assert.True(Judge(review).IsNotCleanWithValidFinding);
    }

    [Fact]
    public async Task Assert_no_is_no_answer_of_the_clean_check()
    {
        _answer = "1: no";
        Save(caseName: Clean, findings: Finding);

        MatchResult result = await CheckAsync();

        Assert.Equal(1, Assert.IsType<Matched>(result).UnreadableReviews);
        Assert.Empty(Checks);
    }

    [Fact]
    public async Task Assert_a_check_stored_without_an_answer_is_asked_again()
    {
        ReviewResult review = Save(caseName: Clean, findings: Finding);
        await CheckAsync();
        string file = Assert.Single(
            Directory.GetFiles(ResultsFolder, "*.json", SearchOption.AllDirectories),
            path => path.Contains("clean-findings", StringComparison.Ordinal));
        string stored = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(
            file,
            stored.Replace("\"Validity\": \"Valid\"", "\"IsValid\": true", StringComparison.Ordinal),
            TestContext.Current.CancellationToken);
        bool wasUnjudged = Judge(review).IsUnjudged;

        await CheckAsync();

        Assert.True(wasUnjudged);
        Assert.Equal(2, _sessions.Requests.Count);
    }
}
