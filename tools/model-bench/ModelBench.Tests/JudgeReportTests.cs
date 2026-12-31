using ModelBench.Running;
using ModelBench.Tests.Mocks;

namespace ModelBench.Tests;

public sealed class JudgeReportTests : IDisposable
{
    private const string NewerModel = "claude-fable-6";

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
        _scoring.StopAfterSessions(_scoring.Sessions.Requests.Count + 1);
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

    private async Task<string> ReadReportAsync()
    {
        _scoring.Output.GetStringBuilder().Clear();
        await _scoring.RunCommandAsync("--report");
        return _scoring.Output.ToString();
    }
}
