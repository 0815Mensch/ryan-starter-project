using ModelBench.Judging;
using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class JudgeReportTests : IDisposable
{
    private const string NewerModel = "claude-fable-6";

    private const string SpreadHeading = "## Reference scores";

    private readonly MockScoring _scoring = new MockScoring();

    public void Dispose() => _scoring.Dispose();

    [Fact]
    public async Task Assert_the_report_shows_the_mean_beside_the_references_score()
    {
        _scoring.Sessions.ReferencePoints = 4;
        _scoring.AddRun(MockScoring.CreateDiffWorth(2, "rough"));
        _scoring.AddRun(MockScoring.CreateDiffWorth(3, "plain"));
        ExitCode judged = await _scoring.RunCommandAsync("--judge");
        _scoring.AddRun(MockScoring.CreateDiffWorth(4, "tidy"));

        string report = await ReadReportAsync();

        Assert.Equal(ExitCode.Done, judged);
        Assert.Equal(["2.50 (2 of 3 scored)"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["4.00"], ReportColumns.Read(report, "Reference score"));
        Assert.Equal([MockJudgeSessions.ModelId], ReportColumns.Read(report, "Judge"));
    }

    [Fact]
    public async Task Assert_the_report_shows_no_score_of_an_older_rubric()
    {
        _scoring.AddRun(MockScoring.CreateDiffWorth(2, "rough"));
        await _scoring.RunCommandAsync("--judge");
        _scoring.WriteBenchFile(file: "judge.md", text: "A stricter rubric.");

        string report = await ReadReportAsync();

        Assert.Equal(["none"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["none"], ReportColumns.Read(report, "Reference score"));
        Assert.Equal(["none"], ReportColumns.Read(report, "Judge"));
    }

    [Fact]
    public async Task Assert_the_report_shows_no_score_of_a_ticket_without_a_spec()
    {
        _scoring.AddRun(MockScoring.CreateDiffWorth(2, "rough"));
        await _scoring.RunCommandAsync("--judge");
        File.Delete(_scoring.Ticket.SpecFile);
        _scoring.AddRun(MockScoring.CreateDiffWorth(2, "rough"));

        string report = await ReadReportAsync();

        Assert.Equal(["none"], ReportColumns.Read(report, "Score"));
    }

    [Fact]
    public async Task Assert_the_report_compares_only_scores_of_the_references_judge()
    {
        foreach (int number in Enumerable.Range(1, 4))
        {
            _scoring.AddRun(MockScoring.CreateDiffWorth(3, $"change {number}"));
        }

        await _scoring.RunCommandAsync("--judge");
        _scoring.JudgeModel = NewerModel;
        _scoring.StopAfterSessions(_scoring.Sessions.Requests.Count + 5);
        await _scoring.RunCommandAsync("--judge");

        string report = await ReadReportAsync();

        Assert.Equal(["3.00 (3 of 4 scored)"], ReportColumns.Read(report, "Score"));
        Assert.Equal([NewerModel], ReportColumns.Read(report, "Judge"));
    }

    [Fact]
    public async Task Assert_a_damaged_winner_file_does_not_stop_the_judge_or_the_report()
    {
        _scoring.AddRun(MockScoring.CreateDiffWorth(2, "rough"));
        TestFile.Write(Path.Combine(_scoring.ResultsFolder, StageRecords.WinnerFile), "not-a-wrapper\n");

        ExitCode judged = await _scoring.RunCommandAsync("--judge");
        string report = await ReadReportAsync();

        Assert.Equal(ExitCode.Done, judged);
        Assert.Equal(["2.00"], ReportColumns.Read(report, "Score"));
    }

    [Fact]
    public async Task Assert_a_score_is_the_mean_of_its_3_scores()
    {
        await WriteReferenceAsync(marks: "5/4/4");
        _scoring.AddRun(MockScoring.CreateDiffWorth("2/3/5", "rough"));
        await _scoring.RunCommandAsync("--judge");

        string report = await ReadReportAsync();

        Assert.Equal(["3.33"], ReportColumns.Read(report, "Score"));
        Assert.Equal(["4.33"], ReportColumns.Read(report, "Reference score"));
    }

    [Fact]
    public async Task Assert_the_report_shows_the_spread_of_every_score_of_the_reference()
    {
        await WriteReferenceAsync(marks: "5/3/4");
        foreach (int number in Enumerable.Range(1, 4))
        {
            _scoring.AddRun(MockScoring.CreateDiffWorth(3, $"change {number}"));
        }

        await _scoring.RunCommandAsync("--judge");

        string spread = ReadSpread(await ReadReportAsync());

        Assert.Equal([MockRepository.TicketName], ReportColumns.Read(spread, "Ticket"));
        Assert.Equal(["6"], ReportColumns.Read(spread, "Scores"));
        Assert.Equal(["3"], ReportColumns.Read(spread, "Lowest"));
        Assert.Equal(["5"], ReportColumns.Read(spread, "Highest"));
        Assert.Equal(["4.00"], ReportColumns.Read(spread, "Mean"));
    }

    [Fact]
    public async Task Assert_a_change_or_a_reference_with_fewer_than_3_scores_counts_as_not_scored()
    {
        string plain = MockScoring.CreateDiffWorth(3, "plain");
        string reference = await File.ReadAllTextAsync(
            _scoring.Ticket.ReferenceDiff,
            TestContext.Current.CancellationToken);
        _scoring.AddRun(MockScoring.CreateDiffWorth(2, "rough"));
        _scoring.AddRun(plain);
        await _scoring.RunCommandAsync("--judge");

        _scoring.DeleteScores($"{CodeChange.Of(plain).Hash}.3.json");
        string withoutOneChange = await ReadReportAsync();
        _scoring.DeleteScores($"{CodeChange.Of(reference).Hash}.3.json");
        string withoutTheReference = await ReadReportAsync();

        Assert.Equal(["2.00 (1 of 2 scored)"], ReportColumns.Read(withoutOneChange, "Score"));
        Assert.Equal(["none"], ReportColumns.Read(withoutTheReference, "Score"));
        Assert.DoesNotContain(SpreadHeading, withoutTheReference, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Assert_only_the_newer_judge_models_scores_make_up_a_mean()
    {
        _scoring.AddRun(MockScoring.CreateDiffWorth(2, "rough"));
        await _scoring.RunCommandAsync("--judge");
        _scoring.AddRun(MockScoring.CreateDiffWorth(3, "plain"));
        await _scoring.RunCommandAsync("--judge");
        _scoring.JudgeModel = NewerModel;
        _scoring.Sessions.ReferencePoints = 1;
        await _scoring.RunCommandAsync("--judge");

        string report = await ReadReportAsync();

        Assert.Equal(["1.00"], ReportColumns.Read(report, "Reference score"));
        Assert.Equal(["3"], ReportColumns.Read(ReadSpread(report), "Scores"));
    }

    private static string ReadSpread(string report) =>
        report[report.IndexOf(SpreadHeading, StringComparison.Ordinal)..];

    private Task WriteReferenceAsync(string marks) => File.WriteAllTextAsync(
        _scoring.Ticket.ReferenceDiff,
        MockScoring.CreateDiffWorth(marks, MockScoring.ReferenceLine),
        TestContext.Current.CancellationToken);

    private async Task<string> ReadReportAsync()
    {
        _scoring.Output.GetStringBuilder().Clear();
        await _scoring.RunCommandAsync("--report");
        return _scoring.Output.ToString();
    }
}
